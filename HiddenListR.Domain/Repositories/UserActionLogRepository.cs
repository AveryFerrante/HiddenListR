using HiddenListR.Domain.Data;
using HiddenListR.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HiddenListR.Domain.Repositories;

public class UserActionLogRepository(AppDbContext dbContext) : IUserActionLogRepository
{
    public async Task LogAsync(int userId, UserActionType action, int? eventId = null, string? actionDetailsJson = null, CancellationToken cancellationToken = default)
    {
        dbContext.UserActionLogs.Add(new UserActionLog
        {
            UserId = userId,
            EventId = eventId,
            Action = action,
            ActionDetailsJson = actionDetailsJson,
            CreatedDateUtc = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<UserActionLog>> GetRecentAsync(int count, CancellationToken cancellationToken = default)
    {
        return await dbContext.UserActionLogs
            .AsNoTracking()
            .Include(l => l.User)
            .Include(l => l.Event)
            .OrderByDescending(l => l.CreatedDateUtc)
            .ThenByDescending(l => l.Id)
            .Take(count)
            .ToListAsync(cancellationToken);
    }
}
