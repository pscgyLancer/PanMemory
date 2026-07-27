using System.ComponentModel.DataAnnotations;

namespace PanMemory.Api.Dtos;

public class AccountDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class CreateAccountDto
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
}

public class UpdateAccountDto
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
}
