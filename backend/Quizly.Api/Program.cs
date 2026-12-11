using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Quizly.Api.Ai;
using Quizly.Api.Data;
using Quizly.Api.Data.Seed;
using Quizly.Api.Games;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// ===== 1. SERVICIOS (antes de Build) =====

builder.Services.AddOpenApi();

builder.Services.AddDbContext<QuizlyDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Quizly"))
           .UseAsyncSeeding(async (context, _, cancellationToken) =>
               await SampleQuizSeeder.SeedAsync(context, cancellationToken)));

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            // En desarrollo aceptamos cualquier origen para poder probar desde el móvil
            policy.SetIsOriginAllowed(_ => true);
        }
        else
        {
            policy.WithOrigins(allowedOrigins);
        }

        policy.AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials(); // necesario para SignalR
    });
});

builder.Services.AddControllers(options =>
{
    // La validación la hace QuizRequestValidator, con nuestros mensajes en español
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services.AddSignalR();
builder.Services.AddSingleton<GameManager>();
builder.Services.AddHostedService<AbandonedGamesCleaner>();
builder.Services.AddSingleton<GameNotifier>();
builder.Services.AddHostedService<QuestionTimer>();


// IA: configuración y cliente HTTP para Gemini
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection(GeminiOptions.SectionName));
builder.Services.AddHttpClient<IQuestionGenerator, GeminiQuestionGenerator>((services, client) =>
{
    var gemini = services.GetRequiredService<IOptions<GeminiOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(gemini.TimeoutSeconds);
});

// Límite de peticiones: como mucho 5 generaciones por minuto y por IP
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("ai", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
        }));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Cuentas de ASP.NET Identity
builder.Services.AddAuthorization();
builder.Services
    .AddIdentityApiEndpoints<IdentityUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
    })
    .AddEntityFrameworkStores<QuizlyDbContext>();

// Guarda en la base de datos las claves que cifran los tokens
builder.Services.AddDataProtection().PersistKeysToDbContext<QuizlyDbContext>().SetApplicationName("Quizly");

// SignalR: en los WebSockets el navegador no puede enviar la cabecera Authorization,
// así que el token llega en la URL (?access_token=...) y lo leemos de ahí
builder.Services.Configure<BearerTokenOptions>(IdentityConstants.BearerScheme, options =>
{
    options.Events = new BearerTokenEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];

            if (!string.IsNullOrEmpty(accessToken) &&
                context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        },
    };
});



var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QuizlyDbContext>();
    await db.Database.MigrateAsync();
}

app.UseForwardedHeaders();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/api/health", async (QuizlyDbContext db) =>
{
    var databaseOk = await db.Database.CanConnectAsync();

    return databaseOk
        ? Results.Ok(new { status = "ok", database = "connected" })
        : Results.Problem("No se puede conectar con la base de datos", statusCode: 503);
});

app.MapControllers();
app.MapGroup("/api/auth").MapIdentityApi<IdentityUser>().WithTags("Auth");
app.MapHub<GameHub>("/hubs/game");

app.Run();