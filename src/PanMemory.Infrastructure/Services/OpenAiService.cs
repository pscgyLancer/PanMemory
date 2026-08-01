using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PanMemory.Domain.Dtos;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Infrastructure.Services;

public class OpenAiService : IAiService
{
    private const string UnconfiguredMessage = "AI 功能未配置，请在 appsettings 中设置 AI:ApiKey";

    private readonly HttpClient _httpClient;
    private readonly AiOptions _options;
    private readonly PanMemoryDbContext _db;
    private readonly IHoldingDerivationService _derivationService;
    private readonly ILogger<OpenAiService> _logger;

    public OpenAiService(
        HttpClient httpClient,
        IOptions<AiOptions> options,
        PanMemoryDbContext db,
        IHoldingDerivationService derivationService,
        ILogger<OpenAiService> logger)
    {
        _options = options.Value;
        _db = db;
        _derivationService = derivationService;
        _logger = logger;

        httpClient.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        httpClient.Timeout = TimeSpan.FromSeconds(60);
        if (!string.IsNullOrEmpty(_options.ApiKey))
        {
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        }
        _httpClient = httpClient;
    }

    public async Task<string> ChatAsync(string userMessage, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey)) return UnconfiguredMessage;

        var systemPrompt = await BuildContextPromptAsync(ct);
        return await SendAsync(systemPrompt, userMessage, ct);
    }

    public async Task<string> GetDailyAdviceAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey)) return UnconfiguredMessage;

        var holdings = await LoadHoldingsAsync(ct);
        var systemPrompt = "你是一位专业的基金投资顾问。请基于用户的当前持仓数据，给出今日的操作建议。" +
                           "针对每只基金，分析其当前盈亏状况、持有天数，给出加仓、减仓、止盈、止损或继续持有的建议。" +
                           "回答使用简体中文，使用 markdown 格式，结构清晰，不超过 800 字。";
        var userPrompt = BuildHoldingsText(holdings, "以下是当前持仓数据，请给出今日操作建议：");
        return await SendAsync(systemPrompt, userPrompt, ct);
    }

    public async Task<string> GetDailyReviewAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey)) return UnconfiguredMessage;

        var holdings = await LoadHoldingsAsync(ct);
        var systemPrompt = "你是一位基金投资复盘教练。请基于用户今日持仓的盈亏情况，做一次每日复盘。" +
                           "总结整体表现、盈亏分布、需要关注的风险点，并给出后续关注事项。" +
                           "回答使用简体中文，使用 markdown 格式，结构清晰，不超过 800 字。";
        var userPrompt = BuildHoldingsText(holdings, "以下是今日持仓数据，请生成每日复盘：");
        return await SendAsync(systemPrompt, userPrompt, ct);
    }

    public async Task<List<ParsedHolding>> ParseHoldingsScreenshotAsync(byte[] imageBytes, string contentType, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey)) return new List<ParsedHolding>();

        var base64 = Convert.ToBase64String(imageBytes);
        var dataUrl = $"data:{contentType};base64,{base64}";

        var systemPrompt = "你是一个基金持仓截图解析助手。请从用户上传的持仓截图中提取每只基金的信息，以 JSON 数组格式返回。" +
                           "每个元素包含：fundCode（基金代码，6位数字字符串）、fundName（基金名称）、marketValue（持有金额/市值，数字）、pnl（持有收益，数字，可为负）。" +
                           "只返回 JSON 数组，不要 markdown 代码块，不要其他文字。如果无法识别基金代码，fundCode 填空字符串。";

        var payload = new
        {
            model = _options.Model,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = new object[]
                {
                    new { type = "text", text = "请解析这张持仓截图：" },
                    new { type = "image_url", image_url = new { url = dataUrl } }
                }},
            },
            max_tokens = _options.MaxTokens,
            temperature = 0.2,
        };

        using var resp = await _httpClient.PostAsync("chat/completions", BuildJsonContent(payload), ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogError("OpenAI vision failed: {Status} {Body}", resp.StatusCode, text);
            return new List<ParsedHolding>();
        }

        using var doc = JsonDocument.Parse(text);
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;

        return ParseHoldingsJson(content);
    }

    private static List<ParsedHolding> ParseHoldingsJson(string content)
    {
        var json = content.Trim();
        // 去掉可能的 markdown 代码块包裹
        if (json.StartsWith("```"))
        {
            var firstNewline = json.IndexOf('\n');
            if (firstNewline > 0) json = json[(firstNewline + 1)..];
            if (json.EndsWith("```")) json = json[..^3];
            json = json.Trim();
        }

        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return JsonSerializer.Deserialize<List<ParsedHolding>>(json, options) ?? new List<ParsedHolding>();
        }
        catch
        {
            return new List<ParsedHolding>();
        }
    }

    private async Task<string> SendAsync(string systemPrompt, string userPrompt, CancellationToken ct)
    {
        var payload = new
        {
            model = _options.Model,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt },
            },
            max_tokens = _options.MaxTokens,
            temperature = 0.7,
        };

        using var resp = await _httpClient.PostAsync("chat/completions", BuildJsonContent(payload), ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogError("OpenAI chat failed: {Status} {Body}", resp.StatusCode, text);
            return $"AI 调用失败（HTTP {(int)resp.StatusCode}）。请检查配置或稍后重试。";
        }

        using var doc = JsonDocument.Parse(text);
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();
        return content ?? string.Empty;
    }

    private async Task<string> BuildContextPromptAsync(CancellationToken ct)
    {
        var holdings = await LoadHoldingsAsync(ct);
        var ctx = BuildHoldingsText(holdings, "以下是用户当前持仓数据，可作为对话上下文参考：");
        return "你是 PanMemory 基金持仓管理系统的 AI 助手，专注于基金投资领域。" +
               "请使用简体中文回答。回答时若涉及代码请使用 markdown 代码块。" +
               "若用户问题与持仓数据相关，可参考下方上下文。\n\n" + ctx;
    }

    private record HoldingSummary(
        string AccountName,
        string FundCode,
        string FundName,
        decimal CurrentMarketValue,
        decimal PnlTotal,
        decimal PnlTotalPct,
        decimal PnlToday,
        decimal LatestNav,
        DateTime? LatestNavDate,
        int HoldingDays);

    private async Task<List<HoldingSummary>> LoadHoldingsAsync(CancellationToken ct)
    {
        var views = await _derivationService.DeriveAllAsync(ct);

        var fundCodes = views.Select(v => v.FundCode).Distinct().ToList();
        var funds = await _db.Funds.AsNoTracking()
            .Where(f => fundCodes.Contains(f.Code))
            .ToDictionaryAsync(f => f.Code, ct);

        return views.Select(v =>
        {
            funds.TryGetValue(v.FundCode, out var fund);
            return new HoldingSummary(
                v.AccountName,
                v.FundCode,
                v.FundName,
                v.CurrentMarketValue,
                v.PnlTotal,
                v.PnlTotalPct,
                v.PnlToday,
                fund?.LatestNav ?? 0m,
                fund?.LatestNavDate,
                v.HoldingDays);
        }).ToList();
    }

    private static string BuildHoldingsText(List<HoldingSummary> holdings, string header)
    {
        var sb = new StringBuilder();
        sb.AppendLine(header);
        sb.AppendLine();

        if (holdings.Count == 0)
        {
            sb.AppendLine("（暂无持仓数据）");
            return sb.ToString();
        }

        sb.AppendLine("| 账户 | 基金代码 | 基金名称 | 最新净值 | 持有金额 | 持有收益 | 总涨跌% | 今日盈亏 | 持有天数 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");

        foreach (var h in holdings)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2} | {3:F4} | {4:F2} | {5:F2} | {6:P2} | {7:F2} | {8} |",
                h.AccountName,
                h.FundCode,
                h.FundName,
                h.LatestNav,
                h.CurrentMarketValue,
                h.PnlTotal,
                h.PnlTotalPct,
                h.PnlToday,
                h.HoldingDays));
        }

        var totalMarketValue = holdings.Sum(h => h.CurrentMarketValue);
        var totalPnl = holdings.Sum(h => h.PnlTotal);
        var totalToday = holdings.Sum(h => h.PnlToday);
        sb.AppendLine();
        sb.AppendLine($"**合计**：持有金额 {totalMarketValue:F2}，累计收益 {totalPnl:F2}，今日盈亏 {totalToday:F2}");
        return sb.ToString();
    }

    private static HttpContent BuildJsonContent(object payload)
    {
        var json = JsonSerializer.Serialize(payload);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        return content;
    }
}
