using System.ComponentModel.DataAnnotations;
using PanMemory.Domain.Enums;

namespace PanMemory.Api.Dtos;

public class AccountDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public AccountType Type { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateAccountDto
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    public AccountType Type { get; set; }
}

public class UpdateAccountDto
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    public AccountType Type { get; set; }
}
