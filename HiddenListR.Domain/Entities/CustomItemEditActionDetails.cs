namespace HiddenListR.Domain.Entities;

public class CustomItemEditActionDetails
{
    public int CustomItemId { get; set; }
    public int OwnerUserId { get; set; }
    public required string OwnerName { get; set; }
    public string OldTitle { get; set; } = string.Empty;
    public string NewTitle { get; set; } = string.Empty;
    public string? OldDescription { get; set; }
    public string? NewDescription { get; set; }
    public bool OldHasLink { get; set; }
    public bool NewHasLink { get; set; }
}
