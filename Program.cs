using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using SmartCity.Api.Common.Middleware;
using SmartCity.Api.Data;
using SmartCity.Api.Features.Alerts;
using SmartCity.Api.Features.Auth;
using SmartCity.Api.Features.Buildings;
using SmartCity.Api.Features.Dashboard;
using SmartCity.Api.Features.Organizations;
using SmartCity.Api.Features.Rooms;
using SmartCity.Api.Features.Sensors;
using SmartCity.Api.Features.Assistant;
using SmartCity.Api.Features.Knowledge;
using SmartCity.Api.Features.Murojaatlar;
using SmartCity.Api.Features.Users;
using SmartCity.Api.Features.Import;
using SmartCity.Api.Features.Import.Modules;
using SmartCity.Api.Features.Obodonlashtirish;
using SmartCity.Api.Features.AuditLog;
using SmartCity.Api.Features.Backup;
using SmartCity.Api.Features.License;
using SmartCity.Api.Features.Employees;
using SmartCity.Api.Features.FarovonHayot;
using SmartCity.Api.Features.Wialon;
using SmartCity.Api.Features.TozaHudud;
using SmartCity.Api.Features.NoroziKayfiyat;
using SmartCity.Api.Features.MaktablarDavomat;
using SmartCity.Api.Services;
using StackExchange.Redis;
using System.Text;

// ── Serilog ───────────────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/smartcity-.log", rollingInterval: RollingInterval.Day)
    .Enrich.FromLogContext()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

// ── Configuration ──────────────────────────────────────────────────
var cfg = builder.Configuration;
var connStr   = cfg.GetConnectionString("Postgres")!;
var redisConn = cfg.GetConnectionString("Redis")!;
var jwtSecret = cfg["Jwt:Secret"]!;
var jwtIssuer  = cfg["Jwt:Issuer"]!;
var jwtAudience = cfg["Jwt:Audience"]!;
var corsOrigins = cfg.GetSection("Cors:Origins").Get<string[]>() ?? [];

// ── PostgreSQL + EF Core ───────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(connStr)
       .UseSnakeCaseNamingConvention());

// ── Redis (optional — graceful if Docker not running) ─────────────
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var opts = ConfigurationOptions.Parse(redisConn);
    opts.AbortOnConnectFail = false;
    return ConnectionMultiplexer.Connect(opts);
});
builder.Services.AddSingleton<CacheService>();
builder.Services.AddAttenxClient(cfg);

// ── Application Services ───────────────────────────────────────────
builder.Services.AddSingleton<JwtService>();
builder.Services.AddHostedService<AlertCheckService>();

// ── Security: Rate Limiter + Audit ────────────────────────────────
builder.Services.AddSingleton<LoginRateLimiter>();
builder.Services.AddScoped<AuditService>();

// ── DB Backup ─────────────────────────────────────────────────────
builder.Services.AddSingleton<DbBackupService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DbBackupService>());

// ── Excel Import ───────────────────────────────────────────────────
builder.Services.AddSingleton<ImportModuleRegistry>(sp =>
{
    var registry = new ImportModuleRegistry();
    registry.Register(new QabristonImportModule(sp.GetRequiredService<IServiceScopeFactory>()));
    registry.Register(new ObodonProjectImportModule(sp.GetRequiredService<IServiceScopeFactory>()));
    registry.Register(new ProtectedTreeImportModule(sp.GetRequiredService<IServiceScopeFactory>()));
    registry.Register(new VehicleImportModule(sp.GetRequiredService<IServiceScopeFactory>()));
    registry.Register(new EmployeeImportModule(sp.GetRequiredService<IServiceScopeFactory>()));
    return registry;
});
builder.Services.AddScoped<ImportService>();

// ── License (Remote Kill Switch) ──────────────────────────────────
builder.Services.Configure<LicenseConfig>(cfg.GetSection("License"));
builder.Services.AddSingleton<LicenseState>();
builder.Services.AddSingleton<LicenseTerminationService>();
builder.Services.AddSingleton<LicenseBackgroundService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<LicenseBackgroundService>());

