using SextouIA.Domain.Entities;

namespace SextouIA.Application.Categories;

public interface ICategoryRepository
{
    /// <summary>
    /// Categorias ativas visíveis para o usuário: as padrão do sistema
    /// e, se <paramref name="userId"/> for informado, as personalizadas dele.
    /// </summary>
    Task<IReadOnlyList<Category>> ListAvailableAsync(Guid? userId, CancellationToken cancellationToken = default);

    /// <summary>A categoria existe, está ativa e é padrão ou do próprio usuário?</summary>
    Task<bool> IsAvailableAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default);

    /// <summary>Categoria padrão do sistema pelo nome (ex.: "Investimentos"), ou null.</summary>
    Task<Category?> GetDefaultByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Já existe categoria visível para o usuário com esse nome (sem diferenciar maiúsculas)?</summary>
    Task<bool> NameTakenAsync(Guid userId, string name, CancellationToken cancellationToken = default);

    Task AddAsync(Category category, CancellationToken cancellationToken = default);
}
