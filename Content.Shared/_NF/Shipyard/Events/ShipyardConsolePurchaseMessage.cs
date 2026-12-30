using Robust.Shared.Serialization;

namespace Content.Shared._NF.Shipyard.Events;

/// <summary>
///     Purchase a Vessel from the console
/// </summary>
[Serializable, NetSerializable]
public sealed class ShipyardConsolePurchaseMessage : BoundUserInterfaceMessage
{
    public string Vessel; //vessel prototype ID
    public int Price;

    public NetEntity? PreferredDock; // Mono

    public ShipyardConsolePurchaseMessage(string vessel, int price)
    {
        Vessel = vessel;
        Price = price;
    }
}