// ── Telegram Bot (24/7 Murojaat) ──────────────────────────────────
builder.Services.Configure<TelegramConfig>(cfg.GetSection("Telegram"));
var telegramToken = cfg["Telegram:BotToken"] ?? "";
if (!string.IsNullOrWhiteSpace(telegramToken))
{
    builder.Services.AddSingleton<TelegramBotService>();
    builder.Services.AddSingleton<ITelegramSender>(sp =>
        sp.GetRequiredService<TelegramBotService>());
    builder.Services.AddHostedService(sp =>
        sp.GetRequiredService<TelegramBotService>());
}
else
{
    builder.Services.AddSingleton<ITelegramSender, NoOpTelegramSender>();
}

// ── Wialon GPS ────────────────────────────────────────────────────
builder.Services.Configure<WialonConfig>(cfg.GetSection("Wialon"));
builder.Services.AddSingleton<WialonBrowserLoginService>(); // Playwright headless EID automation
builder.Services.AddSingleton<WialonService>();
builder.Services.AddHostedService<WialonBackgroundService>();
builder.Services.AddSignalR();

// ── JWT Authentication ─────────────────────────────────────────────
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = jwtIssuer,
            ValidAudience            = jwtAudience,
            IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

// ── Authorization Policies ────────────────────────────────────────
builder.Services.AddAuthorization(opt =>
{
    opt.AddPolicy("DeveloperOnly",    p => p.RequireRole("developer"));
    opt.AddPolicy("SuperAdminUp",     p => p.RequireRole("developer", "superadmin"));
    opt.AddPolicy("AdminUp",          p => p.RequireRole("developer", "superadmin", "admin"));
    opt.AddPolicy("OperatorUp",       p => p.RequireRole("developer", "superadmin", "admin", "operator"));
    // Tashkilot mas'uli — faqat o'z OrgId'si doirasida to'liq CRUD (org-scoping endpoint ichida tekshiriladi)
    opt.AddPolicy("OrgManage",        p => p.RequireRole("developer", "superadmin", "admin", "orgresponsible"));
    opt.AddPolicy("AllAuthenticated", p => p.RequireAuthenticatedUser());
});

// ── CORS ──────────────────────────────────────────────────────────
builder.Services.AddCors(opt => opt.AddDefaultPolicy(policy =>
    policy.WithOrigins(corsOrigins)
          .AllowAnyHeader()
          .AllowAnyMethod()
          .AllowCredentials()));

// ── Swagger ───────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title   = "SmartCity IoT API",
        Version = "v1",
        Description = "Andijon viloyati smart monitoring tizimi"
    });

    // JWT support in Swagger UI
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name         = "Authorization",
        Type         = SecuritySchemeType.ApiKey,
        Scheme       = "Bearer",
        BearerFormat = "JWT",
        In           = ParameterLocation.Header,
        Description  = "Bearer {token}"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                    { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            []
        }
    });
});

// ── Javob siqish — MFY GeoJSON 30MB, siqilgach ~5MB (nginx gzip qilmaydi) ──
builder.Services.AddResponseCompression(opt =>
{
    opt.EnableForHttps = true;
    opt.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
        new[] { "application/geo+json", "application/javascript", "text/javascript" });
});

// ─────────────────────────────────────────────────────────────────
var app = builder.Build();
// ─────────────────────────────────────────────────────────────────

// ── Auto-migrate on startup ───────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        db.Database.Migrate();
        Log.Information("Database migration muvaffaqiyatli");
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "Database migration xatosi — Docker ishga tushirilmagan bo'lishi mumkin. API ishga tushishda davom etadi.");
    }
}

// ── Middleware pipeline ───────────────────────────────────────────
app.UseMiddleware<ExceptionMiddleware>();

app.UseResponseCompression();
app.UseDefaultFiles();

// .geojson kengaytmasi standart MIME jadvalida yo'q — usiz statik fayl
// middleware'i uni umuman bermaydi (404). MFY poligon fayli shu orqali beriladi.
var contentTypeProvider = new FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".geojson"] = "application/geo+json";
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypeProvider,
    // GeoJSON fayllar (masalan 30MB'lik MFY poligon fayli) Cache-Control'siz
    // brauzer tomonidan HAR SAFAR sahifa ochilganda qayta yuklab olinardi —
    // shu "Mening hududim" sahifasidagi freeze/sekinlashishning asosiy sababi
    // edi. Geometriya kamdan-kam o'zgaradi, shuning uchun 7 kunlik keshlash
    // xavfsiz — fayl o'zgarganda deploy paytida fayl nomi/ozgarishi bilan
    // brauzer cache avtomatik eskiradi (ETag orqali ham tekshiriladi).
    OnPrepareResponse = ctx =>
    {
        if (ctx.File.Name.EndsWith(".geojson", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "public,max-age=604800";
        }
    },
});

