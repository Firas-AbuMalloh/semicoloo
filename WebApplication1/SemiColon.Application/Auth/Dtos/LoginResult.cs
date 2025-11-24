namespace SemiColon.Application.Auth.Dtos;

public class LoginResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;

    public int? UserId { get; set; }
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string? Role { get; set; }
}
