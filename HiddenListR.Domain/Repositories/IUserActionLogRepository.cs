using HiddenListR.Domain.Entities;

namespace HiddenListR.Domain.Repositories;

public interface IUserActionLogRepository
{
    Task LogAsync(int userId, UserActionType action, int? eventId = null, string? actionDetailsJson = null, CancellationToken cancellationToken = default);
    Task<List<UserActionLog>> GetRecentAsync(int count, CancellationToken cancellationToken = default);
}
