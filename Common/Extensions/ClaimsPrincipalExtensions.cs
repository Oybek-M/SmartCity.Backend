using System.Security.Claims;

namespace SmartCity.Api.Common.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal user)
        => int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public static string GetRole(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.Role) ?? "";

    public static int? GetOrgId(this ClaimsPrincipal user)
    {
        var val = user.FindFirstValue("orgId");
        return val != null && int.TryParse(val, out var id) ? id : null;
    }

    public static bool IsGlobalAdmin(this ClaimsPrincipal user)
        => user.GetRole() is "developer" or "superadmin";

    public static bool IsAdminUp(this ClaimsPrincipal user)
        => user.GetRole() is "developer" or "superadmin" or "admin";

    /// <summary>
    /// ATTENX talaba PII (FIO/PINFL/telefon)ni to'liq ko'rish huquqi — developer'da doim bor,
    /// boshqalarga alohida (User.CanViewAttenxPii) berilishi mumkin.
    /// </summary>
    public static bool CanViewAttenxPii(this ClaimsPrincipal user)
        => user.GetRole() == "developer" || user.FindFirstValue("canViewAttenxPii") == "1";

    /// <summary>
    /// Global admin (developer/superadmin) — cheklovsiz.
    /// Boshqa rollar — faqat o'z OrgId'siga tegishli ma'lumotga ruxsat.
    /// </summary>
    public static bool CanAccessOrg(this ClaimsPrincipal user, int orgId)
        => user.IsGlobalAdmin() || user.GetOrgId() == orgId;
}
