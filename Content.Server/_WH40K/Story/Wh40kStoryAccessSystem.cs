using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Content.Server._NF.Bank;
using Content.Server._NF.Shipyard.Components;
using Content.Server._WH40K.Progression;
using Content.Server.Access.Systems;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Shared._WH40K.Progression;
using Content.Shared._WH40K.Story;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Robust.Server.Player;
using Robust.Shared.Asynchronous;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Persists story-granted department accesses, completion flags, and one-time starter voucher issuance
/// inside DialoguePersistentMemories under <see cref="Wh40kStoryProgression.GlobalMemoryKey"/>.
/// </summary>
public sealed partial class Wh40kStoryAccessSystem : EntitySystem
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private AccessSystem _access = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private Wh40kExperienceService _experience = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ITaskManager _taskManager = default!;

    private int _mainThreadId;

    private readonly ConcurrentDictionary<NetUserId, DialoguePersistentMemoryData> _cache = new();
    private readonly ConcurrentDictionary<NetUserId, Task<DialoguePersistentMemoryData>> _loads = new();
    private readonly Dictionary<NetUserId, SemaphoreSlim> _writeLocks = new();
    private readonly List<(NetUserId UserId, EntityUid Mob, TimeSpan ApplyAt)> _pendingApplies = new();

    private ISawmill _sawmill = default!;

    public override void Initialize()
    {
        base.Initialize();
        _mainThreadId = Environment.CurrentManagedThreadId;
        _sawmill = Logger.GetSawmill("wh40k.story.access");

        _playerManager.PlayerStatusChanged += OnPlayerStatusChanged;
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    public override void Shutdown()
    {
        _playerManager.PlayerStatusChanged -= OnPlayerStatusChanged;
        base.Shutdown();
    }

    public override void Update(float frameTime)
    {
        if (_pendingApplies.Count == 0)
            return;

        var now = _timing.CurTime;
        for (var i = _pendingApplies.Count - 1; i >= 0; i--)
        {
            var entry = _pendingApplies[i];
            if (now < entry.ApplyAt)
                continue;

            _pendingApplies.RemoveAt(i);
            if (!Deleted(entry.Mob) && Exists(entry.Mob))
                ApplySavedAccessesToMob(entry.UserId, entry.Mob);
        }
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _pendingApplies.Clear();
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus == SessionStatus.Connected)
        {
            _ = EnsureLoadedAsync(e.Session.UserId);
        }
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent ev)
    {
        var userId = ev.Player.UserId;
        var mob = ev.Mob;
        ApplySavedAccessesToMob(userId, mob);
        QueueDelayedApply(userId, mob, 1.5f);
        _ = EnsureAndApplyAsync(userId, mob);
    }

    private void OnPlayerAttached(PlayerAttachedEvent ev)
    {
        var userId = ev.Player.UserId;
        var mob = ev.Entity;
        ApplySavedAccessesToMob(userId, mob);
        QueueDelayedApply(userId, mob, 1.5f);
        _ = EnsureAndApplyAsync(userId, mob);
    }

    private void QueueDelayedApply(NetUserId userId, EntityUid mob, float delaySeconds)
    {
        _pendingApplies.Add((userId, mob, _timing.CurTime + TimeSpan.FromSeconds(delaySeconds)));
    }

    private async Task EnsureAndApplyAsync(NetUserId userId, EntityUid mob)
    {
        await EnsureLoadedAsync(userId);
        if (!Deleted(mob) && Exists(mob))
            ApplySavedAccessesToMob(userId, mob);
    }

    public async Task<DialoguePersistentMemoryData> EnsureLoadedAsync(NetUserId userId)
    {
        if (_cache.TryGetValue(userId, out var existing))
            return existing;

        var task = _loads.GetOrAdd(userId, id => LoadFromDbAsync(id));
        try
        {
            return await task;
        }
        finally
        {
            _loads.TryRemove(userId, out _);
        }
    }

    private async Task<DialoguePersistentMemoryData> LoadFromDbAsync(NetUserId userId)
    {
        try
        {
            var data = await _db.GetDialoguePersistentMemoryAsync(userId, Wh40kStoryProgression.GlobalMemoryKey)
                ?? new DialoguePersistentMemoryData();
            return _cache.GetOrAdd(userId, data);
        }
        catch (Exception ex)
        {
            _sawmill.Error($"Failed to load global story memory for {userId}: {ex}");
            return _cache.GetOrAdd(userId, new DialoguePersistentMemoryData());
        }
    }

    private SemaphoreSlim GetUserLock(NetUserId userId)
    {
        lock (_writeLocks)
        {
            if (!_writeLocks.TryGetValue(userId, out var gate))
            {
                gate = new SemaphoreSlim(1, 1);
                _writeLocks[userId] = gate;
            }
            return gate;
        }
    }

    private async Task SaveSnapshotUnlockedAsync(NetUserId userId, DialoguePersistentMemoryData snapshot)
    {
        try
        {
            await _db.SetDialoguePersistentMemoryAsync(userId, Wh40kStoryProgression.GlobalMemoryKey, snapshot);
        }
        catch (Exception ex)
        {
            _sawmill.Error($"Failed to save global story memory for {userId}: {ex}");
        }
    }

    private static DialoguePersistentMemoryData CloneData(DialoguePersistentMemoryData source)
    {
        return new DialoguePersistentMemoryData
        {
            Flags = new List<string>(source.Flags),
            Counters = new Dictionary<string, int>(source.Counters, StringComparer.Ordinal),
            CompletedDialogues = new List<string>(source.CompletedDialogues),
        };
    }

    public bool HasGlobalFlag(NetUserId userId, string flag)
    {
        return _cache.TryGetValue(userId, out var data)
               && data.Flags.Contains(flag);
    }

    public async Task SetGlobalFlagAsync(NetUserId userId, string flag, bool value = true)
    {
        var gate = GetUserLock(userId);
        await gate.WaitAsync();
        try
        {
            var current = await EnsureLoadedAsync(userId);
            var updated = CloneData(current);
            if (value)
            {
                if (!updated.Flags.Contains(flag))
                    updated.Flags.Add(flag);
            }
            else
            {
                updated.Flags.RemoveAll(existing => string.Equals(existing, flag, StringComparison.Ordinal));
            }

            _cache[userId] = updated;
            await SaveSnapshotUnlockedAsync(userId, updated);
        }
        finally
        {
            gate.Release();
        }
    }

    public void ClearCache(NetUserId userId)
    {
        _cache.TryRemove(userId, out _);
    }

    public async Task ResetGlobalStoryForDebugAsync(NetUserId userId)
    {
        var gate = GetUserLock(userId);
        await gate.WaitAsync();
        try
        {
            var empty = new DialoguePersistentMemoryData();
            _cache[userId] = empty;
            await SaveSnapshotUnlockedAsync(userId, empty);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Persists the requested access levels for the account and immediately applies them to all ID cards
    /// currently worn or held by the mob.
    /// </summary>
    public async Task GrantPersistentAccessesAsync(NetUserId userId, EntityUid? mob, IEnumerable<string> accesses)
    {
        var gate = GetUserLock(userId);
        await gate.WaitAsync();
        try
        {
            var current = await EnsureLoadedAsync(userId);
            var updated = CloneData(current);
            var changed = false;

            foreach (var raw in accesses)
            {
                if (string.IsNullOrWhiteSpace(raw) || !_prototypeManager.HasIndex<AccessLevelPrototype>(raw))
                {
                    _sawmill.Warning($"Ignored unknown persistent access tag '{raw}' for {userId}.");
                    continue;
                }

                var key = Wh40kStoryProgression.AccessFlagPrefix + raw;
                if (!updated.Flags.Contains(key))
                {
                    updated.Flags.Add(key);
                    changed = true;
                }
            }

            _cache[userId] = updated;
            if (changed)
                await SaveSnapshotUnlockedAsync(userId, updated);
        }
        finally
        {
            gate.Release();
        }

        if (mob is { Valid: true } entity)
            await RunOnMainThreadAsync(() => { if (!Deleted(entity)) ApplySavedAccessesToMob(userId, entity); return true; });
    }

    /// <summary>
    /// Adds every persisted story access flag onto every ID card currently worn or held by the player.
    /// </summary>
    public void ApplySavedAccessesToMob(NetUserId userId, EntityUid mob)
    {
        if (Deleted(mob) || !_cache.TryGetValue(userId, out var data))
            return;

        var saved = new List<ProtoId<AccessLevelPrototype>>();
        foreach (var key in data.Flags)
        {
            if (!key.StartsWith(Wh40kStoryProgression.AccessFlagPrefix, StringComparison.Ordinal))
                continue;

            var tag = key[Wh40kStoryProgression.AccessFlagPrefix.Length..];
            if (_prototypeManager.HasIndex<AccessLevelPrototype>(tag))
                saved.Add(new ProtoId<AccessLevelPrototype>(tag));
        }

        if (saved.Count == 0)
            return;

        var cards = new HashSet<EntityUid>();
        CollectIdCards(mob, cards);
        foreach (var card in cards)
        {
            if (!TryComp<AccessComponent>(card, out var accessComp))
                continue;

            var tags = new HashSet<ProtoId<AccessLevelPrototype>>(accessComp.Tags);
            var prevCount = tags.Count;
            tags.UnionWith(saved);
            if (tags.Count != prevCount)
                _access.TrySetTags(card, tags, accessComp);
        }
    }

    private void CollectIdCards(EntityUid mob, HashSet<EntityUid> cards)
    {
        var visited = new HashSet<EntityUid>();
        foreach (var slot in new[] { "id", "pocket1", "pocket2", "belt", "back" })
        {
            if (_inventory.TryGetSlotEntity(mob, slot, out var equipped))
                ScanForIdCards(equipped.Value, cards, visited);
        }

        foreach (var held in _hands.EnumerateHeld(mob))
            ScanForIdCards(held, cards, visited);
    }

    private void ScanForIdCards(EntityUid item, HashSet<EntityUid> cards, HashSet<EntityUid> visited)
    {
        if (Deleted(item) || !visited.Add(item))
            return;

        AddCardOrPda(item, cards);

        if (TryComp<Robust.Shared.Containers.ContainerManagerComponent>(item, out var containers))
        {
            foreach (var container in containers.Containers.Values)
            {
                foreach (var child in container.ContainedEntities)
                    ScanForIdCards(child, cards, visited);
            }
        }
    }

    private void AddCardOrPda(EntityUid item, HashSet<EntityUid> cards)
    {
        if (HasComp<IdCardComponent>(item))
            cards.Add(item);

        if (TryComp<PdaComponent>(item, out var pda)
            && pda.ContainedId is { } contained
            && HasComp<IdCardComponent>(contained))
        {
            cards.Add(contained);
        }
    }

    /// <summary>
    /// Grants the one-time personal Aquila shuttle voucher if it has never been issued to this account.
    /// Lost vouchers are never re-issued.
    /// </summary>
    public async Task<bool> TryGrantStarterShipVoucherAsync(NetUserId userId, EntityUid mob)
    {
        if (Deleted(mob))
            return false;

        var gate = GetUserLock(userId);
        await gate.WaitAsync();
        try
        {
            var current = await EnsureLoadedAsync(userId);
            if (current.Flags.Contains(Wh40kStoryProgression.StoryVoucherGrantedFlag))
                return false;

            var updated = CloneData(current);
            updated.Flags.Add(Wh40kStoryProgression.StoryVoucherGrantedFlag);
            _cache[userId] = updated;
            await SaveSnapshotUnlockedAsync(userId, updated);
        }
        finally
        {
            gate.Release();
        }

        return await RunOnMainThreadAsync(() =>
        {
            if (Deleted(mob))
                return false;

            var voucher = SpawnAttachedTo(Wh40kStoryProgression.StarterShipVoucherPrototype, Transform(mob).Coordinates);
            if (TryComp<ShipyardVoucherComponent>(voucher, out var voucherComp))
                voucherComp.OwnerUserId = userId.UserId;

            _hands.TryPickupAnyHand(mob, voucher, checkActionBlocker: false);
            return true;
        });
    }

    /// <summary>
    /// Executes the speedrun debt-skip ending when the player already cleared their bank debt (>= 0):
    /// grants all 7 persistent accesses, marks story completed, awards 1000 XP, and issues the personal
    /// Aquila shuttle voucher with no starting cash.
    /// </summary>
    public async Task CompleteStorySpeedrunAsync(NetUserId userId, EntityUid mob)
    {
        if (Deleted(mob) || !_bank.TryGetBalance(mob, out var balance) || balance < 0)
            return;

        await GrantPersistentAccessesAsync(userId, mob, Wh40kStoryProgression.AllDepartmentAccesses);
        await SetGlobalFlagAsync(userId, Wh40kStoryProgression.StoryCompletedFlag, true);

        try
        {
            await _experience.AwardAsync(
                userId,
                new Wh40kXpAwardRequest(
                    "story:act1:speedrun-skip",
                    Wh40kExperienceSourceType.Story,
                    Wh40kStoryProgression.SpeedrunSkipXp * 10L));
        }
        catch (Exception ex)
        {
            _sawmill.Error($"Failed to award speedrun skip XP for {userId}: {ex}");
        }

        await TryGrantStarterShipVoucherAsync(userId, mob);
    }

    /// <summary>
    /// Executes the main storyline finale after completing all five department arcs:
    /// ensures all 7 persistent accesses, marks story completed, awards 500 XP, grants the one-time
    /// 10,000 throne bonus, and issues the personal Aquila shuttle voucher.
    /// </summary>
    public async Task CompleteStoryFinaleAsync(NetUserId userId, EntityUid mob)
    {
        if (Deleted(mob))
            return;

        await GrantPersistentAccessesAsync(userId, mob, Wh40kStoryProgression.AllDepartmentAccesses);
        await SetGlobalFlagAsync(userId, Wh40kStoryProgression.StoryCompletedFlag, true);

        try
        {
            await _experience.AwardAsync(
                userId,
                new Wh40kXpAwardRequest(
                    "story:act1:main-finale",
                    Wh40kExperienceSourceType.Story,
                    Wh40kStoryProgression.FinaleXp * 10L));
        }
        catch (Exception ex)
        {
            _sawmill.Error($"Failed to award main finale XP for {userId}: {ex}");
        }

        var grantCash = false;
        var gate = GetUserLock(userId);
        await gate.WaitAsync();
        try
        {
            var current = await EnsureLoadedAsync(userId);
            if (!current.Flags.Contains(Wh40kStoryProgression.StoryFinaleCashGrantedFlag))
            {
                var updated = CloneData(current);
                updated.Flags.Add(Wh40kStoryProgression.StoryFinaleCashGrantedFlag);
                _cache[userId] = updated;
                await SaveSnapshotUnlockedAsync(userId, updated);
                grantCash = true;
            }
        }
        finally
        {
            gate.Release();
        }

        if (grantCash)
            await RunOnMainThreadAsync(() => { if (!Deleted(mob)) _bank.TryBankCredit(mob, Wh40kStoryProgression.FinaleCashAmount); return true; });

        await TryGrantStarterShipVoucherAsync(userId, mob);
    }

    private Task<T> RunOnMainThreadAsync<T>(Func<T> action)
    {
        if (Environment.CurrentManagedThreadId == _mainThreadId)
            return Task.FromResult(action());

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _taskManager.RunOnMainThread(() =>
        {
            try
            {
                tcs.TrySetResult(action());
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });
        return tcs.Task;
    }
}
