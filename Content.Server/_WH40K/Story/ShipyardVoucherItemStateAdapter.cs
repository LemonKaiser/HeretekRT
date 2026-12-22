using System.Globalization;
using Content.Server._NF.Shipyard.Components;
using Content.Server._WH40K.PersistentInventory.Serialization;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Persists remaining redemptions and account ownership on personal story shipyard vouchers.
/// </summary>
public sealed class ShipyardVoucherItemStateAdapter : IItemStateAdapter
{
    private const string RedemptionsKey = "redemptions";
    private const string OwnerKey = "owner";

    private readonly IEntityManager _entityManager;

    public ShipyardVoucherItemStateAdapter(IEntityManager entityManager)
    {
        _entityManager = entityManager;
    }

    public string ComponentId => "ShipyardVoucher";

    public bool Handles(IComponent component) => component is ShipyardVoucherComponent;

    public bool TryCapture(
        EntityUid uid,
        IComponent component,
        out PersistentInventoryComponentState state,
        out string? error)
    {
        state = default!;
        error = null;
        if (component is not ShipyardVoucherComponent voucher)
        {
            error = "Unexpected component type for ShipyardVoucher adapter.";
            return false;
        }

        var fields = new Dictionary<string, string>
        {
            [RedemptionsKey] = voucher.RedemptionsLeft.ToString(CultureInfo.InvariantCulture),
        };
        if (voucher.OwnerUserId is { } owner)
            fields[OwnerKey] = owner.ToString("D");

        state = new PersistentInventoryComponentState(ComponentId, fields);
        return true;
    }

    public bool TryRestore(
        EntityUid uid,
        PersistentInventoryComponentState state,
        out string? error)
    {
        error = null;
        if (!_entityManager.TryGetComponent<ShipyardVoucherComponent>(uid, out var voucher))
            voucher = _entityManager.AddComponent<ShipyardVoucherComponent>(uid);

        if (state.Fields.TryGetValue(RedemptionsKey, out var redemptionsRaw)
            && uint.TryParse(redemptionsRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var redemptions))
        {
            voucher.RedemptionsLeft = redemptions;
        }

        if (state.Fields.TryGetValue(OwnerKey, out var ownerRaw)
            && Guid.TryParse(ownerRaw, out var owner))
        {
            voucher.OwnerUserId = owner;
        }

        return true;
    }
}
