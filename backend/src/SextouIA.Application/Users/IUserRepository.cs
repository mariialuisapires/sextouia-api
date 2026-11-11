using SextouIA.Domain.Entities;

namespace SextouIA.Application.Users;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Busca pelo e-mail já normalizado (minúsculas, sem espaços).</summary>
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);

    Task AddAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>Salva alterações num usuário obtido por GetByIdAsync (que o EF rastreia).</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
