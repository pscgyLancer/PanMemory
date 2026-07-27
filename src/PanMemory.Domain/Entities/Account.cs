using PanMemory.Domain.Enums;

namespace PanMemory.Domain.Entities;

public class Account
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public AccountType Type { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
