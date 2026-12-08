using SextouIA.Domain.Entities;

namespace SextouIA.Application.Admin;

public interface IAdminRepository
{
    /// <summary>Contas com contagens de uso, das mais novas para as mais antigas; filtra por nome ou e-mail.</summary>
    Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(string? search, CancellationToken cancellationToken = default);

    /// <summary>Resumo de uma conta (para devolver depois de editar).</summary>
    Task<AdminUserDto?> GetUserAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Exclui a conta. O ON DELETE CASCADE do banco apaga categorias, semanas, transações, metas, conquistas e sugestões.</summary>
    Task DeleteUserAsync(User user, CancellationToken cancellationToken = default);
}
