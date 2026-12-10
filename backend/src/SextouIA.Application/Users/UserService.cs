using SextouIA.Application.Common;

namespace SextouIA.Application.Users;

public class UserService(IUserRepository users, IUserBudgetUpdater budgets)
{
    public async Task<UserDto> GetMeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            throw new NotFoundException("Usuário não encontrado.");
        }

        return UserDto.From(user);
    }

    /// <summary>Atualiza nome e renda semanal. A renda vale a partir da semana atual (as encerradas não mudam).</summary>
    public async Task<UserDto> UpdateMeAsync(Guid userId, UpdateMeRequest request, CancellationToken cancellationToken = default)
    {
        if (request.WeeklyIncome <= 0) throw new BusinessRuleException("A renda semanal deve ser maior que zero.");
        if (string.IsNullOrWhiteSpace(request.Name)) throw new BusinessRuleException("Informe seu nome.");

        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || !user.IsActive) throw new NotFoundException("Usuário não encontrado.");

        var incomeChanged = user.WeeklyIncome != request.WeeklyIncome;
        user.Name = request.Name.Trim();
        user.WeeklyIncome = request.WeeklyIncome;
        await users.SaveChangesAsync(cancellationToken);

        if (incomeChanged) await budgets.ApplyIncomeToCurrentWeekAsync(userId, request.WeeklyIncome, cancellationToken);
        return UserDto.From(user);
    }

    /// <summary>Tamanho máximo da imagem decodificada. O app manda um JPEG de 256×256 (uns 20 KB).</summary>
    public const int MaxPhotoBytes = 300 * 1024;

    private static readonly (string Prefix, byte[] Magic)[] PhotoFormats =
    [
        ("data:image/jpeg;base64,", [0xFF, 0xD8, 0xFF]),
        ("data:image/png;base64,", [0x89, 0x50, 0x4E, 0x47]),
    ];

    /// <summary>Foto de perfil (data URL) ou null. Fica fora do UserDto para não pesar no login nem no /me.</summary>
    public async Task<ProfilePhotoDto> GetPhotoAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await GetActiveAsync(userId, cancellationToken);
        return new ProfilePhotoDto(user.ProfilePhoto);
    }

    /// <summary>Troca a foto. Aceita só data URL de JPEG ou PNG, com o conteúdo conferido e até MaxPhotoBytes.</summary>
    public async Task<ProfilePhotoDto> UpdatePhotoAsync(Guid userId, UpdatePhotoRequest request, CancellationToken cancellationToken = default)
    {
        var photo = request.Photo.Trim();
        var format = PhotoFormats.FirstOrDefault(f => photo.StartsWith(f.Prefix, StringComparison.Ordinal));
        if (format.Prefix is null) throw new BusinessRuleException("A foto precisa ser uma imagem JPEG ou PNG.");

        var base64 = photo[format.Prefix.Length..];
        var buffer = new byte[base64.Length * 3 / 4 + 3];
        if (!Convert.TryFromBase64String(base64, buffer, out var size) || size < format.Magic.Length)
        {
            throw new BusinessRuleException("Não foi possível ler a imagem.");
        }
        if (size > MaxPhotoBytes) throw new BusinessRuleException("A foto é grande demais (máximo de 300 KB).");
        if (!buffer.AsSpan(0, format.Magic.Length).SequenceEqual(format.Magic))
        {
            throw new BusinessRuleException("A foto precisa ser uma imagem JPEG ou PNG.");
        }

        var user = await GetActiveAsync(userId, cancellationToken);
        user.ProfilePhoto = photo;
        await users.SaveChangesAsync(cancellationToken);
        return new ProfilePhotoDto(photo);
    }

    public async Task DeletePhotoAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await GetActiveAsync(userId, cancellationToken);
        if (user.ProfilePhoto is null) return;
        user.ProfilePhoto = null;
        await users.SaveChangesAsync(cancellationToken);
    }

    private async Task<Domain.Entities.User> GetActiveAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || !user.IsActive) throw new NotFoundException("Usuário não encontrado.");
        return user;
    }
}

/// <summary>Leva a nova renda para o orçamento da semana atual (implementado pelo BudgetService).</summary>
public interface IUserBudgetUpdater
{
    Task ApplyIncomeToCurrentWeekAsync(Guid userId, decimal weeklyIncome, CancellationToken cancellationToken = default);
}
