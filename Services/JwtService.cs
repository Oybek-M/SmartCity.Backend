using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Services;

public class JwtService(IConfiguration config)
{
    private readonly string _secret   = config["Jwt:Secret"]   ?? throw new Exception("Jwt:Secret missing");
    private readonly string _issuer   = config["Jwt:Issuer"]   ?? "SmartCityApi";
    private readonly string _audience = config["Jwt:Audience"] ?? "SmartCityClient";
    private readonly int    _expires  = int.Parse(config["Jwt:ExpiresInMinutes"] ?? "1440");

    public string Generate(User user)
    {
        var key   = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email,          user.Email),
            new Claim(ClaimTypes.Name,           user.Name),
            new Claim(ClaimTypes.Role,           user.Role),
            new Claim("orgId",                   user.OrgId?.ToString() ?? ""),
        };

        var token = new JwtSecurityToken(
            issuer:             _issuer,
            audience:           _audience,
            claims:             claims,
            expires:            DateTime.UtcNow.AddMinutes(_expires),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public TokenValidationParameters GetValidationParams() => new()
    {
        ValidateIssuer           = true,
        ValidateAudience         = true,
        ValidateLifetime         = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer              = _issuer,
        ValidAudience            = _audience,
        IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret))
    };
}
