using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api.Controllers;

[ApiController]
[AllowAnonymous]
public class McpController : ControllerBase
{
    private static readonly ConcurrentDictionary<string, Channel<string>> _sessions = new();

    private readonly PanMemoryDbContext _db;
    private readonly string _mcpApiKey;

    public McpController(PanMemoryDbContext db, IConfiguration config)
    {
        _db = db;
        _mcpApiKey = config["Mcp:ApiKey"] ?? "panmemory-mcp-key";
    }

    [HttpGet("/mcp")]
    public async Task Sse(CancellationToken ct)
    {
        if (!CheckApiKey())
        {
            Response.StatusCode = 401;
            return;
        }

        var sessionId = Guid.NewGuid().ToString("N");
        var channel = Channel.CreateUnbounded<string>();
        _sessions[sessionId] = channel;

        Response.ContentType = "text/event-stream";
        Response.Headers["Cache-Control"] = "no-cache";
        Response.Headers["Connection"] = "keep-alive";
        Response.Headers["X-Accel-Buffering"] = "no";

        await Response.WriteAsync($"event: endpoint\ndata: /mcp/messages?sessionId={sessionId}\n\n", ct);
        await Response.Body.FlushAsync(ct);

        try
        {
            await foreach (var msg in channel.Reader.ReadAllAsync(ct))
            {
                await Response.WriteAsync($"data: {msg}\n\n", ct);
                await Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            _sessions.TryRemove(sessionId, out _);
        }
    }

    [HttpPost("/mcp/messages")]
    public async Task<IActionResult> Messages([FromQuery] string? sessionId, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!CheckApiKey()) return Unauthorized();

        var hasId = body.TryGetProperty("id", out var idEl);
        var method = body.TryGetProperty("method", out var mEl) ? mEl.GetString() : null;

        var response = await HandleAsync(body, hasId ? idEl.Clone() : (JsonElement?)null, method, ct);

        if (!hasId) return Accepted();

        var json = JsonSerializer.Serialize(response);

        if (sessionId != null && _sessions.TryGetValue(sessionId, out var ch))
        {
            await ch.Writer.WriteAsync(json, ct);
            return Accepted();
        }

        return Content(json, "application/json");
    }

    private bool CheckApiKey() => Request.Headers["X-API-Key"] == _mcpApiKey;

    private async Task<object?> HandleAsync(JsonElement body, JsonElement? id, string? method, CancellationToken ct)
    {
        try
        {
            switch (method)
            {
                case "initialize":
                    return new
                    {
                        jsonrpc = "2.0",
                        id,
                        result = new
                        {
                            protocolVersion = "2024-11-05",
                            capabilities = new { tools = new { } },
                            serverInfo = new { name = "panmemory-mcp", version = "1.0.0" }
                        }
                    };
                case "notifications/initialized":
                    return null;
                case "tools/list":
                    return new { jsonrpc = "2.0", id, result = new { tools = GetToolDefinitions() } };
                case "tools/call":
                    {
                        var name = body.GetProperty("params").GetProperty("name").GetString();
                        var args = body.GetProperty("params").TryGetProperty("arguments", out var aEl) ? aEl : (JsonElement?)null;
                        var text = await CallToolAsync(name!, args, ct);
                        return new
                        {
                            jsonrpc = "2.0",
                            id,
                            result = new { content = new[] { new { type = "text", text } } }
                        };
                    }
                default:
                    return new { jsonrpc = "2.0", id, error = new { code = -32601, message = $"Method not found: {method}" } };
            }
        }
        catch (Exception ex)
        {
            return new { jsonrpc = "2.0", id, error = new { code = -32603, message = ex.Message } };
        }
    }

