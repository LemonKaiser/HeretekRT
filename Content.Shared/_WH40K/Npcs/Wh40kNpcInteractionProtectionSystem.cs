using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Pulling.Events;
using Content.Shared.Strip.Components;
using Content.Shared.Verbs;
using Content.Shared.Cuffs.Components;
using Content.Shared.Ensnaring;
using Content.Shared.Hands.Components;
using Content.Shared.Implants;
using Content.Shared.Interaction;

namespace Content.Shared._WH40K.Npcs;

/// <summary>Block unwanted interactions with authored NPCs on both the server and client.</summary>
public sealed class Wh40kNpcInteractionProtectionSystem : EntitySystem
{
    public override void Initialize()
    {
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, InteractHandEvent>(OnInteractHand,
            before: [typeof(InteractionPopupSystem)]);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, ActivateInWorldEvent>(OnActivate,
            before: [typeof(InteractionPopupSystem)]);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, BeingPulledAttemptEvent>(OnPull);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, BuckleAttemptEvent>(OnBuckle);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, UnbuckleAttemptEvent>(OnUnbuckle);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, StripAttemptEvent>(OnStrip);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, SurgeryAttemptEvent>(OnSurgery);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, AddImplantAttemptEvent>(OnAddImplant);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, DrawImplantAttemptEvent>(OnDrawImplant);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, EnsnareAttemptEvent>(OnEnsnare);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, GetVerbsEvent<InteractionVerb>>(OnNpcVerbs,
            after: [typeof(SharedBuckleSystem)]);
        // Native uncuff attempts are directed at the user, not broadcast or raised on the target.
        // Starting the native uncuff do-after requires hands, including non-human users.
        SubscribeLocalEvent<HandsComponent, UncuffAttemptEvent>(OnUncuff);
    }

    // Dialogue runs first on the server; consume the fallback on both sides to prevent predicted hugs.
    private void OnInteractHand(EntityUid uid, Wh40kNpcProtectionComponent comp, InteractHandEvent args)
        => args.Handled = true;

    private void OnActivate(EntityUid uid, Wh40kNpcProtectionComponent comp, ActivateInWorldEvent args)
    {
        if (args.Complex)
            args.Handled = true;
    }

    private void OnPull(EntityUid uid, Wh40kNpcProtectionComponent comp, BeingPulledAttemptEvent args)
        // Native CanPull also gates the pull verb, before creating predicted joints, hand items or HUD alerts.
        => args.Cancel();

    private void OnBuckle(EntityUid uid, Wh40kNpcProtectionComponent comp, ref BuckleAttemptEvent args)
    {
        // Authored NPC scene seating uses the native no-user buckle path.
        if (args.User != null)
            args.Cancelled = true;
    }

    private void OnUnbuckle(EntityUid uid, Wh40kNpcProtectionComponent comp, ref UnbuckleAttemptEvent args)
    {
        // Furniture deletion and protected home recovery use the native no-user cleanup path.
        if (args.User != null) args.Cancelled = true;
    }

    private void OnStrip(EntityUid uid, Wh40kNpcProtectionComponent comp, StripAttemptEvent args)
        => args.Cancel();

    private void OnSurgery(EntityUid uid, Wh40kNpcProtectionComponent comp, ref SurgeryAttemptEvent args)
        => args.Cancelled = true;

    private void OnAddImplant(EntityUid uid, Wh40kNpcProtectionComponent comp, AddImplantAttemptEvent args)
        => args.Cancel();

    private void OnDrawImplant(EntityUid uid, Wh40kNpcProtectionComponent comp, DrawImplantAttemptEvent args)
        => args.Cancel();

    private void OnEnsnare(EntityUid uid, Wh40kNpcProtectionComponent comp, ref EnsnareAttemptEvent args)
        => args.Cancelled = true;

    private void OnNpcVerbs(EntityUid uid, Wh40kNpcProtectionComponent comp, GetVerbsEvent<InteractionVerb> args)
        => args.Verbs.RemoveWhere(verb => verb.Text == Loc.GetString("verb-categories-unbuckle"));

    private void OnUncuff(EntityUid uid, HandsComponent comp, ref UncuffAttemptEvent args)
    {
        if (HasComp<Wh40kNpcProtectionComponent>(args.Target))
            args.Cancelled = true;
    }

}
