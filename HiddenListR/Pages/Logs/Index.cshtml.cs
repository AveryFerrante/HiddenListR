using HiddenListR.Auth;
using HiddenListR.Domain.Entities;
using HiddenListR.Domain.Repositories;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HiddenListR.Pages.Logs;

[AdminOnly]
public class IndexModel(IUserActionLogRepository actionLogRepository) : PageModel
{
    public List<UserActionLog> Logs { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Logs = await actionLogRepository.GetRecentAsync(30, cancellationToken);
    }
}
