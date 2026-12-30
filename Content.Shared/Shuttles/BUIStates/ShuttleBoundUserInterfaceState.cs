using Content.Shared._Mono.FireControl; // Mono
using Content.Shared._Mono.Sensors;
using Content.Shared.Shuttles.UI.MapObjects;
using Content.Shared._WH40K.SectorMap.BUI;
using Robust.Shared.Serialization;

namespace Content.Shared.Shuttles.BUIStates;

[Serializable, NetSerializable]
public sealed class ShuttleBoundUserInterfaceState : BoundUserInterfaceState
{
    public NavInterfaceState NavState;
    public ShuttleMapInterfaceState MapState;
    public bool AutoDockEnabled;
    public GunneryWeaponsState? Gunnery;
    public KoronusSectorInterfaceState SectorState;
    public KoronusPlanetaryInterfaceState PlanetaryState;
    public SensorsBuiState? Sensors => NavState.Sensors;

    public ShuttleBoundUserInterfaceState(
        NavInterfaceState navState,
        ShuttleMapInterfaceState mapState,
        bool autoDockEnabled,
        KoronusSectorInterfaceState sectorState,
        KoronusPlanetaryInterfaceState planetaryState,
        GunneryWeaponsState? gunnery = null)
    {
        NavState = navState;
        MapState = mapState;
        AutoDockEnabled = autoDockEnabled;
        SectorState = sectorState;
        PlanetaryState = planetaryState;
        Gunnery = gunnery;
    }
}
