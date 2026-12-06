namespace HiddenListR.Domain.Entities;

public class UserActionLog
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? EventId { get; set; }
    public UserActionType Action { get; set; }
    public string? ActionDetailsJson { get; set; }
    public DateTime CreatedDateUtc { get; set; }

    public User User { get; set; } = null!;
    public Event? Event { get; set; }
}