    private static object[] GetToolDefinitions() => new object[]
    {
        new { name = "list_accounts", description = "列出所有账户", inputSchema = new { type = "object", properties = new { } } },
        new { name = "list_holdings", description = "列出所有持仓，可选 accountId 过滤", inputSchema = new { type = "object", properties = new { accountId = new { type = "integer", description = "账户 ID" } } } },
        new { name = "get_holding", description = "获取单个持仓详情", inputSchema = new { type = "object", properties = new { holdingId = new { type = "integer", description = "持仓 ID" } }, required = new[] { "holdingId" } } },
        new { name = "list_transactions", description = "列出某持仓的交易记录", inputSchema = new { type = "object", properties = new { holdingId = new { type = "integer", description = "持仓 ID" } }, required = new[] { "holdingId" } } },
        new { name = "list_funds", description = "列出所有已入库基金及最新净值", inputSchema = new { type = "object", properties = new { } } },
        new { name = "sync_jd_holdings", description = "从京东金融同步持仓（需浏览器 cookie，暂不可用）", inputSchema = new { type = "object", properties = new { } } },
        new { name = "add_holding", description = "新增持仓（养基宝模式：录入持有金额与累计收益，后端反推份额）", inputSchema = new { type = "object", properties = new { accountId = new { type = "integer" }, fundCode = new { type = "string" }, currentMarketValue = new { type = "number" }, totalPnl = new { type = "number" } }, required = new[] { "accountId", "fundCode", "currentMarketValue", "totalPnl" } } },
        new { name = "update_holding", description = "更新持仓金额/收益", inputSchema = new { type = "object", properties = new { holdingId = new { type = "integer" }, currentMarketValue = new { type = "number" }, totalPnl = new { type = "number" } }, required = new[] { "holdingId", "currentMarketValue", "totalPnl" } } },
        new { name = "add_transaction", description = "新增交易记录（type: Purchase/Redemption/DividendReinvest/ManualDividend；申购 shares 为正，赎回为负）", inputSchema = new { type = "object", properties = new { holdingId = new { type = "integer" }, date = new { type = "string", format = "date" }, type = new { type = "string" }, shares = new { type = "number" }, pricePerShare = new { type = "number" }, amount = new { type = "number" }, fee = new { type = "number" }, note = new { type = "string" } }, required = new[] { "holdingId", "date", "type", "shares", "pricePerShare" } } }
    };

    private async Task<string> CallToolAsync(string name, JsonElement? args, CancellationToken ct)
    {
        return name switch
        {
            "list_accounts" => await ListAccountsAsync(ct),
            "list_holdings" => await ListHoldingsAsync(args, ct),
            "get_holding" => await GetHoldingAsync(args, ct),
            "list_transactions" => await ListTransactionsAsync(args, ct),
            "list_funds" => await ListFundsAsync(ct),
            "sync_jd_holdings" => "京东金融同步需要浏览器 cookie，请在前端使用 opencli skill 同步。",
            "add_holding" => await AddHoldingAsync(args, ct),
            "update_holding" => await UpdateHoldingAsync(args, ct),
            "add_transaction" => await AddTransactionAsync(args, ct),
            _ => $"未知工具: {name}"
        };
    }

    private async Task<string> ListAccountsAsync(CancellationToken ct)
    {
        var list = await _db.Accounts.AsNoTracking()
            .Select(a => new { a.Id, a.Name, a.CreatedAt })
            .ToListAsync(ct);
        return JsonSerializer.Serialize(list);
    }

    private async Task<string> ListHoldingsAsync(JsonElement? args, CancellationToken ct)
    {
        var query = _db.Holdings.AsNoTracking();
        if (args.HasValue && args.Value.TryGetProperty("accountId", out var aEl))
        {
            query = query.Where(h => h.AccountId == aEl.GetInt64());
        }
        var list = await query
            .Select(h => new
            {
                h.Id,
                h.AccountId,
                h.FundCode,
                h.FirstBuyDate,
                h.CurrentMarketValue,
                h.TotalPnl,
                h.UpdatedAt
            })
            .ToListAsync(ct);
        return JsonSerializer.Serialize(list);
    }

    private async Task<string> GetHoldingAsync(JsonElement? args, CancellationToken ct)
    {
        var id = args!.Value.GetProperty("holdingId").GetInt64();
        var h = await _db.Holdings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (h == null) return $"持仓 {id} 不存在";
        return JsonSerializer.Serialize(new
        {
            h.Id,
            h.AccountId,
            h.FundCode,
            h.FirstBuyDate,
            h.InitialSnapshotShares,
            h.InitialSnapshotCostPerShare,
            h.InitialSnapshotDate,
            h.CumulativeDividend,
            h.CurrentMarketValue,
            h.TotalPnl,
            h.UpdatedAt
        });
    }

    private async Task<string> ListTransactionsAsync(JsonElement? args, CancellationToken ct)
    {
        var holdingId = args!.Value.GetProperty("holdingId").GetInt64();
        var list = await _db.Transactions.AsNoTracking()
            .Where(t => t.HoldingId == holdingId)
            .OrderByDescending(t => t.Date)
            .Select(t => new { t.Id, t.HoldingId, t.Date, t.Type, t.Shares, t.PricePerShare, t.Amount, t.Fee, t.Note })
            .ToListAsync(ct);
        return JsonSerializer.Serialize(list);
    }

    private async Task<string> ListFundsAsync(CancellationToken ct)
    {
        var list = await _db.Funds.AsNoTracking()
            .Select(f => new { f.Code, f.Name, f.Type, f.LatestNav, f.LatestNavDate, f.LatestChangePct })
            .ToListAsync(ct);
        return JsonSerializer.Serialize(list);
    }

