using Microsoft.EntityFrameworkCore;
using SemiColon.Application.Auth.Dtos;
using SemiColon.Models;
using SemiColon.Application.Security;

namespace SemiColon.Application.Auth;

public class AuthService : IAuthService
{
    private readonly MyDbContext _db;

    public AuthService(MyDbContext db)
    {
        _db = db;
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var result = new LoginResult();

        // نفس منطق "Please fill in all required fields correctly."
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            result.Success = false;
            result.Message = "Please fill in all required fields correctly.";
            return result;
        }

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken);

        if (user == null)
        {
            result.Success = false;
            result.Message = "Invalid email or password.";
            return result;
        }

        bool isValid = PasswordHasher.VerifyPassword(request.Password, user.PasswordHash, user.PasswordSalt);
        if (!isValid)
        {
            result.Success = false;
            result.Message = "Invalid email or password.";
            return result;
        }

        if (!user.IsVerified.GetValueOrDefault())
        {
            result.Success = false;
            result.Message = "Your account is blocked. Please contact support.";
            return result;
        }

        user.LastLogin = DateTime.Now;
        await _db.SaveChangesAsync(cancellationToken);

        result.Success = true;
        result.Message = "Login successful.";
        result.UserId = user.Id;
        result.Username = user.Username;
        result.Email = user.Email;
        result.Role = user.Role;

        return result;
    }

    public async Task<RegisterResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var result = new RegisterResult();

        // Validation بسيطة - التفصيلي بالـ DataAnnotations في RegisterViewModel
        if (string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            result.Success = false;
            result.ErrorMessage = "Please fill in all required fields correctly.";
            return result;
        }

        if (await _db.Users.AnyAsync(u => u.Username == request.Username, cancellationToken))
        {
            result.Success = false;
            result.UsernameExists = true;
            result.ErrorMessage = "This username is already taken";
            return result;
        }

        if (await _db.Users.AnyAsync(u => u.Email == request.Email, cancellationToken))
        {
            result.Success = false;
            result.EmailExists = true;
            result.ErrorMessage = "This email is already registered";
            return result;
        }

        var (passwordHash, passwordSalt) = PasswordHasher.HashPassword(request.Password);

        var user = new User
        {
            Username = request.Username,
            Email = request.Email,
            PasswordHash = passwordHash,
            PasswordSalt = passwordSalt,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Country = request.Country,
            PhoneNumber = request.PhoneNumber,
            CreatedAt = DateTime.Now,
            IsVerified = true,
            Role = "User",
            ProfileImageUrl = "profileImg.png"
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        result.Success = true;
        result.UserId = user.Id;

        return result;
    }
}
