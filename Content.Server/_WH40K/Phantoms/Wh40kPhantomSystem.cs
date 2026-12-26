using System.Linq;
using Content.Shared._WH40K.Phantoms;
using Content.Shared.Eye;
using Content.Shared.GameTicking;
using Content.Shared.Storage;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Server.Player;
using Robust.Shared;
using Robust.Shared.Audio.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Phantoms;

/// <summary>
/// Private scene and quest replication. Visibility masks propagate down the transform tree,
/// but PVS force-send only propagates up. Keep the two in sync, including short-lived children
/// created between distance checks. Never replace the audio system's own prediction or recipient filters.
/// </summary>
public sealed partial class Wh40kPhantomSystem : EntitySystem
{
    [Dependency] private VisibilitySystem _visibility = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const ushort Layer = (ushort) VisibilityFlags.QuestPrivate;
    // A branch shares one viewer set. Only replace it when membership changes.
    private readonly Dictionary<EntityUid, HashSet<ICommonSession>> _sent = new();
    private readonly HashSet<ICommonSession> _eligible = new();
    private readonly HashSet<EntityUid> _finishingAudio = new();
    private readonly List<EntityUid> _emptySent = new();
    private TimeSpan _nextRefresh;

    public bool Enabled => _configuration.GetCVar(CVars.NetPVS);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<EntParentChangedMessage>(OnParentChanged, after: [typeof(VisibilitySystem)]);
        SubscribeLocalEvent<Wh40kPhantomComponent, EntGotInsertedIntoContainerMessage>(OnContainerChanged);
        SubscribeLocalEvent<Wh40kPhantomComponent, EntGotRemovedFromContainerMessage>(OnContainerChanged);
        SubscribeLocalEvent<EntityTerminatingEvent>(OnTerminating);
        SubscribeLocalEvent<PlayerAttachedEvent>(OnAttached);
        SubscribeLocalEvent<PlayerDetachedEvent>(OnDetached);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => Clear());
        Subs.CVar(_configuration, CVars.NetPVS, enabled =>
        {
            if (!enabled)
                Clear();
        });
    }

    public override void Shutdown()
    {
        Clear();
        base.Shutdown();
    }

    public void Register(EntityUid uid, NetUserId owner, float? ownerRange = null,
        bool allowBystanders = false, EntityUid? replaces = null)
    {
        var root = EnsureComp<Wh40kPhantomComponent>(uid);
        root.User = owner;
        root.OwnerRange = ownerRange;
        root.AllowBystanders = allowBystanders;
        root.Suspended = false;
        _visibility.AddLayer(uid, Layer);
        if (replaces is { } original && !TerminatingOrDeleted(original))
        {
            var replacement = EnsureComp<Wh40kPhantomReplacementComponent>(uid);
            replacement.Original = GetNetEntity(original);
            Dirty(uid, replacement);
        }
        else
        {
            RemComp<Wh40kPhantomReplacementComponent>(uid);
        }
        Refresh(uid, root, force: true);
    }

    public void Suspend(EntityUid uid)
    {
        if (!TryComp<Wh40kPhantomComponent>(uid, out var root))
            return;

        root.Suspended = true;
        ApplyBranch(uid, null, null);
    }

    public void Resume(EntityUid uid)
    {
        if (!TryComp<Wh40kPhantomComponent>(uid, out var root) || !root.Suspended || TerminatingOrDeleted(uid))
            return;

        root.Suspended = false;
        Refresh(uid, root);
    }

    public void Refresh(EntityUid uid)
    {
        if (TryComp<Wh40kPhantomComponent>(uid, out var root) && !TerminatingOrDeleted(uid))
            Refresh(uid, root);
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _nextRefresh || !Enabled)
            return;

        _nextRefresh = _timing.CurTime + TimeSpan.FromSeconds(0.5);
        var query = EntityQueryEnumerator<Wh40kPhantomComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var root, out var transform))
        {
            if (root.Suspended || IsPrivate(transform.ParentUid))
                continue;

            Refresh(uid, root);
        }
    }

    public bool IsPrivate(EntityUid uid) =>
        uid.IsValid() && TryComp(uid, out MetaDataComponent? meta) && (meta.VisibilityMask & Layer) != 0;

    public bool IsVisibleTo(EntityUid uid, ICommonSession session) =>
        _sent.TryGetValue(uid, out var viewers) && viewers.Contains(session);

    /// <summary>
    /// Intersect network-only effects with the same audience as attached entities.
    /// A hidden source has an empty audience, even for an explicitly addressed effect.
    /// </summary>
    public void RestrictEffect(EntityUid source, Filter recipients)
    {
        if (IsPrivate(source))
            recipients.RemoveWhere(session => !IsVisibleTo(source, session));
    }

    private void Refresh(EntityUid uid, Wh40kPhantomComponent root, bool force = false)
    {
        if (!Enabled || root.Suspended || !_players.TryGetSessionById(root.User, out var owner) ||
            owner.AttachedEntity is not { } body || TerminatingOrDeleted(body))
        {
            ApplyBranch(uid, null, null, force);
            return;
        }

        var transform = Transform(uid);
        if (IsPrivate(transform.ParentUid))
        {
            ApplyBranch(uid, _sent.GetValueOrDefault(transform.ParentUid), owner, force);
            return;
        }

        _eligible.Clear();
        var position = _transform.GetMapCoordinates(uid, transform);
        if (position.MapId != MapId.Nullspace)
        {
            if (root.OwnerRange is not { } range || position.InRange(_transform.GetMapCoordinates(body), range))
                _eligible.Add(owner);

            if (root.AllowBystanders && IsExposed(uid, body))
            {
                var ev = new Wh40kPhantomBystandersEvent(uid, owner, MathF.Max(16f, root.OwnerRange ?? 0f), _eligible);
                RaiseLocalEvent(ref ev);
            }
        }

        if (!force && _sent.TryGetValue(uid, out var previous) && previous.SetEquals(_eligible))
            return;

        ApplyBranch(uid, _eligible.Count == 0 ? null : new HashSet<ICommonSession>(_eligible), owner, force);
    }

    private bool IsExposed(EntityUid uid, EntityUid owner)
    {
        if (!_containers.TryGetContainingContainer((uid, null, null), out var container))
            return !_containers.IsEntityInContainer(uid);

        var id = container.ID;
        return container.Owner == owner && !id.StartsWith("pocket", StringComparison.Ordinal);
    }

    private void OnParentChanged(ref EntParentChangedMessage ev)
    {
        if (_finishingAudio.Contains(ev.Entity) || TerminatingOrDeleted(ev.Entity))
            return;

        var parent = ev.Transform.ParentUid;
        if (TryComp<Wh40kPhantomComponent>(ev.Entity, out var root))
            Refresh(ev.Entity, root, force: true);
        else if (_sent.TryGetValue(parent, out var viewers) || _sent.ContainsKey(ev.Entity))
            ApplyBranch(ev.Entity, viewers, viewers == null ? null : TryGetOwnerSession(parent), force: true);
    }

    private void OnContainerChanged(EntityUid uid, Wh40kPhantomComponent root, ContainerModifiedMessage ev)
    {
        // A hand-to-pocket transfer can keep the same transform parent.
        if (!TerminatingOrDeleted(uid))
            Refresh(uid, root);
    }

    private ICommonSession? TryGetOwnerSession(EntityUid uid)
    {
        var current = uid;
        while (current.IsValid())
        {
            if (TryComp<Wh40kPhantomComponent>(current, out var root))
                return _players.TryGetSessionById(root.User, out var session) ? session : null;
            if (!TryComp(current, out TransformComponent? xform))
                break;
            current = xform.ParentUid;
        }

        return null;
    }

    private HashSet<ICommonSession>? NarrowToOwner(EntityUid uid, HashSet<ICommonSession> viewers, ICommonSession? owner)
    {
        if (owner == null || !viewers.Contains(owner))
            return null;

        if (_sent.TryGetValue(uid, out var previous) && previous.Count == 1 && previous.Contains(owner))
            return previous;

        return [owner];
    }

    private void ApplyBranch(EntityUid uid, HashSet<ICommonSession>? viewers, ICommonSession? owner, bool force = false)
    {
        if (TerminatingOrDeleted(uid) || HasComp<ActorComponent>(uid))
            return;

        var transform = Transform(uid);
        var parentPrivate = IsPrivate(transform.ParentUid);
        if (TryComp<Wh40kPhantomComponent>(uid, out var root))
        {
            owner = _players.TryGetSessionById(root.User, out var rootOwner) ? rootOwner : null;
            if (root.Suspended)
                viewers = null;
            else if (viewers != null && parentPrivate && !root.AllowBystanders)
                viewers = NarrowToOwner(uid, viewers, owner);
        }

        // Items stored inside a private bag/kit stay private to the owner, while uncontained
        // children such as attached audio keep the container's audience.
        if (viewers != null && parentPrivate &&
            HasComp<StorageComponent>(transform.ParentUid) &&
            _containers.IsEntityInContainer(uid))
        {
            owner ??= TryGetOwnerSession(transform.ParentUid);
            viewers = NarrowToOwner(uid, viewers, owner);
        }

        var previous = _sent.GetValueOrDefault(uid);
        if (!force && ReferenceEquals(previous, viewers))
            return;

        if (previous != null)
        {
            foreach (var session in previous)
            {
                if (viewers == null || !viewers.Contains(session))
                    _pvs.RemoveForceSend(uid, session);
            }
        }

        if (viewers == null)
            _sent.Remove(uid);
        else
        {
            _sent[uid] = viewers;
            foreach (var session in viewers)
            {
                if (previous == null || !previous.Contains(session))
                    _pvs.AddForceSend(uid, session);
            }
        }

        var children = transform.ChildEnumerator;
        while (children.MoveNext(out var child))
            ApplyBranch(child, viewers, owner, force);
    }

    private void OnTerminating(ref EntityTerminatingEvent ev)
    {
        var uid = ev.Entity.Owner;
        _finishingAudio.Remove(uid);
        if (!_sent.Remove(uid, out var viewers))
            return;

        foreach (var session in viewers)
            _pvs.RemoveForceSend(uid, session);

        // Keep one-shots at their last world position when the source is consumed in the same tick.
        // Loops have no timed despawn and must die with the source.
        var transform = Transform(uid);
        if (!Enabled || transform.MapUid is not { } map || TerminatingOrDeleted(map) ||
            transform.GridUid is { } grid && TerminatingOrDeleted(grid))
            return;

        List<EntityUid>? sounds = null;
        var children = transform.ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (HasComp<AudioComponent>(child) && HasComp<TimedDespawnComponent>(child) && _sent.ContainsKey(child))
                (sounds ??= new()).Add(child);
        }

        if (sounds == null)
            return;

        foreach (var sound in sounds)
        {
            _finishingAudio.Add(sound);
            _visibility.AddLayer(sound, Layer);
            _transform.SetCoordinates(sound, _transform.GetMoverCoordinates(sound));
        }
    }

    private void OnAttached(PlayerAttachedEvent ev)
    {
        if (!Enabled)
            return;

        var query = EntityQueryEnumerator<Wh40kPhantomComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var root, out var transform))
        {
            if (root.User == ev.Player.UserId && !root.Suspended && !IsPrivate(transform.ParentUid))
                Refresh(uid, root);
        }
    }

    private void OnDetached(PlayerDetachedEvent ev)
    {
        var roots = AllEntityQuery<Wh40kPhantomComponent>();
        while (roots.MoveNext(out var uid, out var root))
        {
            if (root.User == ev.Player.UserId)
                ApplyBranch(uid, null, null);
        }

        // Siblings share viewer sets, so remove all PVS entries before changing membership.
        foreach (var (uid, viewers) in _sent)
        {
            if (viewers.Contains(ev.Player))
                _pvs.RemoveForceSend(uid, ev.Player);
        }

        _emptySent.Clear();
        foreach (var (uid, viewers) in _sent)
        {
            viewers.Remove(ev.Player);
            if (viewers.Count == 0)
                _emptySent.Add(uid);
        }

        foreach (var uid in _emptySent)
            _sent.Remove(uid);
        _emptySent.Clear();
    }

    private void Clear()
    {
        foreach (var (uid, viewers) in _sent)
        {
            foreach (var session in viewers)
                _pvs.RemoveForceSend(uid, session);
        }

        _sent.Clear();
        _eligible.Clear();
        foreach (var uid in _finishingAudio.ToArray())
            Del(uid);
        _finishingAudio.Clear();
    }
}
