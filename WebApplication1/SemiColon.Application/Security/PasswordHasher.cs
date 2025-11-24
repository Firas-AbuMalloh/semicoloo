using System;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;

namespace SemiColon.Application.Security;

public static class PasswordHasher
{
    public static (byte[] PasswordHash, byte[] PasswordSalt) HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16); // 128-bit salt

        byte[] hash = KeyDerivation.Pbkdf2(
            password: password,
            salt: salt,
            prf: KeyDerivationPrf.HMACSHA256,
            iterationCount: 100000,
            numBytesRequested: 32 // 256-bit hash
        );

        return (hash, salt);
    }

    public static bool VerifyPassword(string password, byte[] storedHash, byte[] storedSalt)
    {
        byte[] newHash = KeyDerivation.Pbkdf2(
            password,
            storedSalt,
            KeyDerivationPrf.HMACSHA256,
            100000,
            32
        );

        // المقارنة الصحيحة
        return CryptographicOperations.FixedTimeEquals(newHash, storedHash);
    }
}
