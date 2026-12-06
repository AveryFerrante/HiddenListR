using System.Text.Json.Serialization;

namespace HiddenListR.Domain.Entities;

public class ItemCreateActionDetails
{
    public int Id { get; set; }
    public int WishListId { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public bool HasLink { get; set; }
    public DateTime CreatedDateUtc { get; set; }
    public DateTime? UpdatedDateUtc { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CreatedFor { get; set; }

    public static ItemCreateActionDetails FromItem(WishListItem item, string? createdFor = null)
    {
        return new ItemCreateActionDetails
        {
            Id = item.Id,
            WishListId = item.WishListId,
            Title = item.Title,
            Description = item.Description,
            HasLink = !string.IsNullOrWhiteSpace(item.ProductUrl),
            CreatedDateUtc = item.CreatedDateUtc,
            UpdatedDateUtc = item.UpdatedDateUtc,
            CreatedFor = createdFor
        };
    }
}
