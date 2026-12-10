namespace HiddenListR.Domain.Repositories;

public enum ItemClaimState
{
    None,
    ClaimedByOther,
    ClaimedByMe
}

public record WishListItemForViewer(
    int Id,
    string Title,
    string? Description,
    string? ProductUrl,
    DateTime CreatedDateUtc,
    ItemClaimState Claim,
    string? ClaimedByName = null,
    bool IsCustom = false,
    int? CustomCreatedByUserId = null,
    string? CustomCreatedByName = null,
    bool IsPurchased = false);
