using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Quizly.Api.Ai;
using Quizly.Api.Data;
using Quizly.Api.Domain;

namespace Quizly.Api.Quizzes;

[ApiController]
[Authorize]                       // todo el controller exige haber iniciado sesión
[Route("api/quizzes")]
public class QuizzesController(QuizlyDbContext db) : ControllerBase
{
    // El id del usuario que hace la petición (sale del token)
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // GET api/quizzes/mine
    [HttpGet("mine")]
    public async Task<ActionResult<List<QuizSummaryResponse>>> GetMine(CancellationToken ct)
    {
        var userId = UserId;
        return Ok(await GetSummaries(db.Quizzes.Where(q => q.OwnerId == userId), ct));
    }

    // GET api/quizzes/public
    [HttpGet("public")]
    public async Task<ActionResult<List<QuizSummaryResponse>>> GetPublic(CancellationToken ct)
    {
        return Ok(await GetSummaries(db.Quizzes.Where(q => q.IsPublic), ct));
    }

    // GET api/quizzes/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<QuizResponse>> GetById(Guid id, CancellationToken ct)
    {
        var userId = UserId;
        var quiz = await db.Quizzes
            .AsNoTracking()
            .Include(q => q.Questions).ThenInclude(q => q.Options)
            .Where(QuizAccess.VisibleTo(userId))
            .FirstOrDefaultAsync(q => q.Id == id, ct);

        return quiz is null ? NotFound() : Ok(quiz.ToResponse(userId));
    }

    // POST api/quizzes
    [HttpPost]
    public async Task<ActionResult<QuizResponse>> Create(QuizRequest request, CancellationToken ct)
    {
        var errors = QuizRequestValidator.Validate(request);
        if (errors.Count > 0)
            return ValidationProblem(new ValidationProblemDetails(errors));

        var quiz = request.ToEntity();
        quiz.OwnerId = UserId;

        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = quiz.Id }, quiz.ToResponse(UserId));
    }

    // PUT api/quizzes/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<QuizResponse>> Update(Guid id, QuizRequest request, CancellationToken ct)
    {
        var errors = QuizRequestValidator.Validate(request);
        if (errors.Count > 0)
            return ValidationProblem(new ValidationProblemDetails(errors));

        var userId = UserId;
        var quiz = await db.Quizzes
            .Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.Id == id, ct);

        // Si no lo puede ni ver, respondemos como si no existiera
        if (quiz is null || !QuizAccess.CanView(quiz, userId))
            return NotFound();

        // Lo ve (es público), pero no es suyo
        if (!QuizAccess.CanEdit(quiz, userId))
            return Forbid();

        quiz.Title = request.Title.Trim();
        quiz.Description = QuizMappings.NormalizeDescription(request.Description);
        quiz.IsPublic = request.IsPublic;

        db.Questions.RemoveRange(quiz.Questions);
        var newQuestions = request.ToQuestions(quiz.Id);
        db.Questions.AddRange(newQuestions);

        await db.SaveChangesAsync(ct);

        return Ok(quiz.ToResponse(newQuestions, userId));
    }

    // DELETE api/quizzes/{id}
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = UserId;
        var deleted = await db.Quizzes
            .Where(q => q.Id == id && q.OwnerId == userId)   // solo si es suyo
            .ExecuteDeleteAsync(ct);

        return deleted == 0 ? NotFound() : NoContent();
    }

    // POST api/quizzes/{id}/copy
    // Crea una copia PRIVADA del quiz a nombre de quien la pide
    [HttpPost("{id:guid}/copy")]
    public async Task<ActionResult<QuizResponse>> Copy(Guid id, CancellationToken ct)
    {
        var userId = UserId;
        var original = await db.Quizzes
            .AsNoTracking()
            .Include(q => q.Questions).ThenInclude(q => q.Options)
            .Where(QuizAccess.VisibleTo(userId))
            .FirstOrDefaultAsync(q => q.Id == id, ct);

        if (original is null)
            return NotFound();

        var title = $"{original.Title} (copia)";

        var copy = new Quiz
        {
            Title = title.Length <= 100 ? title : title[..100],
            Description = original.Description,
            OwnerId = userId,
            IsPublic = false,
            Questions = original.Questions
                .OrderBy(q => q.Order)
                .Select(q => new Question
                {
                    Text = q.Text,
                    Order = q.Order,
                    TimeLimitSeconds = q.TimeLimitSeconds,
                    Options = q.Options
                        .OrderBy(o => o.Order)
                        .Select(o => new AnswerOption { Text = o.Text, IsCorrect = o.IsCorrect, Order = o.Order })
                        .ToList(),
                })
                .ToList(),
        };

        db.Quizzes.Add(copy);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = copy.Id }, copy.ToResponse(userId));
    }

    // POST api/quizzes/generate
    [HttpPost("generate")]
    [EnableRateLimiting("ai")]
    public async Task<ActionResult<QuizRequest>> Generate(
        GenerateQuizRequest request,
        [FromServices] IQuestionGenerator generator,
        CancellationToken ct)
    {
        var errors = GenerateQuizRequestValidator.Validate(request);
        if (errors.Count > 0)
            return ValidationProblem(new ValidationProblemDetails(errors));

        try
        {
            return Ok(await generator.GenerateAsync(request, ct));
        }
        catch (QuestionGenerationException ex)
        {
            return Problem(
                detail: ex.Message,
                statusCode: ex.IsRateLimited
                    ? StatusCodes.Status429TooManyRequests
                    : StatusCodes.Status502BadGateway);
        }
    }

    // ===== Métodos internos =====

    private async Task<List<QuizSummaryResponse>> GetSummaries(IQueryable<Quiz> query, CancellationToken ct)
    {
        var userId = UserId;

        return await query
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new QuizSummaryResponse(
                q.Id,
                q.Title,
                q.Description,
                q.Questions.Count,
                q.CreatedAt,
                q.IsPublic,
                q.OwnerId == null,
                q.OwnerId == userId))
            .ToListAsync(ct);
    }
}