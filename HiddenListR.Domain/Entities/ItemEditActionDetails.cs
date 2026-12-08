using System.Text.Json.Serialization;

namespace HiddenListR.Domain.Entities;

public class ItemEditActionDetails
{
    public int ItemId { get; set; }
    public int WishListId { get; set; }
    public string OldTitle { get; set; } = string.Empty;
    public string NewTitle { get; set; } = string.Empty;
    public string? OldDescription { get; set; }
    public string? NewDescription { get; set; }
    public bool OldHasLink { get; set; }
    public bool NewHasLink { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EditedFor { get; set; }
}
