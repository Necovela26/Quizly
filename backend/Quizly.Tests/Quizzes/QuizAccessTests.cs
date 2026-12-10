using Quizly.Api.Domain;
using Quizly.Api.Quizzes;

namespace Quizly.Tests.Quizzes;

public class QuizAccessTests
{
    private const string Ana = "ana-id";
    private const string Luis = "luis-id";

    private static Quiz MakeQuiz(string? ownerId, bool isPublic) =>
        new() { Title = "Quiz", OwnerId = ownerId, IsPublic = isPublic };

    [Fact]
    public void Owner_can_view_and_edit_a_private_quiz()
    {
        var quiz = MakeQuiz(ownerId: Ana, isPublic: false);

        Assert.True(QuizAccess.CanView(quiz, Ana));
        Assert.True(QuizAccess.CanEdit(quiz, Ana));
    }

    [Fact]
    public void Others_cannot_view_a_private_quiz()
    {
        var quiz = MakeQuiz(ownerId: Ana, isPublic: false);

        Assert.False(QuizAccess.CanView(quiz, Luis));
        Assert.False(QuizAccess.CanEdit(quiz, Luis));
    }

    [Fact]
    public void Others_can_view_but_not_edit_a_public_quiz()
    {
        var quiz = MakeQuiz(ownerId: Ana, isPublic: true);

        Assert.True(QuizAccess.CanView(quiz, Luis));
        Assert.False(QuizAccess.CanEdit(quiz, Luis));
    }

    [Fact]
    public void Official_quizzes_can_be_viewed_by_anyone_but_edited_by_nobody()
    {
        var quiz = MakeQuiz(ownerId: null, isPublic: true);

        Assert.True(QuizAccess.CanView(quiz, Ana));
        Assert.False(QuizAccess.CanEdit(quiz, Ana));
    }

    [Fact]
    public void VisibleTo_filter_matches_the_CanView_rule()
    {
        var quizzes = new List<Quiz>
        {
            MakeQuiz(ownerId: Ana, isPublic: false),   // de Ana, privado
            MakeQuiz(ownerId: Ana, isPublic: true),    // de Ana, público
            MakeQuiz(ownerId: Luis, isPublic: false),  // de Luis, privado
            MakeQuiz(ownerId: null, isPublic: true),   // oficial
        };

        var visibleToLuis = quizzes.AsQueryable().Where(QuizAccess.VisibleTo(Luis)).ToList();

        Assert.Equal(3, visibleToLuis.Count);
        Assert.All(visibleToLuis, quiz => Assert.True(QuizAccess.CanView(quiz, Luis)));
    }
}