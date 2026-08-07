using System.Text.Json;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Dtos;
using PanMemory.Domain.Exceptions;
using PanMemory.Domain.Services;

namespace PanMemory.Infrastructure.Clients;

public class EastMoneyFundNavClient : IFundNavClient
{
    private const string FundMNFInfoUrl = "https://fundmobapi.eastmoney.com/FundMNewApi/FundMNFInfo";
    private const string FundMNHisNetListUrl = "https://fundmobapi.eastmoney.com/FundMNewApi/FundMNHisNetList";
    private const int BatchSize = 50;
    private const string MobileUserAgent =
        "Mozilla/5.0 (Linux; Android 10) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Mobile Safari/537.36";

    private readonly HttpClient _httpClient;
    private readonly ILogger<EastMoneyFundNavClient> _logger;

    public EastMoneyFundNavClient(HttpClient httpClient, ILogger<EastMoneyFundNavClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<List<EstimationDto>> GetBatchEstimationsAsync(IReadOnlyCollection<string> fundCodes, CancellationToken ct = default)
    {
        var result = new List<EstimationDto>();

        foreach (var batch in fundCodes.Chunk(BatchSize))
        {
            var url = $"{FundMNFInfoUrl}?pageIndex=1&pageSize=50&plat=Android&appType=ttjj&product=EFund&Version=1&deviceid=panmemory&Fcodes={string.Join(',', batch)}";

            try
            {
                using var msg = new HttpRequestMessage(HttpMethod.Get, url);
                msg.Headers.UserAgent.ParseAdd(MobileUserAgent);
                using var resp = await _httpClient.SendAsync(msg, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("FundMNFInfo batch failed: {Status}", resp.StatusCode);
                    continue;
                }

                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                if (doc.RootElement.TryGetProperty("Datas", out var datas) && datas.ValueKind == JsonValueKind.Array)
                {
                    foreach (var d in datas.EnumerateArray())
                    {
                        var code = d.GetProperty("FCODE").GetString()!;
                        var name = d.TryGetProperty("SHORTNAME", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : code;

                        var navStr = d.TryGetProperty("NAV", out var nv) && nv.ValueKind == JsonValueKind.String ? nv.GetString() : null;
                        var pdateStr = d.TryGetProperty("PDATE", out var pd) && pd.ValueKind == JsonValueKind.String ? pd.GetString() : null;
                        var navChgRtStr = d.TryGetProperty("NAVCHGRT", out var nr) && nr.ValueKind == JsonValueKind.String ? nr.GetString() : null;

                        var gszStr = d.TryGetProperty("GSZ", out var gs) && gs.ValueKind == JsonValueKind.String ? gs.GetString() : null;
                        var gszzlStr = d.TryGetProperty("GSZZL", out var gz) && gz.ValueKind == JsonValueKind.String ? gz.GetString() : null;
                        var gztimeStr = d.TryGetProperty("GZTIME", out var gt) && gt.ValueKind == JsonValueKind.String ? gt.GetString() : null;

                        decimal? nav = decimal.TryParse(navStr, out var nv2) ? nv2 : null;
                        DateTime? pdate = DateTime.TryParse(pdateStr, out var pd2) ? pd2 : null;
                        decimal? navChgRt = decimal.TryParse(navChgRtStr, out var nr2) ? nr2 : null;

                        decimal? gsz = decimal.TryParse(gszStr, out var gs2) ? gs2 : null;
                        decimal? gszzl = decimal.TryParse(gszzlStr, out var gz2) ? gz2 : null;
                        DateTime? gztime = DateTime.TryParse(gztimeStr, out var gt2) ? gt2 : null;

                        result.Add(new EstimationDto
                        {
                            FundCode = code,
                            Name = name,
                            LastNav = nav ?? 0,
                            LastNavDate = pdate ?? default,
                            EstimatedNav = gsz,
                            EstimatedChangePct = gszzl ?? navChgRt, // 有估值取估值涨跌，无估值取净值日涨跌
                            NavChangePct = navChgRt,
                            EstimatedTime = gztime,
                        });
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "FundMNFInfo batch fetch failed ({Count} codes)", batch.Length);
            }
        }

        return result;
    }

    public async Task<EstimationDto?> GetEstimationAsync(string fundCode, CancellationToken ct = default)
    {
        var list = await GetBatchEstimationsAsync(new[] { fundCode }, ct);
        return list.FirstOrDefault();
    }

    public async Task<List<NavHistoryDto>> GetHistoryAsync(string fundCode, DateTime startDate, DateTime endDate, CancellationToken ct = default)
    {
        var url = $"{FundMNHisNetListUrl}?FCODE={fundCode}&pageIndex=1&pageSize=40000&plat=Android&appType=ttjj&product=EFund&Version=1&deviceid=panmemory";

        try
        {
            using var msg = new HttpRequestMessage(HttpMethod.Get, url);
            msg.Headers.UserAgent.ParseAdd(MobileUserAgent);
            using var resp = await _httpClient.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("FundMNHisNetList fetch failed for {FundCode}: {Status}", fundCode, resp.StatusCode);
                throw new FundNavFetchException(fundCode, $"History fetch status {resp.StatusCode}");
            }

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("Datas", out var datas) || datas.ValueKind != JsonValueKind.Array)
            {
                return new List<NavHistoryDto>();
            }

            var result = new List<NavHistoryDto>();
            foreach (var item in datas.EnumerateArray())
            {
                var dateStr = item.TryGetProperty("FSRQ", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
                var navStr = item.TryGetProperty("DWJZ", out var nv) && nv.ValueKind == JsonValueKind.String ? nv.GetString() : null;

                if (DateTime.TryParse(dateStr, out var date) && decimal.TryParse(navStr, out var nav)
                    && date >= startDate && date <= endDate)
                {
                    var cumStr = item.TryGetProperty("LJJZ", out var cv) && cv.ValueKind == JsonValueKind.String ? cv.GetString() : null;
                    var chgStr = item.TryGetProperty("JZZZL", out var cg) && cg.ValueKind == JsonValueKind.String ? cg.GetString() : null;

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
            _logger.LogWarning(ex, "FundMNHisNetList fetch timeout for {FundCode}", fundCode);
            throw new FundNavFetchException(fundCode, $"Timeout fetching history for {fundCode}", ex);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "FundMNHisNetList fetch error for {FundCode}", fundCode);
            throw new FundNavFetchException(fundCode, $"Error fetching history for {fundCode}", ex);
        }
    }
}
