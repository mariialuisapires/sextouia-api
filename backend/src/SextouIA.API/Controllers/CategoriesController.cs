using Microsoft.AspNetCore.Mvc;
using SextouIA.Application.Categories;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(CategoryService categoryService) : ControllerBase
{
    /// <summary>Lista as categorias padrão do sistema (e, a partir da Sprint 2, as personalizadas do usuário).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> Get(CancellationToken cancellationToken)
    {
        // Sprint 2: trocar null pelo id do usuário vindo do JWT.
        var categories = await categoryService.ListAsync(userId: null, cancellationToken);
        return Ok(categories);
    }
}
