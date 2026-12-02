using Microsoft.EntityFrameworkCore;

namespace Quizly.Api.Data
{
    public class QuizlyDbContext(DbContextOptions<QuizlyDbContext> options) : DbContext(options)
    {
        // En la fase 2 añadiremos aquí Quizzes, Questions y Options
    }
}
