using System.Linq.Expressions;
using Quizly.Api.Domain;

namespace Quizly.Api.Quizzes;

// Las reglas de quién puede ver y editar cada quiz, en un único sitio
public static class QuizAccess
{
    // Ver (jugar, previsualizar, copiar): si es público o es suyo
    public static bool CanView(Quiz quiz, string userId) =>
        quiz.IsPublic || quiz.OwnerId == userId;

    // Editar o borrar: solo su dueño (los oficiales no tienen dueño, así que nadie)
    public static bool CanEdit(Quiz quiz, string userId) =>
        quiz.OwnerId == userId;

    // La misma regla que CanView, pero para que EF Core la traduzca a SQL
    public static Expression<Func<Quiz, bool>> VisibleTo(string userId) =>
        quiz => quiz.IsPublic || quiz.OwnerId == userId;
}