    private async Task<string> AddHoldingAsync(JsonElement? args, CancellationToken ct)
    {
        var a = args!.Value;
        var accountId = a.GetProperty("accountId").GetInt64();
        var fundCode = a.GetProperty("fundCode").GetString()!;
        var currentMarketValue = a.GetProperty("currentMarketValue").GetDecimal();
        var totalPnl = a.TryGetProperty("totalPnl", out var pnlEl) ? pnlEl.GetDecimal() : 0m;

        if (!await _db.Accounts.AnyAsync(x => x.Id == accountId, ct))
            return $"账户 {accountId} 不存在";
        if (await _db.Holdings.AnyAsync(h => h.AccountId == accountId && h.FundCode == fundCode, ct))
            return $"账户 {accountId} 下已存在基金 {fundCode} 的持仓";

        var fund = await _db.Funds.FirstOrDefaultAsync(f => f.Code == fundCode, ct);
        if (fund == null || fund.LatestNav <= 0)
            return $"基金 {fundCode} 不存在或净值为 0，请先通过 /api/funds/{fundCode} 抓取";

        var shares = currentMarketValue / fund.LatestNav;
        var totalCost = currentMarketValue - totalPnl;
        var costPerShare = shares != 0 ? totalCost / shares : 0m;

        var holding = new Holding
        {
            AccountId = accountId,
            FundCode = fundCode,
            FirstBuyDate = DateTime.Today,
            InitialSnapshotShares = shares,
            InitialSnapshotCostPerShare = costPerShare,
            InitialSnapshotDate = DateTime.Today,
            CumulativeDividend = 0m,
            CurrentMarketValue = currentMarketValue,
            TotalPnl = totalPnl,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Holdings.Add(holding);
        await _db.SaveChangesAsync(ct);
        return JsonSerializer.Serialize(new { id = holding.Id, message = "持仓已创建" });
    }

    private async Task<string> UpdateHoldingAsync(JsonElement? args, CancellationToken ct)
    {
        var a = args!.Value;
        var id = a.GetProperty("holdingId").GetInt64();
        var currentMarketValue = a.GetProperty("currentMarketValue").GetDecimal();
        var totalPnl = a.GetProperty("totalPnl").GetDecimal();

        var holding = await _db.Holdings.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (holding == null) return $"持仓 {id} 不存在";

        var fund = await _db.Funds.FirstOrDefaultAsync(f => f.Code == holding.FundCode, ct);
        if (fund == null || fund.LatestNav <= 0)
            return $"基金 {holding.FundCode} 净值缺失，无法反推";

        var shares = currentMarketValue / fund.LatestNav;
        var totalCost = currentMarketValue - totalPnl;
        var costPerShare = shares != 0 ? totalCost / shares : 0m;

        holding.InitialSnapshotShares = shares;
        holding.InitialSnapshotCostPerShare = costPerShare;
        holding.InitialSnapshotDate = DateTime.Today;
        holding.CurrentMarketValue = currentMarketValue;
        holding.TotalPnl = totalPnl;
        holding.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return $"持仓 {id} 已更新";
    }

    private async Task<string> AddTransactionAsync(JsonElement? args, CancellationToken ct)
    {
        var a = args!.Value;
        var holdingId = a.GetProperty("holdingId").GetInt64();
        if (!await _db.Holdings.AnyAsync(h => h.Id == holdingId, ct))
            return $"持仓 {holdingId} 不存在";

        var typeStr = a.GetProperty("type").GetString()!;
        if (!Enum.TryParse<TransactionType>(typeStr, true, out var type))
            return $"未知交易类型: {typeStr}";

        var shares = a.GetProperty("shares").GetDecimal();
        if (type == TransactionType.Purchase && shares <= 0)
            return "申购时 shares 必须为正数";
        if (type == TransactionType.Redemption && shares >= 0)
            return "赎回时 shares 必须为负数";

        var txn = new Transaction
        {
            HoldingId = holdingId,
            Date = a.GetProperty("date").GetDateTime(),
            Type = type,
            Shares = shares,
            PricePerShare = a.GetProperty("pricePerShare").GetDecimal(),
            Amount = a.TryGetProperty("amount", out var amtEl) ? amtEl.GetDecimal() : 0m,
            Fee = a.TryGetProperty("fee", out var feeEl) ? feeEl.GetDecimal() : 0m,
            Note = a.TryGetProperty("note", out var noteEl) ? noteEl.GetString() : null
        };
        _db.Transactions.Add(txn);
        await _db.SaveChangesAsync(ct);
        return JsonSerializer.Serialize(new { id = txn.Id, message = "交易已记录" });
    }
}