// ── Norozi kayfiyat rasmlari (/app/uploads → /uploads) ────────────
var uploadsRoot = Path.Combine(AppContext.BaseDirectory, "uploads");
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsRoot),
    RequestPath  = "/uploads"
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "SmartCity IoT API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseSerilogRequestLogging(opt =>
{
    opt.MessageTemplate = "HTTP {RequestMethod} {RequestPath} → {StatusCode} ({Elapsed:0.0}ms)";
});

app.UseCors();
// Autentifikatsiyadan OLDIN — aks holda tokensiz so'rovlar 503 (Kill Switch) o'rniga
// oddiy 401 bilan to'xtab, "Terminated" javobi hech qachon ko'rinmay qolar edi.
app.UseMiddleware<LicenseGuardMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

// ── API Routes ────────────────────────────────────────────────────
var api = app.MapGroup("/api");

api.MapGroup("/auth")
   .MapAuthEndpoints();

api.MapGroup("/organizations")
   .MapOrganizationEndpoints();

api.MapGroup("/buildings")
   .MapBuildingEndpoints();

api.MapGroup("/rooms")
   .MapRoomEndpoints();

api.MapGroup("/sensors")
   .MapSensorEndpoints();

api.MapGroup("/alerts")
   .MapAlertEndpoints();

api.MapGroup("/dashboard")
   .MapDashboardEndpoints();

api.MapGroup("/users")
   .MapUserEndpoints();

api.MapGroup("/knowledge")
   .MapKnowledgeEndpoints();

api.MapGroup("/murojaatlar")
   .MapMurojaatEndpoints();

// Telegram bot holati (frontend uchun) — token sozlanganligi EMAS, real polling holati
api.MapGet("/telegram/status", (ITelegramSender telegram) =>
    Results.Ok(new
    {
        isActive = telegram.IsConfigured && telegram.IsHealthy,
        lastErrorAt = telegram.LastErrorAt
    }));

api.MapGroup("/assistant")
   .MapAssistantEndpoints();

api.MapImportEndpoints();

api.MapGroup("/obodonlashtirish")
   .MapObodonlashtirishEndpoints();

api.MapGroup("/employees")
   .MapEmployeeEndpoints();

api.MapGroup("/med-checkups")
   .MapMedCheckupEndpoints();

api.MapGroup("/vehicle-assignments")
   .MapVehicleAssignmentEndpoints();

api.MapGroup("/norozi-kayfiyat")
   .MapNoroziKayfiyatEndpoints();

api.MapGroup("/admin/audit-logs")
   .MapAuditEndpoints();

api.MapGroup("/maktablar-davomat")
   .MapMaktablarDavomatEndpoints();

// ── SignalR Hubs ──────────────────────────────────────────────────
app.MapHub<WialonHub>("/hubs/wialon");

// ── Wialon REST fallback (debug uchun) ───────────────────────────
api.MapGet("/wialon/vehicles", async (WialonService svc, CancellationToken ct) =>
{
    var vehicles = await svc.GetVehiclesAsync(ct);
    return Results.Ok(vehicles);
}).RequireAuthorization("AllAuthenticated");

// ── Wialon Admin endpoints ────────────────────────────────────────
api.MapGet("/admin/wialon/status", (WialonService svc) =>
    Results.Ok(svc.GetStatus())
).RequireAuthorization("AdminUp");

api.MapPut("/admin/wialon/eid", async (WialonService svc, EidUpdateRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Eid))
        return Results.BadRequest(new { message = "EID bo'sh bo'lishi mumkin emas" });
    await svc.SetEidAsync(req.Eid);
    return Results.Ok(new { message = "EID muvaffaqiyatli yangilandi", status = svc.GetStatus() });
}).RequireAuthorization("AdminUp");

// ── Health check ──────────────────────────────────────────────────
app.MapGet("/health", () => Results.Ok(new
{
    status    = "healthy",
    version   = "1.0.0",
    timestamp = DateTime.UtcNow
}));

// ── SPA fallback — React Router uchun ────────────────────────────
app.MapFallbackToFile("index.html");

Log.Information("SmartCity API ishga tushdi");
app.Run();
