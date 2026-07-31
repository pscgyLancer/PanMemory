using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Dtos;
using PanMemory.Domain.Exceptions;
using PanMemory.Domain.Services;

namespace PanMemory.Infrastructure.Clients;

public class EastMoneyFundNavClient : IFundNavClient
{
    // ponytail: fundgz.1234567.com.cn 实时估值接口已于 2026-07-21 被东方财富下线，
    // 返回 404 HTML 页面。改为统一走 pingzhongdata（只含收盘净值，无盘中估值）。
    // 升级路径：若需盘中估值，可对接新浪 ETF 行情（仅指数基金有对应 ETF）。
    private const string PingzhongdataBaseUrl = "https://fund.eastmoney.com";
    private const string HistoryBaseUrl = "https://api.fund.eastmoney.com";
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36";

    private static readonly Regex VarNamePattern = new(@"var\s+fS_name\s*=\s*""([^""]+)""", RegexOptions.Compiled);

    private readonly HttpClient _httpClient;
    private readonly ILogger<EastMoneyFundNavClient> _logger;

    public EastMoneyFundNavClient(HttpClient httpClient, ILogger<EastMoneyFundNavClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public async Task<EstimationDto?> GetEstimationAsync(string fundCode, CancellationToken ct = default)
    {
        try
        {
            // pingzhongdata 返回 JS 脚本，含 fS_name、Data_netWorthTrend（历史净值数组）
            using var resp = await _httpClient.GetAsync($"{PingzhongdataBaseUrl}/pingzhongdata/{fundCode}.js", ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("pingzhongdata fetch failed for {FundCode}: {Status}", fundCode, resp.StatusCode);
                return null;
            }

            var text = await resp.Content.ReadAsStringAsync(ct);

            var nameMatch = VarNamePattern.Match(text);
            var name = nameMatch.Success && nameMatch.Groups.Count > 1 ? nameMatch.Groups[1].Value : fundCode;

            // Data_netWorthTrend = [{x:... , y:[nav, cumulativeNav, changePct, ...], equityReturn:...}, ...]
            // 用正则提取最后一个 {y:[...]} 块作为最新净值
            var netWorthMatch = Regex.Match(text, @"Data_netWorthTrend\s*=\s*(\[.+?\]);", RegexOptions.Singleline);
            if (!netWorthMatch.Success)
            {
                _logger.LogWarning("Data_netWorthTrend not found for {FundCode}", fundCode);
                return null;
            }

            using var arrDoc = JsonDocument.Parse(netWorthMatch.Groups[1].Value);
            var arr = arrDoc.RootElement.EnumerateArray().ToArray();
            if (arr.Length == 0) return null;

            var last = arr[^1];
            // 实际结构: {x: <unix ms>, y: <单位净值>, equityReturn: <涨跌幅>, unitMoney: ""}
            var x = last.GetProperty("x").GetInt64();
            var date = DateTimeOffset.FromUnixTimeMilliseconds(x).LocalDateTime.Date;
            var unitNav = last.GetProperty("y").GetDecimal();
            decimal? changePct = last.TryGetProperty("equityReturn", out var er) && er.ValueKind == JsonValueKind.Number
                ? er.GetDecimal() : null;

            return new EstimationDto
            {
                FundCode = fundCode,
                Name = name,
                LastNavDate = date,
                LastNav = unitNav,
                // 盘中估值接口已下线；equityReturn 为最新净值日涨跌幅（百分数，如 0.50 = +0.50%）
                EstimatedNav = null,
                EstimatedChangePct = changePct,
                EstimatedTime = null,
            };
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "pingzhongdata fetch timeout for {FundCode}", fundCode);
            throw new FundNavFetchException(fundCode, $"Timeout fetching pingzhongdata for {fundCode}", ex);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "pingzhongdata fetch error for {FundCode}", fundCode);
            throw new FundNavFetchException(fundCode, $"Error fetching pingzhongdata for {fundCode}", ex);
        }
    }

    public async Task<List<NavHistoryDto>> GetHistoryAsync(string fundCode, DateTime startDate, DateTime endDate, CancellationToken ct = default)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Get,
            $"{HistoryBaseUrl}/f10/lsjz?fundCode={fundCode}&pageIndex=1&pageSize=10000&startDate={startDate:yyyy-MM-dd}&endDate={endDate:yyyy-MM-dd}");
        msg.Headers.Referrer = new Uri("https://fundf10.eastmoney.com/");
        msg.Headers.UserAgent.ParseAdd(UserAgent);

        try
        {
            var resp = await _httpClient.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("History fetch failed for {FundCode}: {Status}", fundCode, resp.StatusCode);
                throw new FundNavFetchException(fundCode, $"History fetch status {resp.StatusCode}");
            }

            var text = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;

            if (!root.TryGetProperty("Data", out var data) || !data.TryGetProperty("LSJZList", out var list))
            {
                _logger.LogWarning("History LSJZList missing for {FundCode}", fundCode);
                return new List<NavHistoryDto>();
            }

            var result = new List<NavHistoryDto>();
            foreach (var item in list.EnumerateArray())
            {
                var dateStr = item.GetProperty("FSRQ").GetString();
                var navStr = item.GetProperty("DWJZ").GetString();
                var cumStr = item.TryGetProperty("LJJZ", out var cumProp) ? cumProp.GetString() : null;
                var chgStr = item.TryGetProperty("JZZZL", out var chgProp) ? chgProp.GetString() : null;

                if (DateTime.TryParse(dateStr, out var date) && decimal.TryParse(navStr, out var nav))
                {
                    result.Add(new NavHistoryDto
                    {
                        Date = date,
                        UnitNav = nav,
                        CumulativeNav = decimal.TryParse(cumStr, out var cum) ? cum : null,
                        ChangePct = decimal.TryParse(chgStr, out var chg) ? chg : null,
                    });
                }
            }

            return result.OrderBy(x => x.Date).ToList();
        }
        catch (FundNavFetchException) { throw; }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "History fetch timeout for {FundCode}", fundCode);
            throw new FundNavFetchException(fundCode, $"Timeout fetching history for {fundCode}", ex);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "History fetch error for {FundCode}", fundCode);
            throw new FundNavFetchException(fundCode, $"Error fetching history for {fundCode}", ex);
        }
    }
}
