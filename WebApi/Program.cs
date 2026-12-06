using Application;
using Application.Interfaces;
using Application.Validators.Common;
using Infrastructure;
using Infrastructure.Data;
using Infrastructure.Data.Seed;
using Infrastructure.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Events;
using System.Text;
using WebAPI.Middleware;
using WebApi.Common.RateLimiting;
//using SQLitePCL;



//namespace WebApi;

//Batteries.Init(); // ДОБАВИТЬ!

var builder = WebApplication.CreateBuilder(args);

// Лимиты загрузки файлов должны совпадать с nginx client_max_body_size
// и проверками в контроллерах/валидаторах.
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = AllowedFileTypes.MaxRequestSizeBytes;
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = AllowedFileTypes.MaxRequestSizeBytes;
});

// JWT: ключ обязателен и задаётся через переменную окружения JWT__KEY
// (в Docker — через docker-compose). Fail-fast, чтобы приложение не стартовало
// с отсутствующим или слишком коротким ключом.
var jwtOptions = JwtOptions.Load(builder.Configuration);

// Добавляем аутентификацию с указанием схемы
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme) // "Bearer"
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtOptions.Key)
            ),
            ValidateIssuerSigningKey = true,
            //ClockSkew = TimeSpan.Zero // опционально
        };
    });

// Добавляем авторизацию
builder.Services.AddAuthorization();

// Rate limiting: политики для auth-эндпоинтов + мягкий глобальный лимит.
builder.Services.AddAppRateLimiting(builder.Configuration);


// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>   // https://localhost:7197/swagger/index.html
{
    // Настройка Swagger для JWT
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header. Пример: \"Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] {}
        }
    });
});
builder.Services.AddHttpContextAccessor(); // Как получить HttpContext в сервисе/команде?
builder.Services.Extension(builder.Configuration); // DbContext + Repositories
builder.Services.AddApplication();      // MediatR + FluentValidation

builder.Host.UseSerilog((context, config) =>
{
    // 1. Читаем конфигурацию из appsettings.json
    config.ReadFrom.Configuration(context.Configuration);

    // 3. Добавляем File с асинхронностью для ВСЕХ логов
    config.WriteTo.Async(a => a.File(
        path: "logs/all/log-.txt",
        rollingInterval: RollingInterval.Day,
        restrictedToMinimumLevel: LogEventLevel.Verbose,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}"
    ));

    // 4. Добавляем File с асинхронностью только для Error
    config.WriteTo.Async(a => a.File(
        path: "logs/errors/error-.txt",
        rollingInterval: RollingInterval.Day,
        restrictedToMinimumLevel: LogEventLevel.Error,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:w3}] {Message:lj}{NewLine}{Exception}"
    ));
});

// реализация In-Memory Cache
builder.Services.AddMemoryCache();


var app = builder.Build();

// ✅ Доверяем заголовкам обратного прокси (nginx/Caddy): корректная схема (https),
// хост и IP клиента. В Docker прокси — это отдельный контейнер с приватным IP,
// поэтому очищаем списки доверенных сетей и прокси.
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor
        | ForwardedHeaders.XForwardedProto
        | ForwardedHeaders.XForwardedHost
};
forwardedHeadersOptions.KnownNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();

app.UseForwardedHeaders(forwardedHeadersOptions);

app.UseStaticFiles();

// Serilog request logging должен оборачивать ExceptionHandlingMiddleware:
// иначе доменные ответы 400/403 логируются как 500.
app.UseSerilogRequestLogging();

app.UseMiddleware<ExceptionHandlingMiddleware>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Добавляем middleware
app.UseAuthentication(); // СНАЧАЛА аутентификация
app.UseAuthorization();  // ПОТОМ авторизация

app.UseRateLimiter();

app.MapControllers();

// Liveness/readiness для Docker healthcheck. Эндпоинт внутренний:
// healthcheck ходит напрямую в контейнер на :8080, наружу через nginx/Caddy
// он не публикуется (не попадает под проксируемые /api|/images|...).
app.MapGet("/health", () => Results.Ok(new { status = "ok", utc = DateTime.UtcNow }))
    .DisableRateLimiting();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<AppDbContext>();
    var passwordHasher = services.GetRequiredService<IPasswordHasher>();
    var logger = services.GetRequiredService<ILogger<Program>>();

    try
    {
        // ✅ 0. Миграции БД (по флагу Database:MigrateOnStartup)
        if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            logger.LogInformation("🛠 Applying database migrations...");
            await context.Database.MigrateAsync();
            logger.LogInformation("✅ Migrations applied");
        }

        // ✅ 1. Базовый seed (admin, роли, категории)
        await SeedData.InitializeAsync(context, passwordHasher,
            app.Configuration["ADMIN_PASSWORD"], app.Configuration.GetValue<bool>("Demo:Enabled"));
        logger.LogInformation("✅ Base data initialized");

        // ✅ 2. Товары — 1000 штук
        await ProductSeeder.SeedProductsAsync(
            context,
            logger,
            productCount: 1000);

        logger.LogInformation("✅ All seeding completed");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "❌ Seeding failed");
        throw;  // ← в dev лучше упасть, чем работать с неполной БД
    }
}

app.Run();

// Нужно для интеграционных тестов
public partial class Program { }
