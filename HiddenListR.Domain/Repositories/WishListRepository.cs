using HiddenListR.Domain.Data;
using HiddenListR.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HiddenListR.Domain.Repositories;

public class WishListRepository(AppDbContext dbContext) : IWishListRepository
{
    public async Task<List<WishListItem>> GetItemsAsync(int eventId, int ownerUserId, CancellationToken cancellationToken = default)
    {
        var wishList = await dbContext.WishLists
            .AsNoTracking()
            .Include(wl => wl.Items)
            .FirstOrDefaultAsync(wl => wl.EventId == eventId && wl.OwnerUserId == ownerUserId, cancellationToken);
        return wishList?.Items.OrderByDescending(i => i.CreatedDateUtc).ToList() ?? [];
    }

    public async Task<Dictionary<int, List<WishListItemForViewer>>> GetItemsForOtherUsersAsync(int eventId, IEnumerable<int> otherUserIds, int viewerUserId, CancellationToken cancellationToken = default)
    {
        var ids = otherUserIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        var items = await dbContext.WishListItems
            .AsNoTracking()
            .Where(i => i.WishList.EventId == eventId && ids.Contains(i.WishList.OwnerUserId))
            .Select(i => new
            {
                i.WishList.OwnerUserId,
                Item = i,
                ClaimedByUserId = (int?)i.Purchase!.PurchasedByUserId,
                ClaimedByFirstName = i.Purchase != null ? i.Purchase.PurchasedByUser.FirstName : null,
                ClaimedByLastName = i.Purchase != null ? i.Purchase.PurchasedByUser.LastName : null,
                IsPurchased = i.Purchase != null && i.Purchase.IsPurchased
            })
            .ToListAsync(cancellationToken);

        var customItems = await dbContext.CustomWishListItems
            .AsNoTracking()
            .Where(c => c.EventId == eventId && ids.Contains(c.OwnerUserId) && c.OwnerUserId != viewerUserId)
            .Select(c => new
            {
                Item = c,
                CreatedByFirstName = c.CreatedByUser.FirstName,
                CreatedByLastName = c.CreatedByUser.LastName
            })
            .ToListAsync(cancellationToken);

        var result = new Dictionary<int, List<WishListItemForViewer>>();
        foreach (var ownerId in ids)
        {
            var ownerItems = new List<WishListItemForViewer>();

            ownerItems.AddRange(items
                .Where(x => x.OwnerUserId == ownerId)
                .Select(x => new WishListItemForViewer(
                    x.Item.Id,
                    x.Item.Title,
                    x.Item.Description,
                    x.Item.ProductUrl,
                    x.Item.CreatedDateUtc,
                    x.OwnerUserId == viewerUserId || x.ClaimedByUserId is null
                        ? ItemClaimState.None
                        : x.ClaimedByUserId == viewerUserId
                            ? ItemClaimState.ClaimedByMe
                            : ItemClaimState.ClaimedByOther,
                    x.ClaimedByUserId is not null && x.ClaimedByUserId != viewerUserId
                        ? $"{x.ClaimedByFirstName} {x.ClaimedByLastName}".Trim()
                        : null,
                    IsPurchased: x.ClaimedByUserId == viewerUserId && x.IsPurchased)));

            ownerItems.AddRange(customItems
                .Where(x => x.Item.OwnerUserId == ownerId)
                .Select(x => new WishListItemForViewer(
                    x.Item.Id,
                    x.Item.Title,
                    x.Item.Description,
                    x.Item.ProductUrl,
                    x.Item.CreatedDateUtc,
                    x.Item.CreatedByUserId == viewerUserId ? ItemClaimState.ClaimedByMe : ItemClaimState.ClaimedByOther,
                    x.Item.CreatedByUserId != viewerUserId
                        ? $"{x.CreatedByFirstName} {x.CreatedByLastName}".Trim()
                        : null,
                    IsCustom: true,
                    CustomCreatedByUserId: x.Item.CreatedByUserId,
                    CustomCreatedByName: $"{x.CreatedByFirstName} {x.CreatedByLastName}".Trim(),
                    IsPurchased: x.Item.CreatedByUserId == viewerUserId && x.Item.IsPurchased)));

            result[ownerId] = ownerItems.OrderByDescending(x => x.CreatedDateUtc).ToList();
        }

        return result;
    }

