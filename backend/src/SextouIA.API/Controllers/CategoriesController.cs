using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Categories;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(CategoryService categoryService) : ControllerBase
{
    /// <summary>Categorias padrão do sistema e as personalizadas do usuário logado.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> Get(CancellationToken cancellationToken)
    {
        var categories = await categoryService.ListAsync(User.GetUserId(), cancellationToken);
        return Ok(categories);
    }
}
