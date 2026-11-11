using SextouIA.Domain.Entities;

namespace SextouIA.Application.Users;

public record UserDto(Guid Id, string Name, string Email, decimal WeeklyIncome)
{
    public static UserDto From(User user) => new(user.Id, user.Name, user.Email, user.WeeklyIncome);
}
