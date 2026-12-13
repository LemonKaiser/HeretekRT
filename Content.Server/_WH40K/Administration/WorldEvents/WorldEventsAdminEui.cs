using Content.Server.EUI;
using Content.Shared._WH40K.Administration.WorldEvents;
using Content.Shared.Eui;

namespace Content.Server._WH40K.Administration.WorldEvents;

public sealed partial class WorldEventsAdminEui : BaseEui
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private ILogManager _log = default!;

    private WorldEventsAdminSystem System => _entities.System<WorldEventsAdminSystem>();
    private WorldEventsAdminResult _result = new();
    private bool _busy;
    private bool _closed;
    private int _completedRequest;
    private int _lastSentCatalogRevision = -1;
    private string _lastSentCulture = "";

    public WorldEventsAdminEui() => IoCManager.InjectDependencies(this);

    public override void Opened()
    {
        System.RegisterEui(Player, this);
        System.Changed += OnChanged;
        StateDirty();
    }

    public override void Closed()
    {
        _closed = true;
        System.Changed -= OnChanged;
        System.UnregisterEui(Player, this);
    }

    private void OnChanged()
    {
        if (_closed || IsShutDown)
            return;
        if (!System.Authorized(Player))
        {
            Close();
            return;
        }

        StateDirty();
    }

    public override EuiStateBase GetNewState()
    {
        var currentRev = System.CurrentCatalogRevision;
        var currentCulture = System.GetActorCulture(Player);
        var needCatalog = _lastSentCatalogRevision != currentRev || _lastSentCulture != currentCulture;

        var snapshot = System.Snapshot(Player, needCatalog, _completedRequest, _result);
        if (needCatalog && snapshot.Catalog != null)
        {
            _lastSentCatalogRevision = snapshot.CatalogRevision;
            _lastSentCulture = currentCulture;
        }

        return snapshot;
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);
        if (_closed || IsShutDown || msg is not WorldEventsAdminRequest request)
            return;
        if (!System.Authorized(Player))
        {
            Close();
            return;
        }
        if (_busy || request.RequestId <= _completedRequest)
            return;

        _busy = true;
        try
        {
            _result = System.Execute(Player, request);
        }
        catch (Exception ex)
        {
            _log.GetSawmill("world.events.admin").Error($"WorldEvents action {request.Action} by {Player.UserId}: {ex}");
            _result = new WorldEventsAdminResult(Loc.GetString("wh40k-world-events-failed"), Error: true);
        }
        finally
        {
            _busy = false;
            _completedRequest = request.RequestId;
            if (!_closed && !IsShutDown)
                StateDirty();
        }
    }
}
