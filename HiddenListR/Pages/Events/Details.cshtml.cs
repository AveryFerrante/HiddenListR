using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using HiddenListR.Domain.Entities;
using HiddenListR.Domain.Repositories;
using HiddenListR.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HiddenListR.Pages.Events;

public class DetailsModel(IEventRepository eventRepository, IWishListRepository wishListRepository, IUserActionLogRepository actionLogRepository, IUserRepository userRepository, RequestUserContext userContext) : PageModel
{
    private const string ClaimedView = "my-claims";

    public User? CurrentUser => userContext.User;
    public Event? Event { get; private set; }
    public string CurrentViewLabel { get; private set; } = "My List";
    public List<WishListItem> MyItems { get; private set; } = [];
    public List<UserWishList> OtherWishLists { get; private set; } = [];
    public List<ClaimedItemView> ClaimedItems { get; private set; } = [];
    public List<GiftingSummaryEntry> GiftingSummaryCovered { get; private set; } = [];
    public List<User> GiftingSummaryUnclaimedMembers { get; private set; } = [];
    public int GiftingSummaryTotalItems => ClaimedItems.Count;
    public int GiftingSummaryRecipientCount => GiftingSummaryCovered.Count;
    public int ActiveViewUserId { get; private set; }
    public bool ShowingClaimedItems { get; private set; }
    public UserWishList? SelectedOtherList { get; private set; }
    public int TotalItems { get; private set; }
    public int ClaimedCount { get; private set; }
    public int NotClaimedCount => TotalItems - ClaimedCount;
    public bool CanShowClaimCounts { get; private set; }
    public bool CanAddItems { get; private set; }
    public bool CanClaimItems { get; private set; }
    public bool HideBackLink { get; private set; }
    public int AddItemOwnerUserId { get; private set; }
    public string AddItemOwnerName { get; private set; } = "your list";

    [BindProperty(Name = "active_view", SupportsGet = true)]
    public string? ActiveView { get; set; }

    public NewItemInput Input { get; set; } = new();
    public NewItemInput EditInput { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return Forbid();
        if (!await LoadAsync(id, cancellationToken)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostAddItemAsync(int id, int? ownerUserId, [FromForm(Name = "Input")] NewItemInput input, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return StatusCode(403);
        if (await eventRepository.GetByIdAsync(id, cancellationToken) is null) return NotFound();

        var targetUserId = ownerUserId ?? CurrentUser.Id;
        if (targetUserId != CurrentUser.Id && !CurrentUser.IsAdmin()) return StatusCode(403);
        if (!await eventRepository.IsMemberAsync(id, targetUserId, cancellationToken)) return StatusCode(403);
        if (!CurrentUser.IsAdmin() && !await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken)) return StatusCode(403);

        if (!ModelState.IsValid)
        {
            Input = input;
            await LoadAsync(id, cancellationToken);
            return Page();
        }

        var item = await wishListRepository.AddItemAsync(id, targetUserId, input.Title.Trim(),
            string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim(),
            string.IsNullOrWhiteSpace(input.ProductUrl) ? null : input.ProductUrl.Trim(),
            cancellationToken);

        string? createdFor = null;
        if (targetUserId != CurrentUser.Id)
        {
            var targetUser = await userRepository.GetByIdAsync(targetUserId, cancellationToken);
            createdFor = targetUser is null ? targetUserId.ToString() : $"{targetUser.FirstName} {targetUser.LastName}".Trim();
        }

        await actionLogRepository.LogAsync(CurrentUser.Id, UserActionType.ItemCreate, id,
            JsonSerializer.Serialize(ItemCreateActionDetails.FromItem(item, createdFor)),
            cancellationToken);

        return RedirectToPage(new { id, active_view = targetUserId });
    }

    public async Task<IActionResult> OnPostEditItemAsync(int id, int itemId, int ownerUserId, string? active_view, [FromForm(Name = "EditInput")] NewItemInput editInput, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return StatusCode(403);
        if (await eventRepository.GetByIdAsync(id, cancellationToken) is null) return NotFound();
        var isCurrentMember = await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken);
        if (!isCurrentMember && !CurrentUser.IsAdmin()) return StatusCode(403);
        if (ownerUserId != CurrentUser.Id && !CurrentUser.IsAdmin()) return StatusCode(403);

        if (!ModelState.IsValid)
        {
            EditInput = editInput;
            await LoadAsync(id, cancellationToken);
            return Page();
        }

        string? editedFor = null;
        if (ownerUserId != CurrentUser.Id)
        {
            var targetUser = await userRepository.GetByIdAsync(ownerUserId, cancellationToken);
            editedFor = targetUser is null ? ownerUserId.ToString() : $"{targetUser.FirstName} {targetUser.LastName}".Trim();
        }

        var editDetails = await wishListRepository.UpdateItemAsync(id, itemId, ownerUserId, editInput.Title.Trim(),
            string.IsNullOrWhiteSpace(editInput.Description) ? null : editInput.Description.Trim(),
            string.IsNullOrWhiteSpace(editInput.ProductUrl) ? null : editInput.ProductUrl.Trim(),
            editedFor,
            cancellationToken);
        if (editDetails is null) return NotFound();

        await actionLogRepository.LogAsync(CurrentUser.Id, UserActionType.ItemEdit, id,
            JsonSerializer.Serialize(editDetails),
            cancellationToken);

        var view = active_view == "my-claims" ? "my-claims" : ownerUserId.ToString();
        return RedirectToPage(new { id, active_view = view });
    }

