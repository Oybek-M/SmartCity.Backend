using System.Security.Cryptography;

namespace SmartCity.Api.Services;

public static class TokenService
{
    /// <summary>
    /// Sensor uchun unikal token generatsiya qiladi: sk_<32 hex char>
    /// </summary>
    public static string GenerateSensorToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return "sk_" + Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
