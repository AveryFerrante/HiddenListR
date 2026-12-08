namespace HiddenListR.Domain.Entities;

public class ItemClaimActionDetails
{
    public int ItemId { get; set; }
    public int WishListId { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public bool HasLink { get; set; }
    public DateTime CreatedDateUtc { get; set; }
    public DateTime? UpdatedDateUtc { get; set; }
    public int OwnerUserId { get; set; }
    public required string OwnerName { get; set; }
}
