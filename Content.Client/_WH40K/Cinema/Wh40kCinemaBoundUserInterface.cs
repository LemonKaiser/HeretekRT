using Content.Shared._WH40K.Cinema;
using Robust.Client.GameObjects;

namespace Content.Client._WH40K.Cinema;

public sealed class Wh40kCinemaBoundUserInterface(EntityUid owner, Enum key) : BoundUserInterface(owner, key)
{
    private Wh40kCinemaWindow? _window;
    private Wh40kCinemaUiState? _state;

    protected override void Open()
    {
        base.Open();

        _window = new Wh40kCinemaWindow(Owner);
        _window.OnControl += request => SendMessage(request);
        _window.OnClose += Close;
        if (_state != null)
            _window.UpdateState(_state);
        _window.OpenForViewport();

        EntMan.System<Wh40kCinemaSystem>().OpenPreview(Owner);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is not Wh40kCinemaUiState cinema)
            return;

        _state = cinema;
        _window?.UpdateState(cinema);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is Wh40kCinemaControlResult result)
            _window?.ShowResult(result);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing || _window == null)
            return;

        EntMan.System<Wh40kCinemaSystem>().ClosePreview(Owner);
        _window.OnClose -= Close;
        _window.Close();
        _window = null;
    }
}
