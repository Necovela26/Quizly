using Microsoft.EntityFrameworkCore;
using Quizly.Api.Data;
using Quizly.Api.Data.Seed;
using Quizly.Api.Games;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddDbContext<QuizlyDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Quizly"))
           .UseAsyncSeeding(async (context, _, cancellationToken) =>
               await SampleQuizSeeder.SeedAsync(context, cancellationToken)));

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()); // SignalR lo necesitará más adelante
});

builder.Services.AddControllers(options =>
{
    // La validación la hace QuizRequestValidator, con nuestros mensajes en español
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services.AddSignalR();
builder.Services.AddSingleton<GameManager>();

var app = builder.Build();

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