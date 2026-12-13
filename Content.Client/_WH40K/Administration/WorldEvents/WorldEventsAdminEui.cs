using Content.Client.Eui;
using Content.Shared._WH40K.Administration.WorldEvents;
using Content.Shared.Eui;
using JetBrains.Annotations;

namespace Content.Client._WH40K.Administration.WorldEvents;

[UsedImplicitly]
public sealed class WorldEventsAdminEui : BaseEui
{
    private readonly WorldEventsAdminWindow _window = new();

    public WorldEventsAdminEui()
    {
        _window.OnClose += OnWindowClose;
        _window.ActionRequested += request => SendMessage(request);
    }

    public override void Opened() => _window.OpenCentered();
    public override void Closed()
    {
        _window.OnClose -= OnWindowClose;
        _window.Close();
    }

    private void OnWindowClose() => SendMessage(new CloseEuiMessage());

    public override void HandleState(EuiStateBase state)
    {
        if (state is WorldEventsAdminEuiState events)
            _window.Apply(events);
    }
}
