using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Categories;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(CategoryService categoryService) : ControllerBase
{
    /// <summary>Categorias padrão do sistema e as personalizadas do usuário logado (padrão primeiro).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> Get(CancellationToken cancellationToken)
    {
        var categories = await categoryService.ListAsync(User.GetUserId(), cancellationToken);
        return Ok(categories);
    }

    /// <summary>Cria uma categoria personalizada (nome, emoji e cor).</summary>
    [HttpPost]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CategoryDto>> Create(CategoryRequest request, CancellationToken cancellationToken)
    {
        var created = await categoryService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return Created("/api/categories", created);
    }
}
