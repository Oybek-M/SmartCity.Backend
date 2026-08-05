using System.Security.Claims;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Services;

namespace SmartCity.Api.Features.MaktablarDavomat;

public record GradeCountDto(string GradeName, int Count);
public record StudentBreakdownDto(int TotalStudents, int DualEducationCount, List<GradeCountDto> ByGrade);
public record RegionWithCountDto(int Id, string Name, int SchoolCount);

public static class MaktablarDavomatEndpoints
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan DailyAttendanceCacheTtl = TimeSpan.FromMinutes(10);

    public static RouteGroupBuilder MapMaktablarDavomatEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/regions",                       GetRegions).RequireAuthorization("AllAuthenticated");
        group.MapGet("/regions/{regionId:int}/schools", GetSchoolsByRegion).RequireAuthorization("AllAuthenticated");
        group.MapGet("/schools/{schoolId:int}",         GetSchool).RequireAuthorization("AllAuthenticated");
        group.MapGet("/infrastructure-summary",         GetInfrastructureSummary).RequireAuthorization("AllAuthenticated");
        group.MapGet("/attendance/daily",               GetDailyAttendance).RequireAuthorization("AllAuthenticated");
        group.MapGet("/attendance/monthly",             GetMonthlyAttendance).RequireAuthorization("AllAuthenticated");
        group.MapGet("/schools/{schoolId:int}/student-breakdown", GetStudentBreakdown).RequireAuthorization("AllAuthenticated");
        group.MapGet("/schools/{schoolId:int}/students-full",     GetStudentsFull).RequireAuthorization("AllAuthenticated");
        return group;
    }

    // Hudud ro'yxati + har biridagi maktablar soni (2-darajali ko'rsatish uchun, hududlar tanlash sahifasida).
    // Maktab ro'yxatlari alohida keshlanadi (GetSchoolsByRegion bilan bir xil kalit) — keyinroq shu hududga
    // kirilganda ATTENX'ga qayta so'rov yubormaslik uchun.
    private static async Task<IResult> GetRegions(AttenxClient attenx, CacheService cache, CancellationToken ct)
    {
        const string key = "attenx:regions:with-school-count";
        var cached = await cache.GetAsync<List<RegionWithCountDto>>(key);
        if (cached is not null) return Results.Ok(cached);

        var regions = await attenx.GetRegionsAsync(ct);

        var withCounts = await Task.WhenAll(regions.Select(async r =>
        {
            var schoolsKey = $"attenx:regions:{r.Id}:schools";
            var schools = await cache.GetAsync<List<AttenxSchoolDto>>(schoolsKey);
            if (schools is null)
            {
                schools = await attenx.GetSchoolsByRegionAsync(r.Id, ct);
                await cache.SetAsync(schoolsKey, schools, CacheTtl);
            }
            return new RegionWithCountDto(r.Id, r.Name, schools.Count);
        }));

        var result = withCounts.ToList();
        await cache.SetAsync(key, result, CacheTtl);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetSchoolsByRegion(int regionId, AttenxClient attenx, CacheService cache, CancellationToken ct)
    {
        var key = $"attenx:regions:{regionId}:schools";
        var cached = await cache.GetAsync<List<AttenxSchoolDto>>(key);
        if (cached is not null) return Results.Ok(cached);

        var data = await attenx.GetSchoolsByRegionAsync(regionId, ct);
        await cache.SetAsync(key, data, CacheTtl);
        return Results.Ok(data);
    }

    private static async Task<IResult> GetSchool(int schoolId, AttenxClient attenx, CacheService cache, CancellationToken ct)
    {
        var key = $"attenx:schools:{schoolId}";
        var cached = await cache.GetAsync<AttenxSchoolDto>(key);
        if (cached is not null) return Results.Ok(cached);

        var data = await attenx.GetSchoolAsync(schoolId, ct);
        if (data is null) return Results.NotFound();

        await cache.SetAsync(key, data, CacheTtl);
        return Results.Ok(data);
    }

    private static async Task<IResult> GetInfrastructureSummary(int? regionId, AttenxClient attenx, CacheService cache, CancellationToken ct)
    {
        var key = $"attenx:infra-summary:{regionId?.ToString() ?? "global"}";
        var cached = await cache.GetAsync<AttenxInfrastructureSummaryDto>(key);
        if (cached is not null) return Results.Ok(cached);

        var data = await attenx.GetInfrastructureSummaryAsync(regionId, ct);
        if (data is null) return Results.NotFound();

        await cache.SetAsync(key, data, CacheTtl);
        return Results.Ok(data);
    }

    private static async Task<IResult> GetDailyAttendance(
        string date, int? regionId, int? schoolId, string? gradeName, AttenxClient attenx, CacheService cache, CancellationToken ct)
    {
        if (!DateOnly.TryParse(date, out var parsedDate))
            return Results.BadRequest(new { message = "date formati YYYY-MM-DD bo'lishi kerak" });

        var key = $"attenx:attendance:daily:{date}:{regionId}:{schoolId}:{gradeName}";
        var cached = await cache.GetAsync<AttenxAttendanceReportDto>(key);
        if (cached is not null) return Results.Ok(cached);

        var data = await attenx.GetDailyAttendanceAsync(parsedDate, regionId, schoolId, gradeName, ct);
        if (data is null) return Results.NotFound();

        await cache.SetAsync(key, data, DailyAttendanceCacheTtl);
        return Results.Ok(data);
    }

    private static async Task<IResult> GetMonthlyAttendance(
        int year, int month, int? regionId, int? schoolId, string? gradeName, AttenxClient attenx, CacheService cache, CancellationToken ct)
    {
        var key = $"attenx:attendance:monthly:{year}:{month}:{regionId}:{schoolId}:{gradeName}";
        var cached = await cache.GetAsync<AttenxAttendanceReportDto>(key);
        if (cached is not null) return Results.Ok(cached);

        var data = await attenx.GetMonthlyAttendanceAsync(year, month, regionId, schoolId, gradeName, ct);
        if (data is null) return Results.NotFound();

        await cache.SetAsync(key, data, CacheTtl);
        return Results.Ok(data);
    }

    // Faqat agregatsiya (sinf bo'yicha son) — PII yo'q, shuning uchun xavfsiz keshlanadi.
    private static async Task<IResult> GetStudentBreakdown(int schoolId, AttenxClient attenx, CacheService cache, CancellationToken ct)
    {
        var key = $"attenx:schools:{schoolId}:student-breakdown";
        var cached = await cache.GetAsync<StudentBreakdownDto>(key);
        if (cached is not null) return Results.Ok(cached);

        var res = await attenx.GetStudentsBySchoolAsync(schoolId, ct: ct);
        if (res is null) return Results.NotFound();

        var breakdown = new StudentBreakdownDto(
            TotalStudents: res.Data.Count,
            DualEducationCount: res.Data.Count(s => s.IsDualEducation),
            ByGrade: res.Data
                .GroupBy(s => s.GradeName ?? "Noma'lum")
                .Select(g => new GradeCountDto(g.Key, g.Count()))
                .OrderBy(g => g.GradeName)
                .ToList());

        await cache.SetAsync(key, breakdown, CacheTtl);
        return Results.Ok(breakdown);
    }

    // To'liq PII (FIO/PINFL/telefon/manzil) — faqat developer yoki User.CanViewAttenxPii=true.
    // ATAYLAB HECH QACHON keshlanmaydi/DB'ga yozilmaydi — har so'rovda ATTENX'dan jonli olinadi.
    private static async Task<IResult> GetStudentsFull(int schoolId, AttenxClient attenx, ClaimsPrincipal actor, CancellationToken ct)
    {
        if (!actor.CanViewAttenxPii()) return Results.Forbid();

        var res = await attenx.GetStudentsBySchoolAsync(schoolId, ct: ct);
        if (res is null) return Results.NotFound();

        return Results.Ok(res);
    }
}
