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
    private const string EstimationBaseAddress = "https://fundgz.1234567.com.cn";
    private const string HistoryBaseUrl = "https://api.fund.eastmoney.com";
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36";

    private static readonly Regex JsonpPattern = new(@"jsonpgz\((.+)\);", RegexOptions.Compiled);

    private readonly HttpClient _httpClient;
    private readonly ILogger<EastMoneyFundNavClient> _logger;

    public EastMoneyFundNavClient(HttpClient httpClient, ILogger<EastMoneyFundNavClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _httpClient.BaseAddress = new Uri(EstimationBaseAddress);
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public async Task<EstimationDto?> GetEstimationAsync(string fundCode, CancellationToken ct = default)
    {
        var ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var url = $"/js/{fundCode}.js?rt={ts}";

        try
        {
            var resp = await _httpClient.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Estimation fetch failed for {FundCode}: {Status}", fundCode, resp.StatusCode);
                return null;
            }

            var text = await resp.Content.ReadAsStringAsync(ct);
            var match = JsonpPattern.Match(text);
            if (!match.Success)
            {
                _logger.LogWarning("Estimation JSONP parse failed for {FundCode}", fundCode);
                return null;
            }

            var json = match.Groups[1].Value;
            using var doc = JsonDocument.Parse(json);
            var data = doc.RootElement;

            return new EstimationDto
            {
                FundCode = data.GetProperty("fundcode").GetString() ?? fundCode,
                Name = data.GetProperty("name").GetString() ?? "",
                LastNavDate = DateTime.TryParse(data.GetProperty("jzrq").GetString(), out var jzrq) ? jzrq : DateTime.Today,
                LastNav = decimal.TryParse(data.GetProperty("dwjz").GetString(), out var dwjz) ? dwjz : 0m,
                EstimatedNav = decimal.TryParse(data.GetProperty("gsz").GetString(), out var gsz) ? gsz : null,
                EstimatedChangePct = decimal.TryParse(data.GetProperty("gszzl").GetString(), out var gszzl) ? gszzl : null,
                EstimatedTime = DateTime.TryParseExact(
                    data.GetProperty("gztime").GetString(),
                    "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gztime) ? gztime : null,
            };
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Estimation fetch timeout for {FundCode}", fundCode);
            throw new FundNavFetchException(fundCode, $"Timeout fetching estimation for {fundCode}", ex);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Estimation fetch error for {FundCode}", fundCode);
            throw new FundNavFetchException(fundCode, $"Error fetching estimation for {fundCode}", ex);
        }
    }

    public async Task<List<NavHistoryDto>> GetHistoryAsync(string fundCode, DateTime startDate, DateTime endDate, CancellationToken ct = default)
    {
        // 历史净值接口在 fundgz 域名不行，需换 api.fund.eastmoney.com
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

            // 接口返回 { Data: { LSJZList: [...] }, ErrCode: 0 }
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
