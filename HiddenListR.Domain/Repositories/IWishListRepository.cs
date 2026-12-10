using HiddenListR.Domain.Entities;

namespace HiddenListR.Domain.Repositories;

public interface IWishListRepository
{
    Task<List<WishListItem>> GetItemsAsync(int eventId, int ownerUserId, CancellationToken cancellationToken = default);
    Task<Dictionary<int, List<WishListItemForViewer>>> GetItemsForOtherUsersAsync(int eventId, IEnumerable<int> otherUserIds, int viewerUserId, CancellationToken cancellationToken = default);
    Task<WishListItem> AddItemAsync(int eventId, int ownerUserId, string title, string? description, string? productUrl, CancellationToken cancellationToken = default);
    Task<ItemEditActionDetails?> UpdateItemAsync(int eventId, int itemId, int ownerUserId, string title, string? description, string? productUrl, string? editedFor = null, CancellationToken cancellationToken = default);
    Task<ItemClaimActionDetails?> ClaimItemAsync(int eventId, int itemId, int claimingUserId, CancellationToken cancellationToken = default);
    Task<int?> UnclaimItemAsync(int eventId, int itemId, int claimingUserId, CancellationToken cancellationToken = default);
    Task<int?> SetItemPurchasedAsync(int eventId, int itemId, int claimingUserId, bool isPurchased, CancellationToken cancellationToken = default);
    Task<int?> SetCustomItemPurchasedAsync(int eventId, int customItemId, int claimingUserId, bool isPurchased, CancellationToken cancellationToken = default);
    Task<CustomWishListItem> AddCustomItemAsync(int eventId, int ownerUserId, int createdByUserId, string title, string? description, string? productUrl, CancellationToken cancellationToken = default);
    Task<CustomItemEditActionDetails?> UpdateCustomItemAsync(int eventId, int customItemId, int actorUserId, bool isAdmin, string title, string? description, string? productUrl, CancellationToken cancellationToken = default);
    Task<CustomItemDeleteActionDetails?> DeleteCustomItemAsync(int eventId, int customItemId, int actorUserId, bool isAdmin, CancellationToken cancellationToken = default);
}
