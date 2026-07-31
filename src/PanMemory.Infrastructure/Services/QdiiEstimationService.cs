using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Services;

namespace PanMemory.Infrastructure.Services;

/// <summary>
/// QDII 基金自算估值：持仓穿透 + 东财 push2 股票行情加权 + 汇率修正 + 基准指数补全。
/// 持仓来源：东财 FundMNInverstPosition（前10大，季报，24h 缓存）。
/// 行情来源：东财 push2 ulist.np/get（JSON，统一 f3=涨跌幅%，NEWTEXCH 做 secid 前缀）。
/// 汇率修正：美股加 USD/CNY 变动，港股加 HKD/CNY 变动（人民币中间价 f3）。
/// 基准补全：前10大未覆盖部分用基金基准指数变动填充，提高估值准确度。
/// </summary>
public class QdiiEstimationService : IQdiiEstimationService
{
    private const string FundMNInverstPositionUrl = "https://fundmobapi.eastmoney.com/FundMNewApi/FundMNInverstPosition";
    private const string FundMNNBasicInformationUrl = "https://fundmobapi.eastmoney.com/FundMNewApi/FundMNNBasicInformation";
    private const string Push2QuoteUrl = "http://push2.eastmoney.com/api/qt/ulist.np/get";
    private const string MobileUserAgent =
        "Mozilla/5.0 (Linux; Android 10) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Mobile Safari/537.36";
    private const int QuoteBatchSize = 50;
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);

    private readonly HttpClient _httpClient;
    private readonly ILogger<QdiiEstimationService> _logger;
    private readonly ConcurrentDictionary<string, (List<FundHolding> Holdings, DateTime Expiry)> _cache = new();
    private readonly ConcurrentDictionary<string, (List<BenchmarkComponent> Components, DateTime Expiry)> _benchCache = new();

    // ponytail: 持仓为季报数据（滞后），前10大覆盖 40-70%。汇率用央行中间价（日更），非实时。
    // 基准补全假设未覆盖部分遵循基准指数，实际可能偏离。
    private record FundHolding(string SecId, decimal Weight, string NewTexch);
    private record BenchmarkComponent(string SecId, decimal Weight, string Currency);

    // 常见指数 → push2 secid + 币种
    private static readonly Dictionary<string, (string SecId, string Currency)> IndexMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["恒生指数"] = ("100.HSI", "HKD"),
        ["标普500"] = ("100.SPX", "USD"),
        ["纳斯达克100"] = ("100.NDX", "USD"),
        ["沪深300"] = ("1.000300", "CNY"),
        ["中证800"] = ("1.000906", "CNY"),
    };

    public QdiiEstimationService(HttpClient httpClient, ILogger<QdiiEstimationService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<Dictionary<string, decimal>> EstimateBatchAsync(IReadOnlyCollection<string> fundCodes, CancellationToken ct = default)
    {
        // 1. 获取持仓（带缓存）
        var fundHoldings = new Dictionary<string, List<FundHolding>>();
        foreach (var code in fundCodes)
        {
            var holdings = await GetHoldingsAsync(code, ct);
            if (holdings.Count > 0)
                fundHoldings[code] = holdings;
        }

        if (fundHoldings.Count == 0)
        {
            _logger.LogWarning("No holdings found for {Count} QDII funds", fundCodes.Count);
            return new Dictionary<string, decimal>();
        }

        // 2. 获取基准指数（带缓存）
        var fundBenchmarks = new Dictionary<string, List<BenchmarkComponent>>();
        foreach (var code in fundHoldings.Keys)
        {
            var bench = await GetBenchmarkAsync(code, ct);
            if (bench.Count > 0)
                fundBenchmarks[code] = bench;
        }

        // 3. 收集所有 secid 去重（股票 + 指数）
        var allStockSecIds = fundHoldings.Values.SelectMany(h => h).Select(h => h.SecId).Distinct().ToList();
        var allIndexSecIds = fundBenchmarks.Values.SelectMany(b => b)
            .Where(b => !string.IsNullOrEmpty(b.SecId)).Select(b => b.SecId).Distinct().ToList();
        var allSecIds = allStockSecIds.Concat(allIndexSecIds).Distinct().ToList();

        // 4. 批量获取行情 + 汇率
        var quotes = await GetBatchQuotesAsync(allSecIds, ct);
        var fxRates = await GetFxRatesAsync(ct);
        _logger.LogDebug("FX rates: USD/CNY={UsdPct:F2}%, HKD/CNY={HkdPct:F2}%",
            fxRates.GetValueOrDefault("USD"), fxRates.GetValueOrDefault("HKD"));

        // 5. 加权计算（含汇率修正 + 基准补全）
        var result = new Dictionary<string, decimal>();
        foreach (var (code, holdings) in fundHoldings)
        {
            // 5a. 持仓股票加权
            decimal stockWeightedSum = 0;
            decimal stockTotalWeight = 0;
            foreach (var h in holdings)
            {
                if (quotes.TryGetValue(h.SecId, out var chgPct))
                {
                    var fxAdj = GetFxAdjustment(h.NewTexch, fxRates);
                    stockWeightedSum += (chgPct + fxAdj) * h.Weight;
                    stockTotalWeight += h.Weight;
                }
            }

            if (stockTotalWeight <= 0)
                continue;

            var stockChange = stockWeightedSum / stockTotalWeight;
            var stockCoverage = stockTotalWeight / 100m; // 占基金比例

            // 5b. 基准指数加权（补全未覆盖部分）
            decimal benchmarkChange = 0;
            if (fundBenchmarks.TryGetValue(code, out var bench) && stockCoverage < 1)
            {
                decimal benchWeightedSum = 0;
                decimal benchTotalWeight = 0;
                foreach (var c in bench)
                {
                    // 存款/债券类 SecId 为空，变动≈0
                    var idxChg = string.IsNullOrEmpty(c.SecId) ? 0 : quotes.GetValueOrDefault(c.SecId);
                    var fxFxAdj = GetFxAdjustment(c.Currency, fxRates);
                    benchWeightedSum += (idxChg + fxFxAdj) * c.Weight;
                    benchTotalWeight += c.Weight;
                }
                if (benchTotalWeight > 0)
                    benchmarkChange = benchWeightedSum / benchTotalWeight;
            }

            // 5c. 混合估值：有基准时补全未覆盖部分，无基准时直接用股票加权
            decimal estimate;
            if (fundBenchmarks.ContainsKey(code) && stockCoverage < 1)
                estimate = stockCoverage * stockChange + (1 - stockCoverage) * benchmarkChange;
            else
                estimate = stockChange;
            result[code] = estimate;
            _logger.LogDebug("QDII estimate for {Code}: {Pct:F2}% (stock={Stock:F2}%@{Cov:F1}%, bench={Bench:F2}%)",
                code, estimate, stockChange, stockTotalWeight, benchmarkChange);
        }

        _logger.LogInformation("QDII estimation: {Estimated}/{Total} funds estimated",
            result.Count, fundCodes.Count);
        return result;
    }

    private async Task<List<FundHolding>> GetHoldingsAsync(string fundCode, CancellationToken ct)
    {
        if (_cache.TryGetValue(fundCode, out var cached) && cached.Expiry > DateTime.UtcNow)
            return cached.Holdings;

        var url = $"{FundMNInverstPositionUrl}?FCODE={fundCode}&plat=Android&appType=ttjj&product=EFund&Version=1&deviceid=panmemory";

        try
        {
            using var msg = new HttpRequestMessage(HttpMethod.Get, url);
            msg.Headers.UserAgent.ParseAdd(MobileUserAgent);
            using var resp = await _httpClient.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("FundMNInverstPosition failed for {Code}: {Status}", fundCode, resp.StatusCode);
                return new List<FundHolding>();
            }

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("Datas", out var datas) || datas.ValueKind != JsonValueKind.Object)
                return new List<FundHolding>();

            if (!datas.TryGetProperty("fundStocks", out var stocks) || stocks.ValueKind != JsonValueKind.Array)
                return new List<FundHolding>();

            var holdings = new List<FundHolding>();
            foreach (var s in stocks.EnumerateArray())
            {
                var gpdm = s.TryGetProperty("GPDM", out var dm) && dm.ValueKind == JsonValueKind.String ? dm.GetString() : null;
                var jzblStr = s.TryGetProperty("JZBL", out var bl) && bl.ValueKind == JsonValueKind.String ? bl.GetString() : null;
                var newTexch = s.TryGetProperty("NEWTEXCH", out var te) && te.ValueKind == JsonValueKind.String ? te.GetString() : null;

                if (string.IsNullOrEmpty(gpdm) || string.IsNullOrEmpty(newTexch))
                    continue;
                if (!decimal.TryParse(jzblStr, out var weight) || weight <= 0)
                    continue;

                holdings.Add(new FundHolding($"{newTexch}.{gpdm}", weight, newTexch));
            }

            _cache[fundCode] = (holdings, DateTime.UtcNow + CacheTtl);
            _logger.LogDebug("Loaded {Count} holdings for {Code}", holdings.Count, fundCode);
            return holdings;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "FundMNInverstPosition fetch failed for {Code}", fundCode);
            return new List<FundHolding>();
        }
    }

    /// <summary>
    /// 获取 USD/CNY 和 HKD/CNY 中间价涨跌幅（市场 120）。
    /// f3 = 中间价变动%，正值=人民币贬值（利好 QDII），负值=人民币升值。
    /// </summary>
    private async Task<Dictionary<string, decimal>> GetFxRatesAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, decimal>();
        // 120.USDCNYC=美元人民币中间价, 120.HKDCNYC=港币人民币中间价
        var secIds = new[] { "120.USDCNYC", "120.HKDCNYC" };
        var quotes = await GetBatchQuotesAsync(secIds.ToList(), ct);

        if (quotes.TryGetValue("120.USDCNYC", out var usdPct))
            result["USD"] = usdPct;
        if (quotes.TryGetValue("120.HKDCNYC", out var hkdPct))
            result["HKD"] = hkdPct;

        return result;
    }

    /// <summary>
    /// 获取基金基准指数（BENCH 字段），解析为指数成分。24h 缓存。
    /// </summary>
    private async Task<List<BenchmarkComponent>> GetBenchmarkAsync(string fundCode, CancellationToken ct)
    {
        if (_benchCache.TryGetValue(fundCode, out var cached) && cached.Expiry > DateTime.UtcNow)
            return cached.Components;

        var url = $"{FundMNNBasicInformationUrl}?FCODE={fundCode}&plat=Android&appType=ttjj&product=EFund&Version=1&deviceid=panmemory";
        try
        {
            using var msg = new HttpRequestMessage(HttpMethod.Get, url);
            msg.Headers.UserAgent.ParseAdd(MobileUserAgent);
            using var resp = await _httpClient.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode)
                return new List<BenchmarkComponent>();

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("Datas", out var datas) || datas.ValueKind != JsonValueKind.Object)
                return new List<BenchmarkComponent>();

            var benchText = datas.TryGetProperty("BENCH", out var b) && b.ValueKind == JsonValueKind.String
                ? b.GetString() : null;

            var components = ParseBenchmark(benchText);
            _benchCache[fundCode] = (components, DateTime.UtcNow + CacheTtl);
            _logger.LogDebug("Loaded {Count} benchmark components for {Code}: {Bench}",
                components.Count, fundCode, benchText?.Length > 60 ? benchText[..60] + "..." : benchText);
            return components;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogDebug(ex, "Failed to fetch benchmark for {Code}", fundCode);
            return new List<BenchmarkComponent>();
        }
    }

    /// <summary>
    /// 解析基准文本，提取已知指数权重。存款/债券类记为 SecId=""（变动≈0）。
    /// 例："恒生指数收益率×65%+标普500指数收益率×15%+银行活期存款利率×20%"
    /// </summary>
    private static List<BenchmarkComponent> ParseBenchmark(string? benchText)
    {
        var result = new List<BenchmarkComponent>();
        if (string.IsNullOrEmpty(benchText))
            return result;

        var parts = benchText.Split('+', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            // 提取百分比：×N% 或 *N%
            var match = Regex.Match(part, @"[×*]\s*(\d+(?:\.\d+)?)\s*%");
            if (!match.Success || !decimal.TryParse(match.Groups[1].Value, out var weight) || weight <= 0)
                continue;

            // 匹配已知指数名
            var matched = false;
            foreach (var (name, (secId, currency)) in IndexMap)
            {
                if (part.Contains(name))
                {
                    result.Add(new BenchmarkComponent(secId, weight, currency));
                    matched = true;
                    break;
                }
            }

            // 未匹配的指数/存款/债券 → SecId=""，变动≈0
            if (!matched)
                result.Add(new BenchmarkComponent("", weight, "CNY"));
        }

        return result;
    }

    /// <summary>汇率修正：市场ID 或币种 → FX 变动。</summary>
    private static decimal GetFxAdjustment(string marketOrCurrency, Dictionary<string, decimal> fxRates) =>
        marketOrCurrency switch
        {
            "105" or "106" or "USD" => fxRates.GetValueOrDefault("USD"),
            "116" or "HKD" => fxRates.GetValueOrDefault("HKD"),
            _ => 0
        };

    private async Task<Dictionary<string, decimal>> GetBatchQuotesAsync(List<string> secIds, CancellationToken ct)
    {
        var result = new Dictionary<string, decimal>();

        foreach (var batch in secIds.Chunk(QuoteBatchSize))
        {
            var secidParam = string.Join(',', batch);
            var url = $"{Push2QuoteUrl}?secids={secidParam}&fields=f2,f3,f12,f13,f14&fltt=2";

            try
            {
                using var msg = new HttpRequestMessage(HttpMethod.Get, url);
                msg.Headers.UserAgent.ParseAdd(MobileUserAgent);
                using var resp = await _httpClient.SendAsync(msg, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("push2 quote batch failed: {Status}", resp.StatusCode);
                    continue;
                }

                var body = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(body);
                if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                {
                    _logger.LogDebug("push2 response has no data object: {Body}", body[..Math.Min(200, body.Length)]);
                    continue;
                }
                if (!data.TryGetProperty("diff", out var diff) || diff.ValueKind != JsonValueKind.Array)
                {
                    _logger.LogDebug("push2 response has no diff array: {Body}", body[..Math.Min(200, body.Length)]);
                    continue;
                }

                _logger.LogDebug("push2 batch returned {Count} quotes", diff.GetArrayLength());

                foreach (var d in diff.EnumerateArray())
                {
                    var code = d.TryGetProperty("f12", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                    // f13 = 市场ID（与 NEWTEXCH 一致），用于构建完整 secid
                    var marketId = d.TryGetProperty("f13", out var m) ? m.GetRawText() : null;
                    if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(marketId))
                        continue;

                    // f3 涨跌幅%：fltt=2 时为 JSON number，也可能为 string
                    if (d.TryGetProperty("f3", out var f3))
                    {
                        decimal chgPct = f3.ValueKind == JsonValueKind.Number
                            ? (f3.TryGetDecimal(out var n) ? n : 0)
                            : (f3.ValueKind == JsonValueKind.String && decimal.TryParse(f3.GetString(), out var s) ? s : 0);
                        result[$"{marketId}.{code}"] = chgPct;
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "push2 quote batch failed ({Count} secids)", batch.Length);
            }
        }

        return result;
    }
}
