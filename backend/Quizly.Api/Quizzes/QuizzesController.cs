using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quizly.Api.Data;
using Microsoft.AspNetCore.RateLimiting;
using Quizly.Api.Ai;

namespace Quizly.Api.Quizzes;

[ApiController]
[Route("api/quizzes")]
public class QuizzesController(QuizlyDbContext db) : ControllerBase
{
    // GET api/quizzes
    [HttpGet]
    public async Task<ActionResult<List<QuizSummaryResponse>>> GetAll(CancellationToken ct)
    {
        var quizzes = await db.Quizzes
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new QuizSummaryResponse(
                q.Id, q.Title, q.Description, q.Questions.Count, q.CreatedAt))
            .ToListAsync(ct);

        return Ok(quizzes);
    }

    // GET api/quizzes/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<QuizResponse>> GetById(Guid id, CancellationToken ct)
    {
        var quiz = await db.Quizzes
            .AsNoTracking()
            .Include(q => q.Questions).ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id, ct);

        return quiz is null ? NotFound() : Ok(quiz.ToResponse());
    }

    // POST api/quizzes
    [HttpPost]
    public async Task<ActionResult<QuizResponse>> Create(QuizRequest request, CancellationToken ct)
    {
        var errors = QuizRequestValidator.Validate(request);
        if (errors.Count > 0)
            return ValidationProblem(new ValidationProblemDetails(errors));

        var quiz = request.ToEntity();
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = quiz.Id }, quiz.ToResponse());
    }

    // PUT api/quizzes/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<QuizResponse>> Update(Guid id, QuizRequest request, CancellationToken ct)
    {
        var errors = QuizRequestValidator.Validate(request);
        if (errors.Count > 0)
            return ValidationProblem(new ValidationProblemDetails(errors));

        var quiz = await db.Quizzes
            .Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.Id == id, ct);

        if (quiz is null)
            return NotFound();

        quiz.Title = request.Title.Trim();
        quiz.Description = QuizMappings.NormalizeDescription(request.Description);

        // Las preguntas se sustituyen enteras: se borran las antiguas y se crean las nuevas
        db.Questions.RemoveRange(quiz.Questions);
        var newQuestions = request.ToQuestions(quiz.Id);
        db.Questions.AddRange(newQuestions);

        await db.SaveChangesAsync(ct);

        return Ok(quiz.ToResponse(newQuestions));
    }

    // DELETE api/quizzes/{id}
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await db.Quizzes
            .Where(q => q.Id == id)
            .ExecuteDeleteAsync(ct);

        return deleted == 0 ? NotFound() : NoContent();
    }

    // POST api/quizzes/generate
    // Genera un BORRADOR con IA. No se guarda: el profe lo revisa en el editor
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
}