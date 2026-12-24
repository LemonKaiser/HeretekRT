using Content.Server._WH40K.Dialogue.Components;
using Content.Server._WH40K.Npcs;
using Content.Server.Chat.Systems;
using Content.Server.NPC.HTN;
using Content.Shared._Forge.Barks;
using Content.Shared._WH40K.Npcs;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.NPC;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Forge.Barks;

/// <summary>
///     Sends a selected bark to clients when an entity speaks.
/// </summary>
public sealed partial class BarkSystem : EntitySystem
{
    private static readonly ProtoId<BarkPrototype> DefaultNpcVoice = "BarksAceAttorneyTalk4";

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;

    private bool _enabled;

    public override void Initialize()
    {
        _cfg.OnValueChanged(CCVars.BarksEnabled, enabled => _enabled = enabled, true);

        SubscribeLocalEvent<SpeechSynthesisComponent, EntitySpokeEvent>(OnEntitySpoke);
        SubscribeNetworkEvent<RequestPreviewBarkEvent>(OnRequestPreviewBark);
    }

    private void OnEntitySpoke(EntityUid uid, SpeechSynthesisComponent component, EntitySpokeEvent args)
    {
        if (!_enabled ||
            IsNpcSpeaker(uid) ||
            component.VoicePrototypeId is not { } voice ||
            !_prototype.TryIndex(voice, out var bark) ||
            bark.SoundFiles.Count == 0)
        {
            return;
        }

        var barks = ExpressiveBarkPlanner.CreatePlan(
            args.Message,
            component.PlaybackSpeed,
            component.Pitch,
            component.Expression,
            bark.SoundFiles.Count,
            _random.Next());

        if (barks.Length == 0)
            return;

        var barkEvent = new PlayBarkEvent(
            bark.SoundFiles.ToArray(),
            GetNetEntity(uid),
            barks,
            args.IsWhisper,
            component.PlaybackSpeed);

        RaiseNetworkEvent(barkEvent, Filter.Pvs(uid));
    }

    internal SpeechBubbleBarkProfile? GetSpeechBubbleVoice(ChatChannel channel, EntityUid speaker)
    {
        if (channel is not (ChatChannel.Local or ChatChannel.Whisper) || !IsNpcSpeaker(speaker))
            return null;

        if (TryComp<SpeechSynthesisComponent>(speaker, out var speech) && speech.VoicePrototypeId is { } voice)
            return new SpeechBubbleBarkProfile(voice, speech.PlaybackSpeed, speech.Pitch, speech.Expression);

        return new SpeechBubbleBarkProfile(DefaultNpcVoice);
    }

    private bool IsNpcSpeaker(EntityUid uid)
        => !HasComp<ActorComponent>(uid) && (HasComp<DialogueInteractableComponent>(uid) ||
            HasComp<Wh40kNpcIdentityComponent>(uid) || HasComp<Wh40kNpcProtectionComponent>(uid) ||
            HasComp<Wh40kAmbientNpcComponent>(uid) || HasComp<ActiveNPCComponent>(uid) ||
            HasComp<HTNComponent>(uid));

    private void OnRequestPreviewBark(RequestPreviewBarkEvent ev, EntitySessionEventArgs args)
    {
        if (!_enabled ||
            !_prototype.TryIndex<BarkPrototype>(ev.BarkVoiceId, out var bark) ||
            !bark.RoundStart ||
            bark.SoundFiles.Count == 0)
        {
            return;
        }

        RaiseNetworkEvent(new PlayBarkPreviewEvent(_random.Pick(bark.SoundFiles)), args.SenderSession);
    }
}
