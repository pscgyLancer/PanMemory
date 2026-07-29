using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Dtos;
using PanMemory.Domain.Services;

namespace PanMemory.Infrastructure.Clients;

/// <summary>
/// 新浪基金盘中估值客户端（hq.sinajs.cn 的 fu_ 前缀，重仓股穿透估算）。
/// 响应形如：var hq_str_fu_161725="名称,16:04:00,估算净值,昨日净值,累计净值,0,估算涨跌%,2026-07-28,估算净值2,估算涨跌%2";
/// QDII 无法估值，会返回旧日期数据，由调用方按 EstimatedTime 日期过滤。
/// </summary>
public class SinaFundEstimationClient : IFundEstimationClient
{
    private const string BaseUrl = "https://hq.sinajs.cn/list=";
    private const int BatchSize = 50; // 控制 URL 长度，新浪支持批量逗号分隔
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36";

    private static readonly Regex LinePattern = new(@"hq_str_fu_(\d{6})=""([^""]*)""", RegexOptions.Compiled);

    private readonly HttpClient _httpClient;
    private readonly ILogger<SinaFundEstimationClient> _logger;

    public SinaFundEstimationClient(HttpClient httpClient, ILogger<SinaFundEstimationClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
        _httpClient.DefaultRequestHeaders.Referrer = new Uri("https://finance.sina.com.cn");
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public async Task<List<EstimationDto>> GetEstimationsAsync(IReadOnlyCollection<string> fundCodes, CancellationToken ct = default)
    {
        var result = new List<EstimationDto>();

        foreach (var batch in fundCodes.Chunk(BatchSize))
        {
            var url = BaseUrl + string.Join(',', batch.Select(c => "fu_" + c));
            string text;
            try
            {
                var bytes = await _httpClient.GetByteArrayAsync(url, ct);
                // 响应为 GBK，但只用 ASCII 的数字/日期字段（GBK 双字节的第二字节 >= 0x40，
                // 不会误产生逗号/引号），用 Latin1 无损解码，中文名称乱码但不使用。
                text = Encoding.Latin1.GetString(bytes);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Sina estimation batch fetch failed ({Count} codes)", batch.Length);
                continue; // 估值是 best-effort，单批失败不影响其他批
            }

            foreach (Match m in LinePattern.Matches(text))
            {
                var code = m.Groups[1].Value;
                var fields = m.Groups[2].Value.Split(',');
                if (fields.Length < 10)
                {
                    if (fields.Length > 1) // 空串说明代码不存在，无需告警
                        _logger.LogWarning("Sina estimation unexpected field count {Count} for {Code}", fields.Length, code);
                    continue;
                }

                if (!decimal.TryParse(fields[2], NumberStyles.Any, CultureInfo.InvariantCulture, out var estNav) ||
                    !decimal.TryParse(fields[6], NumberStyles.Any, CultureInfo.InvariantCulture, out var changePct) ||
                    !DateTime.TryParse(fields[7], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    _logger.LogWarning("Sina estimation parse failed for {Code}: {Raw}", code, m.Groups[2].Value);
                    continue;
                }

                decimal.TryParse(fields[3], NumberStyles.Any, CultureInfo.InvariantCulture, out var lastNav);
                TimeSpan.TryParse(fields[1], CultureInfo.InvariantCulture, out var time);

                result.Add(new EstimationDto
                {
                    FundCode = code,
                    Name = string.Empty, // GBK 名称不解码，基金名以库中为准
                    LastNav = lastNav,
                    LastNavDate = date,
                    EstimatedNav = estNav,
                    EstimatedChangePct = changePct, // 百分数，如 2.57 = +2.57%
                    EstimatedTime = date + time,
                });
            }
        }

        return result;
    }
}
