using SextouIA.Domain.Entities;

namespace SextouIA.Application.Categories;

public interface ICategoryRepository
{
    /// <summary>
    /// Categorias ativas visíveis para o usuário: as padrão do sistema
    /// e, se <paramref name="userId"/> for informado, as personalizadas dele.
    /// </summary>
    Task<IReadOnlyList<Category>> ListAvailableAsync(Guid? userId, CancellationToken cancellationToken = default);
}
