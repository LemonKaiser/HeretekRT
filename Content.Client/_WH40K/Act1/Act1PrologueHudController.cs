using Content.Client.Audio;
using Content.Client.Gameplay;
using Content.Client.UserInterface.Screens;
using Content.Shared._WH40K.Act1;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._WH40K.Act1;

/// <summary>
/// Keeps the entire HUD out of a prologue participant's view. Escape remains handled by the normal UI because this
/// controller neither captures input nor opens a modal control.
/// </summary>
public sealed partial class Act1PrologueHudController : UIController, IOnStateEntered<GameplayState>, IOnStateExited<GameplayState>
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private ISharedPlayerManager _players = default!;
    [UISystemDependency] private readonly ContentAudioSystem _contentAudio = default!;

    private bool _wasActive;

    public void OnStateEntered(GameplayState state)
    {
        _wasActive = false;
    }

    public void OnStateExited(GameplayState state)
    {
        RestoreHud();
        _wasActive = false;
    }

    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        Act1PrologueComponent? prologue = null;
        var hasPrologue = _players.LocalEntity is { } player &&
                          _entities.TryGetComponent(player, out prologue);
        if (hasPrologue)
        {
            var keepChat = prologue!.Phase == Act1ProloguePhase.CryoAwakening;
            HideHud(keepChat);
            if (!_wasActive)
                _contentAudio.DisableAmbientMusic();
        }
        else if (_wasActive)
        {
            RestoreHud();
        }

        _wasActive = hasPrologue;
    }

    private void HideHud(bool keepChatVisible)
    {
        if (UIManager.ActiveScreen is InGameScreen screen)
            screen.SetHudVisibleFully(false, keepChatVisible);
    }

    private void RestoreHud()
    {
        if (UIManager.ActiveScreen is InGameScreen screen)
            screen.SetHudVisibleFully(true);
    }
}
