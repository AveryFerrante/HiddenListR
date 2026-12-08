namespace HiddenListR.Domain.Entities;

public class CustomItemCreateActionDetails
{
    public int CustomItemId { get; set; }
    public int OwnerUserId { get; set; }
    public required string OwnerName { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public bool HasLink { get; set; }
    public DateTime CreatedDateUtc { get; set; }
    public DateTime? UpdatedDateUtc { get; set; }

    public static CustomItemCreateActionDetails FromItem(CustomWishListItem item, string ownerName)
    {
        return new CustomItemCreateActionDetails
        {
            CustomItemId = item.Id,
            OwnerUserId = item.OwnerUserId,
            OwnerName = ownerName,
            Title = item.Title,
            Description = item.Description,
            HasLink = !string.IsNullOrWhiteSpace(item.ProductUrl),
            CreatedDateUtc = item.CreatedDateUtc,
            UpdatedDateUtc = item.UpdatedDateUtc
        };
    }
}