    public async Task<WishListItem> AddItemAsync(int eventId, int ownerUserId, string title, string? description, string? productUrl, CancellationToken cancellationToken = default)
    {
        var wishList = await dbContext.WishLists
            .FirstOrDefaultAsync(wl => wl.EventId == eventId && wl.OwnerUserId == ownerUserId, cancellationToken);
        if (wishList is null)
        {
            wishList = new WishList
            {
                EventId = eventId,
                OwnerUserId = ownerUserId,
                CreatedDateUtc = DateTime.UtcNow
            };
            dbContext.WishLists.Add(wishList);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var item = new WishListItem
        {
            WishListId = wishList.Id,
            Title = title,
            Description = description,
            ProductUrl = productUrl,
            CreatedDateUtc = DateTime.UtcNow
        };
        dbContext.WishListItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        return item;
    }

    public async Task<ItemEditActionDetails?> UpdateItemAsync(int eventId, int itemId, int ownerUserId, string title, string? description, string? productUrl, string? editedFor = null, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.WishListItems
            .FirstOrDefaultAsync(i => i.Id == itemId
                                      && i.WishList.EventId == eventId
                                      && i.WishList.OwnerUserId == ownerUserId,
                cancellationToken);
        if (item is null) return null;

        var details = new ItemEditActionDetails
        {
            ItemId = item.Id,
            WishListId = item.WishListId,
            OldTitle = item.Title,
            NewTitle = title,
            OldDescription = item.Description,
            NewDescription = description,
            OldHasLink = !string.IsNullOrWhiteSpace(item.ProductUrl),
            NewHasLink = !string.IsNullOrWhiteSpace(productUrl),
            EditedFor = editedFor
        };

        item.Title = title;
        item.Description = description;
        item.ProductUrl = productUrl;
        item.UpdatedDateUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return details;
    }

    public async Task<ItemClaimActionDetails?> ClaimItemAsync(int eventId, int itemId, int claimingUserId, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.WishListItems
            .Where(i => i.Id == itemId && i.WishList.EventId == eventId && i.WishList.OwnerUserId != claimingUserId)
            .Select(i => new
            {
                Item = i,
                OwnerUserId = i.WishList.OwnerUserId,
                OwnerFirstName = i.WishList.OwnerUser.FirstName,
                OwnerLastName = i.WishList.OwnerUser.LastName,
                Claimed = i.Purchase != null
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (item is null || item.Claimed) return null;

        dbContext.WishListItemPurchases.Add(new WishListItemPurchase
        {
            WishListItemId = itemId,
            PurchasedByUserId = claimingUserId,
            PurchasedDateUtc = DateTime.UtcNow
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new ItemClaimActionDetails
            {
                ItemId = item.Item.Id,
                WishListId = item.Item.WishListId,
                Title = item.Item.Title,
                Description = item.Item.Description,
                HasLink = !string.IsNullOrWhiteSpace(item.Item.ProductUrl),
                CreatedDateUtc = item.Item.CreatedDateUtc,
                UpdatedDateUtc = item.Item.UpdatedDateUtc,
                OwnerUserId = item.OwnerUserId,
                OwnerName = $"{item.OwnerFirstName} {item.OwnerLastName}".Trim()
            };
        }
        catch (DbUpdateException)
        {
            return null;
        }
    }

    public async Task<int?> UnclaimItemAsync(int eventId, int itemId, int claimingUserId, CancellationToken cancellationToken = default)
    {
        var purchase = await dbContext.WishListItemPurchases
            .Include(p => p.WishListItem)
                .ThenInclude(i => i.WishList)
            .FirstOrDefaultAsync(p => p.WishListItemId == itemId
                                      && p.PurchasedByUserId == claimingUserId
                                      && p.WishListItem.WishList.EventId == eventId
                                      && p.WishListItem.WishList.OwnerUserId != claimingUserId,
                cancellationToken);
        if (purchase is null) return null;

        var ownerUserId = purchase.WishListItem.WishList.OwnerUserId;
        dbContext.WishListItemPurchases.Remove(purchase);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ownerUserId;
    }

    public async Task<int?> SetItemPurchasedAsync(int eventId, int itemId, int claimingUserId, bool isPurchased, CancellationToken cancellationToken = default)
    {
        var purchase = await dbContext.WishListItemPurchases
            .Include(p => p.WishListItem)
                .ThenInclude(i => i.WishList)
            .FirstOrDefaultAsync(p => p.WishListItemId == itemId
                                      && p.PurchasedByUserId == claimingUserId
                                      && p.WishListItem.WishList.EventId == eventId
                                      && p.WishListItem.WishList.OwnerUserId != claimingUserId,
                cancellationToken);
        if (purchase is null) return null;

        purchase.IsPurchased = isPurchased;
        await dbContext.SaveChangesAsync(cancellationToken);
        return purchase.WishListItem.WishList.OwnerUserId;
    }

    public async Task<CustomWishListItem> AddCustomItemAsync(int eventId, int ownerUserId, int createdByUserId, string title, string? description, string? productUrl, CancellationToken cancellationToken = default)
    {
        var item = new CustomWishListItem
        {
            EventId = eventId,
            OwnerUserId = ownerUserId,
            CreatedByUserId = createdByUserId,
            Title = title,
            Description = description,
            ProductUrl = productUrl,
            CreatedDateUtc = DateTime.UtcNow
        };
        dbContext.CustomWishListItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        return item;
    }

    public async Task<CustomItemEditActionDetails?> UpdateCustomItemAsync(int eventId, int customItemId, int actorUserId, bool isAdmin, string title, string? description, string? productUrl, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.CustomWishListItems
            .Include(c => c.OwnerUser)
            .FirstOrDefaultAsync(c => c.Id == customItemId
                                      && c.EventId == eventId
                                      && (isAdmin || c.CreatedByUserId == actorUserId),
                cancellationToken);
        if (item is null) return null;

        var details = new CustomItemEditActionDetails
        {
            CustomItemId = item.Id,
            OwnerUserId = item.OwnerUserId,
            OwnerName = $"{item.OwnerUser.FirstName} {item.OwnerUser.LastName}".Trim(),
            OldTitle = item.Title,
            NewTitle = title,
            OldDescription = item.Description,
            NewDescription = description,
            OldHasLink = !string.IsNullOrWhiteSpace(item.ProductUrl),
            NewHasLink = !string.IsNullOrWhiteSpace(productUrl)
        };

        item.Title = title;
        item.Description = description;
        item.ProductUrl = productUrl;
        item.UpdatedDateUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return details;
    }

    public async Task<CustomItemDeleteActionDetails?> DeleteCustomItemAsync(int eventId, int customItemId, int actorUserId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.CustomWishListItems
            .Include(c => c.OwnerUser)
            .FirstOrDefaultAsync(c => c.Id == customItemId
                                      && c.EventId == eventId
                                      && (isAdmin || c.CreatedByUserId == actorUserId),
                cancellationToken);
        if (item is null) return null;

        var details = new CustomItemDeleteActionDetails
        {
            CustomItemId = item.Id,
            OwnerUserId = item.OwnerUserId,
            OwnerName = $"{item.OwnerUser.FirstName} {item.OwnerUser.LastName}".Trim(),
            Title = item.Title,
            Description = item.Description,
            HasLink = !string.IsNullOrWhiteSpace(item.ProductUrl),
            CreatedDateUtc = item.CreatedDateUtc
        };

        dbContext.CustomWishListItems.Remove(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        return details;
    }

    public async Task<int?> SetCustomItemPurchasedAsync(int eventId, int customItemId, int claimingUserId, bool isPurchased, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.CustomWishListItems
            .FirstOrDefaultAsync(c => c.Id == customItemId
                                      && c.EventId == eventId
                                      && c.CreatedByUserId == claimingUserId
                                      && c.OwnerUserId != claimingUserId,
                cancellationToken);
        if (item is null) return null;

        item.IsPurchased = isPurchased;
        await dbContext.SaveChangesAsync(cancellationToken);
        return item.OwnerUserId;
    }
}
