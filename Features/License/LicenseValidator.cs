using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace SmartCity.Api.Features.License;

public class LicenseValidator
{
    private readonly JwtSecurityTokenHandler _handler = new() { MapInboundClaims = false };
    private readonly ECDsaSecurityKey? _publicKey;

    private const string ExpectedIss = "smartcity-license";
    private const string ExpectedSub = "smartcity";

    public LicenseValidator(string publicKeyPem)
    {
        if (string.IsNullOrWhiteSpace(publicKeyPem)) return;
        try
        {
            var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(publicKeyPem);
            _publicKey = new ECDsaSecurityKey(ecdsa);
        }
        catch
        {
            // Noto'g'ri PEM — log Program.cs da ko'rinadi
        }
    }

    public LicenseTokenResult? Validate(string token, int minSeq)
    {
        if (_publicKey is null) return null;
        try
        {
            _handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer           = true,
                ValidIssuer              = ExpectedIss,
                ValidateAudience         = false,
                ValidateLifetime         = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey         = _publicKey,
                ClockSkew                = TimeSpan.FromSeconds(30)
            }, out var securityToken);

            var jwt = (JwtSecurityToken)securityToken;
            if (jwt.Subject != ExpectedSub) return null;

            var seqClaim = jwt.Claims.FirstOrDefault(c => c.Type == "seq");
            if (seqClaim is null || !int.TryParse(seqClaim.Value, out var seq)) return null;
            if (seq < minSeq) return null; // replay himoyasi

            var status = jwt.Claims.FirstOrDefault(c => c.Type == "status")?.Value ?? "";
            var msg    = jwt.Claims.FirstOrDefault(c => c.Type == "msg")?.Value;

            return new LicenseTokenResult(seq, status, msg, jwt.ValidTo);
        }
        catch
        {
            return null;
        }
    }
}

public record LicenseTokenResult(int Seq, string Status, string? Message, DateTime Expires);
