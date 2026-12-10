namespace HiddenListR.Domain.Entities;

public class CustomWishListItem
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public int OwnerUserId { get; set; }
    public int CreatedByUserId { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public string? ProductUrl { get; set; }
    public DateTime CreatedDateUtc { get; set; }
    public DateTime? UpdatedDateUtc { get; set; }
    public bool IsPurchased { get; set; }

    public Event Event { get; set; } = null!;
    public User OwnerUser { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
}
