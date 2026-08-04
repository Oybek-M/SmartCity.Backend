using System.Net.Http.Headers;
using System.Text.Json;

namespace SmartCity.Api.Features.MaktablarDavomat;

public record AttenxRegionDto(int Id, string Name);

public record AttenxSchoolDto(
    int Id, string Name, string? Address, string? Location,
    string? RegionName, string? Status,
    int StudentCount, int TeacherCount, int StaffCount, string? Inn);

// ATTENX YDM platformasi — maktablar davomat statistikasi (faqat o'qish, PII yo'q).
// To'liq spec: DOCs/SPEC_2026-08-03_ATTENX_Maktablar_Integratsiya.md
public class AttenxClient(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<List<AttenxRegionDto>> GetRegionsAsync(CancellationToken ct = default)
    {
        var res = await http.GetFromJsonAsync<List<AttenxRegionDto>>("regions", JsonOpts, ct);
        return res ?? [];
    }

    public async Task<List<AttenxSchoolDto>> GetSchoolsByRegionAsync(int regionId, CancellationToken ct = default)
    {
        var res = await http.GetFromJsonAsync<List<AttenxSchoolDto>>($"regions/{regionId}/schools", JsonOpts, ct);
        return res ?? [];
    }

    public async Task<AttenxSchoolDto?> GetSchoolAsync(int schoolId, CancellationToken ct = default)
    {
        return await http.GetFromJsonAsync<AttenxSchoolDto>($"schools/{schoolId}", JsonOpts, ct);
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