    public async Task<IActionResult> OnPostClaimItemAsync(int id, int itemId, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return Forbid();
        if (!await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken)) return Forbid();
        var claimDetails = await wishListRepository.ClaimItemAsync(id, itemId, CurrentUser.Id, cancellationToken);
        if (claimDetails is null) return BadRequest();

        await actionLogRepository.LogAsync(CurrentUser.Id, UserActionType.ItemClaim, id,
            JsonSerializer.Serialize(claimDetails),
            cancellationToken);

        return RedirectToPage(new { id, active_view = claimDetails.OwnerUserId });
    }

    public async Task<IActionResult> OnPostUnclaimItemAsync(int id, int itemId, string? active_view, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return Forbid();
        if (!await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken)) return Forbid();
        var ownerUserId = await wishListRepository.UnclaimItemAsync(id, itemId, CurrentUser.Id, cancellationToken);
        if (ownerUserId is null) return BadRequest();
        var view = active_view == "my-claims" ? "my-claims" : ownerUserId.ToString();
        return RedirectToPage(new { id, active_view = view });
    }

    public async Task<IActionResult> OnPostSetPurchasedAsync(int id, int itemId, bool isCustom, bool isPurchased, string? active_view, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return Forbid();
        if (!await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken)) return Forbid();

        var ownerUserId = isCustom
            ? await wishListRepository.SetCustomItemPurchasedAsync(id, itemId, CurrentUser.Id, isPurchased, cancellationToken)
            : await wishListRepository.SetItemPurchasedAsync(id, itemId, CurrentUser.Id, isPurchased, cancellationToken);
        if (ownerUserId is null) return BadRequest();

        var view = active_view == ClaimedView ? ClaimedView : ownerUserId.Value.ToString();
        return RedirectToPage(new { id, active_view = view });
    }

    public async Task<IActionResult> OnPostAddCustomItemAsync(int id, int ownerUserId, [FromForm(Name = "Input")] NewItemInput input, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return StatusCode(403);
        if (await eventRepository.GetByIdAsync(id, cancellationToken) is null) return NotFound();
        if (!CurrentUser.IsAdmin() && !await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken)) return StatusCode(403);
        if (ownerUserId == CurrentUser.Id) return StatusCode(403);
        if (!await eventRepository.IsMemberAsync(id, ownerUserId, cancellationToken)) return StatusCode(403);

        if (!ModelState.IsValid)
        {
            Input = input;
            await LoadAsync(id, cancellationToken);
            return Page();
        }

        var item = await wishListRepository.AddCustomItemAsync(id, ownerUserId, CurrentUser.Id, input.Title.Trim(),
            string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim(),
            string.IsNullOrWhiteSpace(input.ProductUrl) ? null : input.ProductUrl.Trim(),
            cancellationToken);

        var owner = await userRepository.GetByIdAsync(ownerUserId, cancellationToken);
        var ownerName = owner is null ? ownerUserId.ToString() : $"{owner.FirstName} {owner.LastName}".Trim();

        await actionLogRepository.LogAsync(CurrentUser.Id, UserActionType.CustomItemCreate, id,
            JsonSerializer.Serialize(CustomItemCreateActionDetails.FromItem(item, ownerName)),
            cancellationToken);

        return RedirectToPage(new { id, active_view = ownerUserId });
    }

    public async Task<IActionResult> OnPostEditCustomItemAsync(int id, int customItemId, string? active_view, [FromForm(Name = "EditInput")] NewItemInput editInput, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return StatusCode(403);
        if (await eventRepository.GetByIdAsync(id, cancellationToken) is null) return NotFound();
        if (!CurrentUser.IsAdmin() && !await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken)) return StatusCode(403);

        if (!ModelState.IsValid)
        {
            EditInput = editInput;
            await LoadAsync(id, cancellationToken);
            return Page();
        }

        var details = await wishListRepository.UpdateCustomItemAsync(id, customItemId, CurrentUser.Id, CurrentUser.IsAdmin(),
            editInput.Title.Trim(),
            string.IsNullOrWhiteSpace(editInput.Description) ? null : editInput.Description.Trim(),
            string.IsNullOrWhiteSpace(editInput.ProductUrl) ? null : editInput.ProductUrl.Trim(),
            cancellationToken);
        if (details is null) return NotFound();

        await actionLogRepository.LogAsync(CurrentUser.Id, UserActionType.CustomItemEdit, id,
            JsonSerializer.Serialize(details),
            cancellationToken);

        var view = active_view == ClaimedView ? ClaimedView : details.OwnerUserId.ToString();
        return RedirectToPage(new { id, active_view = view });
    }

    public async Task<IActionResult> OnPostDeleteCustomItemAsync(int id, int customItemId, string? active_view, CancellationToken cancellationToken)
    {
        if (CurrentUser is null) return StatusCode(403);
        if (await eventRepository.GetByIdAsync(id, cancellationToken) is null) return NotFound();
        if (!CurrentUser.IsAdmin() && !await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken)) return StatusCode(403);

        var details = await wishListRepository.DeleteCustomItemAsync(id, customItemId, CurrentUser.Id, CurrentUser.IsAdmin(), cancellationToken);
        if (details is null) return NotFound();

        await actionLogRepository.LogAsync(CurrentUser.Id, UserActionType.CustomItemDelete, id,
            JsonSerializer.Serialize(details),
            cancellationToken);

        var view = active_view == ClaimedView ? ClaimedView : details.OwnerUserId.ToString();
        return RedirectToPage(new { id, active_view = view });
    }

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        Event = await eventRepository.GetByIdAsync(id, cancellationToken);
        if (Event is null || CurrentUser is null) return false;
        var isCurrentMember = await eventRepository.IsMemberAsync(id, CurrentUser.Id, cancellationToken);
        if (!isCurrentMember && !CurrentUser.IsAdmin()) return false;
        CanClaimItems = isCurrentMember;
        HideBackLink = !CurrentUser.IsAdmin()
                       && (await eventRepository.GetForUserAsync(CurrentUser.Id, cancellationToken)).Count == 1;

        MyItems = await wishListRepository.GetItemsAsync(id, CurrentUser.Id, cancellationToken);

        var members = await eventRepository.GetMembersAsync(id, cancellationToken);
        var others = members.Where(m => m.Id != CurrentUser.Id).ToList();
        var itemsByUser = await wishListRepository.GetItemsForOtherUsersAsync(id, others.Select(m => m.Id), CurrentUser.Id, cancellationToken);
        OtherWishLists = others.Select(u => new UserWishList(u, itemsByUser.GetValueOrDefault(u.Id) ?? [])).ToList();
        ClaimedItems = OtherWishLists
            .SelectMany(wl => wl.Items
                .Where(i => i.Claim == ItemClaimState.ClaimedByMe)
                .Select(i => new ClaimedItemView(i, $"{wl.User.FirstName} {wl.User.LastName}".Trim(), wl.User.Id)))
            .ToList();

        var claimedByOwner = ClaimedItems
            .GroupBy(c => c.OwnerUserId)
            .ToDictionary(g => g.Key, g => g.ToList());
        GiftingSummaryCovered = others
            .Where(u => claimedByOwner.ContainsKey(u.Id))
            .Select(u => new GiftingSummaryEntry(
                u,
                claimedByOwner[u.Id].Count(c => !c.Item.IsCustom),
                claimedByOwner[u.Id].Count(c => c.Item.IsCustom)))
            .OrderBy(e => e.User.FirstName)
            .ThenBy(e => e.User.LastName)
            .ToList();
        GiftingSummaryUnclaimedMembers = others
            .Where(u => !claimedByOwner.ContainsKey(u.Id))
            .OrderBy(u => u.FirstName)
            .ThenBy(u => u.LastName)
            .ToList();

        if (ActiveView == ClaimedView)
        {
            ShowingClaimedItems = true;
            CurrentViewLabel = "My Claimed Items";
            ActiveViewUserId = CurrentUser.Id;
        }
        else if (int.TryParse(ActiveView, out var requestedUserId)
                 && requestedUserId != CurrentUser.Id
                 && others.Any(m => m.Id == requestedUserId))
        {
            ActiveViewUserId = requestedUserId;
            SelectedOtherList = OtherWishLists.First(w => w.User.Id == requestedUserId);
            var owner = SelectedOtherList.User;
            var ownerInitial = owner.LastName.Length == 0 ? "" : owner.LastName[0].ToString();
            CurrentViewLabel = $"{owner.FirstName} {ownerInitial}'s List".Trim();
        }
        else
        {
            ActiveViewUserId = CurrentUser.Id;
        }

        AddItemOwnerUserId = SelectedOtherList?.User.Id ?? CurrentUser.Id;
        AddItemOwnerName = SelectedOtherList is null
            ? "your list"
            : $"{SelectedOtherList.User.FirstName} {SelectedOtherList.User.LastName}".Trim();
        CanAddItems = !ShowingClaimedItems
                      && (SelectedOtherList is null ? isCurrentMember : CurrentUser.IsAdmin());

        if (ShowingClaimedItems)
        {
            TotalItems = ClaimedItems.Count;
            CanShowClaimCounts = false;
        }
        else if (SelectedOtherList is not null)
        {
            TotalItems = SelectedOtherList.Items.Count;
            ClaimedCount = SelectedOtherList.Items.Count(i => i.Claim != ItemClaimState.None);
            CanShowClaimCounts = true;
        }
        else
        {
            TotalItems = MyItems.Count;
            CanShowClaimCounts = false;
        }
        return true;
    }

    public record UserWishList(User User, List<WishListItemForViewer> Items);

    public record ClaimedItemView(WishListItemForViewer Item, string CreatedBy, int OwnerUserId);

    public record GiftingSummaryEntry(User User, int FromListCount, int OffListCount)
    {
        public int TotalCount => FromListCount + OffListCount;
    }

    public record WishListItemCardModel(
        int ItemId,
        string Title,
        string? Description,
        string? ProductUrl,
        int EventId,
        bool CanEdit,
        int OwnerUserId,
        bool CanClaim,
        bool CanUnclaim,
        ItemClaimState Claim,
        string? CreatedBy,
        string? ActiveView,
        string? ClaimedByName = null,
        bool IsCustom = false,
        string? CustomCreatedByName = null,
        bool CanDeleteCustom = false,
        bool IsPurchased = false,
        bool CanTogglePurchased = false);

    public WishListItemCardModel BuildCardModel(WishListItemForViewer item, int ownerUserId, string? createdBy, bool canClaim, bool canUnclaim)
    {
        var isAdmin = CurrentUser?.IsAdmin() == true;
        var isCreator = item.CustomCreatedByUserId == CurrentUser?.Id;
        var canEdit = item.IsCustom ? (isCreator || isAdmin) : isAdmin;
        var canDeleteCustom = item.IsCustom && (isCreator || isAdmin);
        if (item.IsCustom)
        {
            canClaim = false;
            canUnclaim = false;
        }

        return new WishListItemCardModel(
            item.Id,
            item.Title,
            item.Description,
            item.ProductUrl,
            Event!.Id,
            canEdit,
            ownerUserId,
            canClaim,
            canUnclaim,
            item.Claim,
            createdBy,
            ActiveView,
            item.ClaimedByName,
            item.IsCustom,
            item.CustomCreatedByName,
            canDeleteCustom,
            item.IsPurchased,
            item.Claim == ItemClaimState.ClaimedByMe && CanClaimItems);
    }

    public class NewItemInput
    {
        [Required, StringLength(200)]
        public string Title { get; set; } = string.Empty;
        [StringLength(1000)]
        public string? Description { get; set; }
        [StringLength(1000), Url]
        public string? ProductUrl { get; set; }
    }
}
