using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Common.Models;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.Knowledge;

public static class KnowledgeEndpoints
{
    public static RouteGroupBuilder MapKnowledgeEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/",            GetAll).RequireAuthorization("AllAuthenticated");
        group.MapGet("/{id:int}",    GetById).RequireAuthorization("AllAuthenticated");
        group.MapPost("/",           Create).RequireAuthorization("AdminUp");
        group.MapPut("/{id:int}",    Update).RequireAuthorization("AdminUp");
        group.MapDelete("/{id:int}", Delete).RequireAuthorization("AdminUp");
        return group;
    }

    private static async Task<IResult> GetAll(
        AppDbContext db,
        string? search, string? category, string? resourceType,
        bool? activeOnly,
        int page = 1, int pageSize = 20)
    {
        var query = db.KnowledgeResources.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.ToLower();
            query = query.Where(x =>
                x.Title.ToLower().Contains(q) ||
                (x.Author != null && x.Author.ToLower().Contains(q)) ||
                (x.Tags != null && x.Tags.ToLower().Contains(q)));
        }
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(x => x.Category == category);
        if (!string.IsNullOrWhiteSpace(resourceType))
            query = query.Where(x => x.ResourceType == resourceType);
        if (activeOnly == true)
            query = query.Where(x => x.IsActive);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            items.Select(ToDto),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var item = await db.KnowledgeResources.FindAsync(id);
        return item is null ? Results.NotFound() : Results.Ok(ToDto(item));
    }

    private static async Task<IResult> Create(CreateKnowledgeRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        var item = new KnowledgeResource
        {
            Title        = req.Title,
            Description  = req.Description,
            Category     = req.Category,
            ResourceType = req.ResourceType,
            Author       = req.Author,
            PublishedYear = req.PublishedYear,
            Url          = req.Url,
            Tags         = req.Tags,
            CreatorId    = user.GetUserId() > 0 ? user.GetUserId() : null,
            CreatedDate  = DateTime.UtcNow
        };
        db.KnowledgeResources.Add(item);
        await db.SaveChangesAsync();
        return Results.Created($"/api/knowledge/{item.Id}", ToDto(item));
    }

    private static async Task<IResult> Update(int id, UpdateKnowledgeRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        var item = await db.KnowledgeResources.FindAsync(id);
        if (item is null) return Results.NotFound();

        if (req.Title        != null) item.Title        = req.Title;
        if (req.Description  != null) item.Description  = req.Description;
        if (req.Category     != null) item.Category     = req.Category;
        if (req.ResourceType != null) item.ResourceType = req.ResourceType;
        if (req.Author       != null) item.Author       = req.Author;
        if (req.PublishedYear.HasValue) item.PublishedYear = req.PublishedYear;
        if (req.Url          != null) item.Url          = req.Url;
        if (req.Tags         != null) item.Tags         = req.Tags;
        if (req.IsActive.HasValue)    item.IsActive     = req.IsActive.Value;

        item.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        item.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(item));
    }

    private static async Task<IResult> Delete(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var item = await db.KnowledgeResources.FindAsync(id);
        if (item is null) return Results.NotFound();

        item.IsDeleted   = true;
        item.DeletorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        item.DeletedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static object ToDto(KnowledgeResource x) => new
    {
        x.Id, x.Title, x.Description, x.Category, x.ResourceType,
        x.Author, x.PublishedYear, x.Url, x.Tags,
        x.IsActive, x.CreatedDate, x.EditedDate
    };
}

public record CreateKnowledgeRequest(
    string  Title,
    string? Description,
    string? Category,
    string? ResourceType,
    string? Author,
    int?    PublishedYear,
    string? Url,
    string? Tags);

public record UpdateKnowledgeRequest(
    string? Title,
    string? Description,
    string? Category,
    string? ResourceType,
    string? Author,
    int?    PublishedYear,
    string? Url,
    string? Tags,
    bool?   IsActive);
