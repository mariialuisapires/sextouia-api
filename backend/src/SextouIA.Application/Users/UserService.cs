using SextouIA.Application.Common;

namespace SextouIA.Application.Users;

public class UserService(IUserRepository users)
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
}
