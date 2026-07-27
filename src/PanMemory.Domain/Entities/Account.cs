namespace PanMemory.Domain.Entities;

public class Account
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;  // 账户名称：支付宝、天天基金等
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Holding> Holdings { get; set; } = new();
}
