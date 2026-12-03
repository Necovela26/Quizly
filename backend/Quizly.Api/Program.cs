using Microsoft.EntityFrameworkCore;
using Quizly.Api.Data;
using Quizly.Api.Data.Seed;
using Quizly.Api.Games;

var builder = WebApplication.CreateBuilder(args);

// ===== 1. SERVICIOS (antes de Build) =====

builder.Services.AddOpenApi();

builder.Services.AddDbContext<QuizlyDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Quizly"))
           .UseAsyncSeeding(async (context, _, cancellationToken) =>
               await SampleQuizSeeder.SeedAsync(context, cancellationToken)));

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
            // En producción, solo la web oficial (lo ajustaremos al desplegar)
            policy.WithOrigins("http://localhost:4200");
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

var app = builder.Build();

// ===== 2. PROCESAMIENTO DE PETICIONES (después de Build) =====

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<QuizlyDbContext>();
    await db.Database.MigrateAsync();
}

app.UseCors("Frontend");

app.MapGet("/api/health", async (QuizlyDbContext db) =>
{
    var databaseOk = await db.Database.CanConnectAsync();

    return databaseOk
        ? Results.Ok(new { status = "ok", database = "connected" })
        : Results.Problem("No se puede conectar con la base de datos", statusCode: 503);
});

app.MapControllers();
app.MapHub<GameHub>("/hubs/game");

app.Run();