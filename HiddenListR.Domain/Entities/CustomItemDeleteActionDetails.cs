namespace HiddenListR.Domain.Entities;

public class CustomItemDeleteActionDetails
{
    public int CustomItemId { get; set; }
    public int OwnerUserId { get; set; }
    public required string OwnerName { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public bool HasLink { get; set; }
    public DateTime CreatedDateUtc { get; set; }
}
