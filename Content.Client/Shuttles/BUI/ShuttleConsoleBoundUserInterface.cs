using Content.Client.Shuttles.UI;
using Content.Shared._Mono.Drill; // Mono
using Content.Shared._Mono.Sensors;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Events;
using Content.Shared._WH40K.SectorMap.Events;
using Content.Shared._WH40K.ShipAccess;
using Content.Shared._WH40K.ShipFuel;
using Content.Shared._WH40K.ShipPa;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Log;
using Robust.Shared.Map;

// Mono
using Content.Shared._Mono.Shuttles;

namespace Content.Client.Shuttles.BUI;

[UsedImplicitly]
public sealed partial class ShuttleConsoleBoundUserInterface : BoundUserInterface // Frontier: added partial
{
    [ViewVariables]
    private ShuttleConsoleWindow? _window;

    public ShuttleConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<ShuttleConsoleWindow>();

        _window.RequestFTL += OnFTLRequest;
        _window.RequestBeaconFTL += OnFTLBeaconRequest;
        _window.RequestAutopilot += OnAutopilotRequest; // Mono
        _window.RequestAutopilotGrid += OnAutopilotGridRequest;
        _window.RequestAutoDock += OnAutoDockRequest;
        _window.RequestSectorJump += OnSectorJumpRequest;
        _window.RequestPlanetaryLanding += OnPlanetaryLandingRequest;
        _window.RequestPlanetaryLaunch += OnPlanetaryLaunchRequest;
        _window.DockRequest += OnDockRequest;
        _window.UndockRequest += OnUndockRequest;
        _window.UndockAllRequest += OnUndockAllRequest;
        _window.ToggleFTLLockRequest += OnToggleFTLLockRequest;
        _window.ToggleAutoDockRequest += OnToggleAutoDockRequest;

        // Mono
        _window.GunneryMessage += msg => SendMessage(msg);
        _window.Sensors.OnEmcon += msg => SendMessage(msg);
        _window.Sensors.OnArc += msg => SendMessage(msg);
        _window.Sensors.OnDatalink += msg => SendMessage(msg);
        _window.Sensors.OnContactLock += target => SendMessage(new SensorsSetLockMessage { Target = target });

        _window.VoxPanel.CodeRequested += code => SendMessage(new Wh40kShipAlertCodeRequestMessage(code));
        _window.VoxPanel.GeneralQuartersRequested += active => SendMessage(new Wh40kShipGeneralQuartersRequestMessage(active));
        _window.VoxPanel.DistressRequested += active => SendMessage(new Wh40kShipDistressRequestMessage(active));
        _window.VoxPanel.AnnounceRequested += text => SendMessage(new Wh40kShipPaAnnounceRequestMessage(text));
        _window.VoxPanel.VolumeRequested += volume => SendMessage(new Wh40kShipPaVolumeRequestMessage(volume));
        _window.VoxAccessPanel.AccessMessage += SendMessage;

        NfOpen(); // Frontier

        _window.EnableSurvey(msg => SendMessage(msg)); // Mono
    }


    private void OnToggleFTLLockRequest(List<NetEntity> dockEntities, bool enabled)
    {
        IoCManager.Resolve<ILogManager>().GetSawmill("shuttle").Debug($"ShuttleConsoleBUI: Sending FTL lock request with enabled={enabled}, entities={string.Join(", ", dockEntities)}");
        SendMessage(new ToggleFTLLockRequestMessage(dockEntities, enabled));
    }

    private void OnUndockAllRequest(List<NetEntity> dockEntities)
    {
        SendMessage(new UndockAllRequestMessage(dockEntities));
    }

    private void OnUndockRequest(NetEntity entity)
    {
        SendMessage(new UndockRequestMessage()
        {
            DockEntity = entity,
        });
    }

    private void OnDockRequest(NetEntity entity, NetEntity target)
    {
        SendMessage(new DockRequestMessage()
        {
            DockEntity = entity,
            TargetDockEntity = target,
        });
    }

    private void OnFTLBeaconRequest(NetEntity ent, Angle angle)
    {
        SendMessage(new ShuttleConsoleFTLBeaconMessage()
        {
            Beacon = ent,
            Angle = angle,
        });
    }

    private void OnFTLRequest(MapCoordinates obj, Angle angle)
    {
        SendMessage(new ShuttleConsoleFTLPositionMessage()
        {
            Coordinates = obj,
            Angle = angle,
        });
    }

    private void OnToggleAutoDockRequest(bool enabled)
    {
        SendMessage(new ToggleAutoDockRequestMessage(enabled));
    }

    private void OnAutoDockRequest()
    {
        SendMessage(new ShuttleConsoleAutoDockRequestMessage());
    }

    private void OnSectorJumpRequest(string targetSystemId)
    {
        SendMessage(new KoronusSectorJumpMessage(targetSystemId));
    }

    private void OnPlanetaryLandingRequest(string bodyId, string? siteId)
    {
        SendMessage(new ShuttleConsolePlanetaryLandingRequestMessage(bodyId, siteId));
    }

    private void OnPlanetaryLaunchRequest()
    {
        SendMessage(new ShuttleConsolePlanetaryLaunchRequestMessage());
    }

    // Mono
    private void OnAutopilotRequest(MapCoordinates obj, Angle angle)
    {
        SendMessage(new ShuttleConsoleAutopilotPositionMessage()
        {
            Coordinates = obj,
            Angle = angle,
        });
    }

    private void OnAutopilotGridRequest(NetEntity targetGrid)
    {
        SendMessage(new ShuttleConsoleAutopilotGridMessage
        {
            TargetGrid = targetGrid,
        });
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is not ShuttleBoundUserInterfaceState cState)
            return;

        _window?.UpdateState(Owner, cState);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is SurveyUpdate survey)
            _window?.ShowSurvey(survey);
        else if (message is Wh40kShipAccessSnapshot snapshot)
            _window?.VoxAccessPanel.UpdateAccess(snapshot);
        else if (message is Wh40kShipFuelMessage fuel)
            _window?.SetFuelReading(fuel.Reading);
    }
}
