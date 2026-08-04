using SmartCity.Api.Services;

namespace SmartCity.Api.Features.MaktablarDavomat;

public static class MaktablarDavomatEndpoints
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);

    public static RouteGroupBuilder MapMaktablarDavomatEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/regions",                       GetRegions).RequireAuthorization("AllAuthenticated");
        group.MapGet("/regions/{regionId:int}/schools", GetSchoolsByRegion).RequireAuthorization("AllAuthenticated");
        group.MapGet("/schools/{schoolId:int}",         GetSchool).RequireAuthorization("AllAuthenticated");
        return group;
    }

    private static async Task<IResult> GetRegions(AttenxClient attenx, CacheService cache, CancellationToken ct)
    {
        const string key = "attenx:regions";
        var cached = await cache.GetAsync<List<AttenxRegionDto>>(key);
        if (cached is not null) return Results.Ok(cached);

        var data = await attenx.GetRegionsAsync(ct);
        await cache.SetAsync(key, data, CacheTtl);
        return Results.Ok(data);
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
}
