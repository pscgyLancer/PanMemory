using System.ComponentModel.DataAnnotations;

namespace PanMemory.Api.Dtos;

public class LoginDto
{
    [Required]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public class LoginResultDto
{
    public string Username { get; set; } = string.Empty;
}

public class UserDto
{
    public string Username { get; set; } = string.Empty;
}
