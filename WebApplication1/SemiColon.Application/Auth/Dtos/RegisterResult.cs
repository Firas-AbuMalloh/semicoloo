namespace SemiColon.Application.Auth.Dtos;

public class RegisterResult
{
    public bool Success { get; set; }

    public bool UsernameExists { get; set; }
    public bool EmailExists { get; set; }

    public string? ErrorMessage { get; set; }

    public int? UserId { get; set; }
}
