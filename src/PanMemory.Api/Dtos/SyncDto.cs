namespace PanMemory.Api.Dtos;

/// <summary>截图解析返回的单条记录（含匹配状态）</summary>
public class SyncParseItemDto
{
    public string FundCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public decimal MarketValue { get; set; }
    public decimal Pnl { get; set; }
    /// <summary>已存在的持仓 ID；null 表示需新建</summary>
    public long? HoldingId { get; set; }
    public bool Exists { get; set; }
}

public class SyncParseResultDto
{
    public List<SyncParseItemDto> Items { get; set; } = new();
}

/// <summary>批量应用请求</summary>
public class SyncApplyDto
{
    public long AccountId { get; set; }
    public List<SyncApplyItemDto> Items { get; set; } = new();
}

public class SyncApplyItemDto
{
    public string FundCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public decimal MarketValue { get; set; }
    public decimal Pnl { get; set; }
    /// <summary>update / create / skip</summary>
    public string Action { get; set; } = "skip";
    public long? HoldingId { get; set; }
}

public class SyncApplyResultDto
{
    public int Updated { get; set; }
    public int Created { get; set; }
    public int Skipped { get; set; }
    public List<string> Errors { get; set; } = new();
}
