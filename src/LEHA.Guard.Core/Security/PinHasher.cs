using System.Security.Cryptography;
using System.Text;

namespace LEHA.Guard.Core.Security;

public static class PinHasher
{
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const int Iterations = 120_000;

    public static (string HashBase64, string SaltBase64) HashPin(string pin)
    {
        if (string.IsNullOrWhiteSpace(pin) || pin.Length < 4 || pin.Length > 12)
        {
            throw new ArgumentException("PIN must be between 4 and 12 characters.", nameof(pin));
        }

        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(pin),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashBytes);

        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }

    public static bool VerifyPin(string pin, string storedHashBase64, string storedSaltBase64)
    {
        if (string.IsNullOrWhiteSpace(pin) ||
            string.IsNullOrWhiteSpace(storedHashBase64) ||
            string.IsNullOrWhiteSpace(storedSaltBase64))
        {
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(storedSaltBase64);
            byte[] expectedHash = Convert.FromBase64String(storedHashBase64);
            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(pin),
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
