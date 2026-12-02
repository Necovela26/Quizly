using Microsoft.EntityFrameworkCore;
using Quizly.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddDbContext<QuizlyDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Quizly")));

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()); // SignalR lo necesitará más adelante
});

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

app.Run();