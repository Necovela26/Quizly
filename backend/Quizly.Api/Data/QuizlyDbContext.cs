using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Quizly.Api.Domain;

namespace Quizly.Api.Data;

public class QuizlyDbContext(DbContextOptions<QuizlyDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<AnswerOption> AnswerOptions => Set<AnswerOption>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ¡Imprescindible! Configura las tablas de usuarios de Identity
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuizlyDbContext).Assembly);
    }
}