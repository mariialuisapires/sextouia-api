using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Suggestions;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/suggestions")]
public class SuggestionsController(SuggestionService suggestionService) : ControllerBase
{
    /// <summary>Análise mais recente da semana atual. 204 se ainda não foi gerada.</summary>
    [HttpGet("current")]
    [ProducesResponseType<SuggestionBatchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult<SuggestionBatchDto>> GetCurrent(CancellationToken cancellationToken)
    {
        var batch = await suggestionService.GetCurrentAsync(User.GetUserId(), cancellationToken);
        return batch is null ? NoContent() : Ok(batch);
    }

    /// <summary>Gera uma nova análise da semana com a IA (ou com as regras, se a IA não estiver disponível).</summary>
    [HttpPost("generate")]
    public async Task<ActionResult<SuggestionBatchDto>> Generate(CancellationToken cancellationToken)
    {
        return Ok(await suggestionService.GenerateAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>Útil / não útil. Vale para a análise inteira à qual a sugestão pertence.</summary>
    [HttpPatch("{id:guid}/feedback")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Feedback(Guid id, FeedbackRequest request, CancellationToken cancellationToken)
    {
        await suggestionService.FeedbackAsync(User.GetUserId(), id, request.Useful, cancellationToken);
        return NoContent();
    }

    /// <summary>Marca a análise como lida (a tela Sugestão chama ao abrir).</summary>
    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        await suggestionService.MarkReadAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }
}
