using System.Net.Http.Headers;
using System.Text.Json;

namespace SmartCity.Api.Features.MaktablarDavomat;

public record AttenxRegionDto(int Id, string Name);

public record AttenxSchoolDto(
    int Id, string Name, string? Address, string? Location,
    string? RegionName, string? Status,
    int StudentCount, int TeacherCount, int StaffCount, string? Inn);

public record AttenxInfrastructureDataDto(
    int TotalRegions, int TotalSchools, int TotalGrades,
    int TotalStudents, int TotalTeachers, int TotalStaff);

public record AttenxInfrastructureSummaryDto(
    DateTimeOffset Timestamp, AttenxScopeDto Scope, string TargetDate, AttenxInfrastructureDataDto Data);

public record AttenxScopeDto(string Level, int? Id, string? Name);

public record AttenxAttendanceGroupDto(int Total, int Present, int Absent, double Percentage);

public record AttenxAttendanceDataDto(
    AttenxAttendanceGroupDto Students, AttenxAttendanceGroupDto Teachers, AttenxAttendanceGroupDto Staff);

public record AttenxAttendanceReportDto(
    DateTimeOffset Timestamp, AttenxScopeDto Scope, string TargetDate, AttenxAttendanceDataDto Data);

// DIQQAT — PII: ATTENX'ning "PII yo'q" deklaratsiyasiga zid ravishda bu endpoint
// haqiqiy FIO/PINFL/telefon/manzil qaytaradi. Shu sabab bu DTO/metod FAQAT
// MaktablarDavomatEndpoints'dagi ikkita alohida yo'l orqali ishlatiladi:
// 1) /student-breakdown — bu DTO'dan faqat agregatsiya (sinf bo'yicha son) hisoblanadi, PII HECH QACHON keshlanmaydi/qaytarilmaydi.
// 2) /students-full — CanViewAttenxPii() huquqiga ega userlarga to'liq qaytariladi, LEKIN hech qachon keshlanmaydi/DB'ga yozilmaydi (har safar ATTENX'dan jonli olinadi).
public record AttenxStudentDto(
    int StudentId, string FullName, string? Pinfl, string? GradeName,
    string? PhoneNumber, string? Address, bool IsDualEducation, string? WorkplaceName);

public record AttenxStudentsResponseDto(
    DateTimeOffset Timestamp, AttenxScopeDto Scope, string TargetDate, List<AttenxStudentDto> Data);

// ATTENX YDM platformasi — maktablar davomat statistikasi (faqat o'qish).
// To'liq spec: DOCs/SPEC_2026-08-03_ATTENX_Maktablar_Integratsiya.md
public class AttenxClient(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<List<AttenxRegionDto>> GetRegionsAsync(CancellationToken ct = default)
    {
        var res = await http.GetFromJsonAsync<List<AttenxRegionDto>>("gov/regions", JsonOpts, ct);
        return res ?? [];
    }

    public async Task<List<AttenxSchoolDto>> GetSchoolsByRegionAsync(int regionId, CancellationToken ct = default)
    {
        var res = await http.GetFromJsonAsync<List<AttenxSchoolDto>>($"gov/regions/{regionId}/schools", JsonOpts, ct);
        return res ?? [];
    }

    public async Task<AttenxSchoolDto?> GetSchoolAsync(int schoolId, CancellationToken ct = default)
    {
        return await http.GetFromJsonAsync<AttenxSchoolDto>($"gov/schools/{schoolId}", JsonOpts, ct);
    }

    public async Task<AttenxInfrastructureSummaryDto?> GetInfrastructureSummaryAsync(int? regionId, CancellationToken ct = default)
    {
        var url = "gov/infrastructure/summary" + (regionId is not null ? $"?regionId={regionId}" : "");
        return await http.GetFromJsonAsync<AttenxInfrastructureSummaryDto>(url, JsonOpts, ct);
    }

    public async Task<AttenxAttendanceReportDto?> GetDailyAttendanceAsync(
        DateOnly date, int? regionId, int? schoolId, string? gradeName, CancellationToken ct = default)
    {
        var qs = BuildQuery(("date", date.ToString("yyyy-MM-dd")), ("regionId", regionId?.ToString()),
            ("schoolId", schoolId?.ToString()), ("gradeName", gradeName));
        return await http.GetFromJsonAsync<AttenxAttendanceReportDto>($"gov/attendance/daily{qs}", JsonOpts, ct);
    }

    public async Task<AttenxAttendanceReportDto?> GetMonthlyAttendanceAsync(
        int year, int month, int? regionId, int? schoolId, string? gradeName, CancellationToken ct = default)
    {
        var qs = BuildQuery(("year", year.ToString()), ("month", month.ToString()), ("regionId", regionId?.ToString()),
            ("schoolId", schoolId?.ToString()), ("gradeName", gradeName));
        return await http.GetFromJsonAsync<AttenxAttendanceReportDto>($"gov/attendance/monthly{qs}", JsonOpts, ct);
    }

    public async Task<AttenxStudentsResponseDto?> GetStudentsBySchoolAsync(
        int schoolId, int page = 0, int size = 3000, CancellationToken ct = default)
    {
        return await http.GetFromJsonAsync<AttenxStudentsResponseDto>(
            $"gov/schools/{schoolId}/students?page={page}&size={size}", JsonOpts, ct);
    }

    private static string BuildQuery(params (string Key, string? Value)[] parts)
    {
        var present = parts.Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}");
        var joined = string.Join("&", present);
        return joined.Length > 0 ? $"?{joined}" : "";
    }
}

// HttpClient DI ro'yxatdan o'tkazish uchun (Program.cs'da chaqiriladi)
public static class AttenxClientExtensions
{
    public static IServiceCollection AddAttenxClient(this IServiceCollection services, IConfiguration cfg)
    {
        var baseUrl = cfg["Attenx:BaseUrl"] ?? "https://attenx.uz/api/integration/v1";
        var apiKey  = cfg["Attenx:ApiKey"];

        services.AddHttpClient<AttenxClient>(client =>
        {
            client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(15);
            if (!string.IsNullOrWhiteSpace(apiKey))
                client.DefaultRequestHeaders.Add("X-API-Key-Integration", apiKey);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        });

        return services;
    }
}
