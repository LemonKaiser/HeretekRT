using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Content.Server._WH40K.Administration;
using Content.Server._WH40K.Cleanup;
using Content.Server._WH40K.Dialogue.Components;
using Content.Server._WH40K.PersistentInventory;
using Content.Server._WH40K.Progression;
using Content.Server.Database;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Ghost;
using Content.Shared._WH40K.Npcs;
using Content.Shared._WH40K.Progression;
using Content.Shared._WH40K.Quests;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Server.Player;
using Robust.Shared.Asynchronous;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem : EntitySystem
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ITaskManager _taskManager = default!;
    [Dependency] private Wh40kPartyManager _parties = default!;
    [Dependency] private Wh40kExperienceService _experience = default!;
    [Dependency] private Wh40kRewardDeliverySystem _delivery = default!;
    [Dependency] private Wh40kPlayerResetSystem _reset = default!;
    [Dependency] private Wh40kPersistentOperationSystem _operations = default!;
    [Dependency] private PersistentInventoryManager _persistentInventory = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private MobStateSystem _mobs = default!;

    private readonly Dictionary<NetUserId, QuestAccount> _accounts = new();
    private readonly Dictionary<string, bool> _validPrototypes = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, DateTime?> _epochShutdowns = new();
    private readonly DateTime _epochStartedAt = DateTime.UtcNow;
    private TimeSpan _nextUpdate;
    private int _mainThreadId;

    public override void Initialize()
    {
        _mainThreadId = Environment.CurrentManagedThreadId;
        SubscribeLocalEvent<PlayerAttachedEvent>(OnAttached);
        SubscribeLocalEvent<PlayerDetachedEvent>(OnDetached);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MobStateComponent, DisconnectedPlayerCleanupEvent>(OnDisconnectedPlayerCleanup);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            ClearWorld();
            _recentPlayerInflictedDamage.Clear();
            _recentMedicalHelper.Clear();
        });
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(_ =>
        {
            _validPrototypes.Clear();
            _questNpcRoles = null;
        });
        SubscribeNetworkEvent<Wh40kQuestViewRequestEvent>(OnViewRequest);
        SubscribeNetworkEvent<Wh40kQuestAbandonEvent>(OnAbandonRequest);
        _players.PlayerStatusChanged += OnPlayerStatusChanged;
        InitializeWorld();
    }

    public override void Shutdown()
    {
        _players.PlayerStatusChanged -= OnPlayerStatusChanged;
        base.Shutdown();
    }

    private void OnAttached(PlayerAttachedEvent args)
    {
        if (args.Player.Channel.AuthType.HasStaticUserId())
        {
            if (_accounts.TryGetValue(args.Player.UserId, out var account))
                account.JournalRevision = -1;
            _ = RunAsync(args.Player.UserId, async accountState =>
            {
                if (!_parties.TryGetParty(args.Player.UserId, out _))
                    await _parties.LoadAsync(args.Player.UserId);
                return true;
            });
        }
    }

    private void OnDetached(PlayerDetachedEvent args)
    {
        ClearWorld(args.Player.UserId, suspendedSession: args.Player);
        if (_accounts.TryGetValue(args.Player.UserId, out var account))
        {
            account.Tracked = null;
            account.UserClearedTracking = false;
            account.LastGuidance = null;
            account.LastGuidances.Clear();
            account.LastPersonal.Clear();
            account.LastNpcMarkers = null;
        }
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus is SessionStatus.Connected or SessionStatus.InGame)
        {
            if (args.Session.Channel.AuthType.HasStaticUserId())
                _ = RunAsync(args.Session.UserId, _ => Task.FromResult(true));
            return;
        }

        if (args.NewStatus is not (SessionStatus.Disconnected or SessionStatus.Zombie))
            return;

        if (HasTrackedBodyForCleanup(args.Session.UserId))
            ClearWorld(args.Session.UserId, suspendedSession: args.Session);
        else
            ClearWorld(args.Session.UserId);
        if (_reset.IsResetting(args.Session.UserId))
            return;

        if (_accounts.TryGetValue(args.Session.UserId, out var account))
        {
            var hasDisconnectTimers = account.State?.Attempts.Any(attempt =>
                TryQuest(attempt.QuestId, out var quest) &&
                ShouldArmDisconnectTimer(attempt, quest)) == true;
            if (account.Gate.CurrentCount == 0 || hasDisconnectTimers)
            {
                _operations.TrackWork(RecordDisconnectDeadlinesAsync(args.Session.UserId, account));
                return;
            }

            if (account.Gate.CurrentCount > 0)
                _accounts.Remove(args.Session.UserId);
        }
    }

    private void OnDisconnectedPlayerCleanup(EntityUid uid, MobStateComponent component, ref DisconnectedPlayerCleanupEvent args)
    {
        ClearWorld(args.UserId);
    }

    private async Task RecordDisconnectDeadlinesAsync(NetUserId user, QuestAccount account)
    {
        await account.Gate.WaitAsync();
        try
        {
            if (_reset.IsResetting(user) || _players.TryGetSessionById(user, out var session) &&
                session.Status is not (SessionStatus.Disconnected or SessionStatus.Zombie))
                return;

            await _reset.RunPlayerOperationAsync(user, async () =>
            {
                account.State ??= await _db.LoadWh40kQuestsAsync(user);
                var now = DateTime.UtcNow;
                var currentEpoch = _persistentInventory.ServerEpoch.Value;
                foreach (var attempt in account.State.Attempts.Where(value => value.IsOpen && value.DisconnectDeadline == null).ToArray())
                {
                    if (!TryQuest(attempt.QuestId, out var quest) || !ShouldArmDisconnectTimer(attempt, quest))
                        continue;

                    var timeout = quest.Timer!.DisconnectTimeoutSeconds!.Value;
                    await WriteAsync(user, account, attempt with
                    {
                        DisconnectDeadline = now.AddSeconds(timeout),
                        LastServerEpoch = currentEpoch,
                    });
                }

                return true;
            });
        }
        catch (Exception exception)
        {
            Log.Error($"Quest disconnect timer update failed for {user}: {exception}");
        }
        finally
        {
            account.Gate.Release();
            if (!_players.TryGetSessionById(user, out var current) ||
                current.Status is SessionStatus.Disconnected or SessionStatus.Zombie)
            {
                if (_accounts.TryGetValue(user, out var cached) && cached == account && account.Gate.CurrentCount > 0)
                    _accounts.Remove(user);
            }
        }
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Critical)
            HandlePrivateCombatCritical(args.Target);

        if (args.NewMobState == MobState.Dead && args.OldMobState != MobState.Dead)
            HandleDailyMonsterKill(args);

        if (args.NewMobState == MobState.Dead && _players.TryGetSessionByEntity(args.Target, out var session))
            ClearWorld(session.UserId, suspendedSession: session);
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + TimeSpan.FromSeconds(0.5);
        foreach (var (user, account) in _accounts.ToArray())
        {
            if (account.Gate.CurrentCount == 0)
                continue;

            if (!TryActor(user, out var session, out var actor))
            {
                if (!_players.TryGetSessionById(user, out _))
                    _accounts.Remove(user);
                continue;
            }

            if (account.State == null || account.State.Attempts.Any(IsExpired) ||
                _timing.CurTime >= account.NextRewardCheck && account.State.Attempts.Any(attempt => attempt.PendingAwards.Count > 0))
            {
                _ = RunAsync(user, _ => Task.FromResult(true));
                continue;
            }

            UpdateWorld(user, session, actor, account);
            UpdateNpcMarkers(user, session, actor, account);
        }

        foreach (var owner in _scenes.Keys.Select(key => key.User).Distinct().ToArray())
        {
            if (_players.TryGetSessionById(owner, out var current) &&
                current.Status is not (SessionStatus.Disconnected or SessionStatus.Zombie))
                continue;

            if (!HasTrackedBodyForCleanup(owner))
                ClearWorld(owner);
        }
    }

    private bool HasTrackedBodyForCleanup(NetUserId user)
        => _configuration.GetCVar(CCVars.Wh40kDisconnectedPlayerCleanupEnabled) &&
           _minds.TryGetMind(user, out _, out var mind) &&
           mind.OwnedEntity is { } body &&
           !TerminatingOrDeleted(body) &&
           HasComp<MobStateComponent>(body) &&
           !HasComp<GhostComponent>(body);

    public void ForgetPlayer(NetUserId userId)
    {
        ClearWorld(userId);
        _accounts.Remove(userId);
        foreach (var battle in _dungeonBattles.Values)
            battle.Parties.Remove(userId);

        var spawned = AllEntityQuery<Wh40kQuestSpawnedComponent>();
        while (spawned.MoveNext(out var uid, out var owner))
        {
            if (owner.User != userId)
                continue;
            if (HasComp<Wh40kQuestPrivateCombatComponent>(uid))
                ReleasePrivateCombatTarget(uid);
            QueueDel(uid);
        }

        var loans = AllEntityQuery<Wh40kQuestLoanComponent>();
        while (loans.MoveNext(out var uid, out var loan))
        {
            if (loan.User != userId)
                continue;
            QueueDel(uid);
        }

        var utilities = AllEntityQuery<Wh40kQuestUtilityItemComponent>();
        while (utilities.MoveNext(out var uid, out var util))
        {
            if (util.User != userId)
                continue;
            QueueDel(uid);
        }
    }

    public bool CanOffer(NetUserId user, EntityUid npc, ProtoId<Wh40kQuestPrototype> id)
    {
        return TryQuest(id.Id, out var quest) && MatchesNpc(npc, quest.Issuer) &&
            _accounts.TryGetValue(user, out var account) && account.State is { } state &&
            IsAvailable(user, state, quest, DateTime.UtcNow);
    }

    public bool CanTurnIn(NetUserId user, EntityUid npc, ProtoId<Wh40kQuestPrototype> id)
    {
        return TryQuest(id.Id, out var quest) && MatchesReceiver(npc, quest) &&
            _accounts.TryGetValue(user, out var account) && account.State is { } state &&
            state.Attempts.Any(attempt => attempt.QuestId == id.Id && attempt.Version == quest.Version &&
                attempt.Status == Wh40kQuestStatus.ReadyToTurnIn && !IsExpired(attempt));
    }

    public bool IsActive(NetUserId user, ProtoId<Wh40kQuestPrototype> id)
    {
        return TryQuest(id.Id, out var quest) &&
            _accounts.TryGetValue(user, out var account) && account.State is { } state &&
            state.Attempts.Any(attempt => attempt.QuestId == id.Id && attempt.Version == quest.Version &&
                attempt.Status == Wh40kQuestStatus.Active && !IsExpired(attempt));
    }

    public bool IsAtStage(NetUserId user, ProtoId<Wh40kQuestPrototype> id, string stageId)
    {
        return !string.IsNullOrWhiteSpace(stageId) &&
            TryQuest(id.Id, out var quest) &&
            _accounts.TryGetValue(user, out var account) && account.State is { } state &&
            state.Attempts.Any(attempt => attempt.QuestId == id.Id && attempt.Version == quest.Version &&
                attempt.Status == Wh40kQuestStatus.Active && attempt.StageId == stageId && !IsExpired(attempt));
    }

    public Task<bool> CreditStoryObjectiveAsync(NetUserId user, ProtoId<Wh40kQuestPrototype> id, string objectiveId)
    {
        if (_operations.IsStopping || string.IsNullOrWhiteSpace(objectiveId))
            return Task.FromResult(false);

        var operation = RunAsync(user, async account =>
        {
            if (!TryQuest(id.Id, out var quest))
                return false;

            var attempt = account.State!.Attempts.LastOrDefault(value => value.QuestId == quest.ID &&
                value.Version == quest.Version && value.Status == Wh40kQuestStatus.Active && !IsExpired(value));
            if (attempt == null || !TryStage(attempt, out _, out var stage))
                return false;

            var goal = stage.Objectives.Find(g => g.Id == objectiveId && g.Type == Wh40kQuestObjectiveType.StoryObjective);
            if (goal == null)
                return false;

            if (!await CreditAsync(user, account, attempt, goal, $"{stage.Id}:{goal.Id}:story"))
                return false;

            if (TryActor(user, out _, out _))
                RequestWorldRefresh(user);
            return true;
        });
        _operations.TrackWork(operation);
        return operation;
    }

    public bool HasOutcome(NetUserId user, ProtoId<Wh40kQuestPrototype> id, string outcome)
    {
        if (string.IsNullOrWhiteSpace(outcome) || !_accounts.TryGetValue(user, out var account) || account.State is not { } state)
            return false;

        var attempt = state.Attempts.LastOrDefault(value => value.QuestId == id.Id && value.IsOpen) ??
            state.Attempts.LastOrDefault(value => value.QuestId == id.Id);
        return attempt != null && string.Equals(attempt.Outcome, outcome, StringComparison.Ordinal);
    }

    public Task<bool> SetOutcomeAsync(NetUserId user, EntityUid actor, EntityUid npc, ProtoId<Wh40kQuestPrototype> id,
        string outcome, bool pacifyCombat)
    {
        if (_operations.IsStopping || string.IsNullOrWhiteSpace(outcome))
            return Task.FromResult(false);

        var operation = RunAsync(user, async account =>
        {
            if (!CanTalk(user, actor, npc) || !TryQuest(id.Id, out var quest))
                return false;

            var attempt = account.State!.Attempts.LastOrDefault(value => value.QuestId == quest.ID &&
                value.Version == quest.Version && value.IsOpen && !IsExpired(value));
            if (attempt == null)
                return false;

            var nextPacifiedStage = pacifyCombat ? attempt.StageId : attempt.PacifiedStage;
            if ((!string.Equals(attempt.Outcome, outcome, StringComparison.Ordinal) ||
                !string.Equals(attempt.PacifiedStage, nextPacifiedStage, StringComparison.Ordinal)) &&
                !await WriteAsync(user, account, attempt with { Outcome = outcome, PacifiedStage = nextPacifiedStage }))
                return false;

            if (pacifyCombat)
                PacifyPrivateCombat(user, attempt.Id);

            return true;
        });
        _operations.TrackWork(operation);
        return operation;
    }

    public Task<bool> AcceptAsync(NetUserId user, EntityUid actor, EntityUid npc, ProtoId<Wh40kQuestPrototype> id)
    {
        if (_operations.IsStopping)
            return Task.FromResult(false);

        var operation = RunAsync(user, async account =>
        {
            if (!CanTalk(user, actor, npc) || !TryQuest(id.Id, out var quest) || !MatchesNpc(npc, quest.Issuer))
                return false;

            var state = account.State!;
            if (state.Attempts.Any(value => value.QuestId == quest.ID && value.Version == quest.Version && value.IsOpen))
                return true;

            if (quest.Team != null && !_parties.TryGetParty(user, out _))
                await _parties.LoadAsync(user);

            var now = DateTime.UtcNow;
            if (!CanTalk(user, actor, npc) || !IsAvailable(user, state, quest, now))
                return false;

            return await StartQuestAsync(user, account, quest, now);
        });
        _operations.TrackWork(operation);
        return operation;
    }

    /// <summary>
    /// Grants an authored story quest directly from a server system (e.g. Act I completion),
    /// respecting availability, once/weekly uniqueness, and persistent serialization.
    /// </summary>
    public Task<bool> GrantSystemQuestAsync(NetUserId user, ProtoId<Wh40kQuestPrototype> id)
    {
        if (_operations.IsStopping)
            return Task.FromResult(false);

        var operation = RunAsync(user, async account =>
        {
            if (!TryQuest(id.Id, out var quest))
                return false;

            var state = account.State!;
            var existing = state.Attempts.LastOrDefault(value => value.QuestId == quest.ID && value.Version == quest.Version && value.IsOpen);
            if (existing != null)
            {
                if (quest.AutoTrack && account.Tracked == null && IsTrackable(existing, quest))
                {
                    account.Tracked = existing.Id;
                    account.UserClearedTracking = false;
                    account.JournalRevision = -1;
                }

                if (TryActor(user, out _, out _))
                {
                    SendJournal(user, account);
                    RequestWorldRefresh(user);
                }

                return true;
            }

            var now = DateTime.UtcNow;
            if (!IsAvailable(user, state, quest, now))
                return false;

            return await StartQuestAsync(user, account, quest, now);
        });
        _operations.TrackWork(operation);
        return operation;
    }

    private Wh40kQuestAttempt NewAttempt(Wh40kQuestPrototype quest, DateTime now)
    {
        var attempt = new Wh40kQuestAttempt(Guid.NewGuid(), quest.ID, quest.Version,
            Period(quest.Repeat, now), now, quest.Stages[0].Id)
        {
            LastServerEpoch = _persistentInventory.ServerEpoch.Value,
        };
        return EnterStage(attempt, quest, quest.Stages[0]);
    }

    private async Task<bool> StartQuestAsync(NetUserId user, QuestAccount account, Wh40kQuestPrototype quest, DateTime now)
    {
        var attempt = NewAttempt(quest, now);
        if (!await WriteAsync(user, account, attempt))
            return false;

        OnQuestStarted(user, account, quest, attempt);
        return true;
    }

    private void OnQuestStarted(NetUserId user, QuestAccount account, Wh40kQuestPrototype quest, Wh40kQuestAttempt attempt)
    {
        _nextUpdate = TimeSpan.Zero;
        if (quest.AutoTrack && IsTrackable(attempt, quest))
        {
            account.Tracked = attempt.Id;
            account.UserClearedTracking = false;
        }

        if (!TryActor(user, out _, out var actor))
            return;

        if (quest.Loans.Count > 0)
            UpdateLoans(user, actor, attempt.Id, Scene(user, attempt.Id, attempt.StageId), quest, quest.Stages[0]);
        RequestWorldRefresh(user);
    }

    /// <summary>
    /// Restarts an active quest attempt from stage 0, clearing its world spawns/loans and resetting progress.
    /// </summary>
    public Task<bool> RestartActiveQuestAsync(NetUserId user, ProtoId<Wh40kQuestPrototype> id)
    {
        if (_operations.IsStopping)
            return Task.FromResult(false);

        var operation = RunAsync(user, async account =>
        {
            if (!TryQuest(id.Id, out var quest))
                return false;

            var state = account.State!;
            var attempt = state.Attempts.LastOrDefault(value => value.QuestId == quest.ID &&
                value.Version == quest.Version && value.IsOpen);
            if (attempt == null)
                return false;

            var restarted = attempt with
            {
                Status = Wh40kQuestStatus.Active,
                StageId = quest.Stages[0].Id,
                Progress = new(),
                Credits = new(),
                Anchors = new(),
                Replacements = new(),
                PacifiedStage = null,
                Outcome = null,
                Deadline = null,
                DisconnectDeadline = null,
                ClosedAt = null,
                RetryAt = null,
            };
            restarted = EnterStage(restarted, quest, quest.Stages[0]);
            if (!await WriteAsync(user, account, restarted))
                return false;

            ClearWorld(user, attempt.Id);
            account.DailyHealing = default;

            account.JournalRevision = -1;
            if (TryActor(user, out _, out _))
            {
                SendJournal(user, account);
                RequestWorldRefresh(user);
            }
            return true;
        });
        _operations.TrackWork(operation);
        return operation;
    }

    public Task<bool> TurnInAsync(NetUserId user, EntityUid actor, EntityUid npc, ProtoId<Wh40kQuestPrototype> id,
        ProtoId<Wh40kQuestPrototype>? nextQuest = null)
    {
        if (_operations.IsStopping)
            return Task.FromResult(false);

        var operation = RunAsync(user, async account =>
        {
            if (!CanTalk(user, actor, npc) || !TryQuest(id.Id, out var quest) || !MatchesReceiver(npc, quest))
                return false;

            var attempts = account.State!.Attempts;
            var attempt = attempts.LastOrDefault(value => value.QuestId == id.Id && value.IsOpen);
            if (attempt == null)
                return nextQuest == null && attempts.Any(value => value.QuestId == id.Id &&
                    value.Status == Wh40kQuestStatus.Completed &&
                    (quest.Repeat == Wh40kQuestRepeat.Daily
                        ? value.ClosedAt is { } closed && DateTime.UtcNow < closed.AddHours(24)
                        : value.Period == Period(quest.Repeat, DateTime.UtcNow)));
            if (attempt.Status != Wh40kQuestStatus.ReadyToTurnIn || IsExpired(attempt) || !TryStage(attempt, out _, out var stage))
                return false;

            Wh40kQuestPrototype? followUp = null;
            if (nextQuest is { } next && (!TryQuest(next.Id, out followUp) || !MatchesNpc(npc, followUp.Issuer)))
                return false;

            return await TurnInWithItemsAsync(user, actor, account, attempt, stage, quest, followUp);
        });
        _operations.TrackWork(operation);
        return operation;
    }

    private async Task<bool> CompleteAsync(NetUserId user, QuestAccount account, Wh40kQuestAttempt attempt,
        Wh40kQuestPrototype quest, Wh40kQuestPrototype? followUp = null)
    {
        var next = PrepareCompletion(user, account.State!, attempt, quest, followUp);
        if (next == null || !await SaveProgressAsync(user, account, next))
            return false;

        account.NextRewardCheck = TimeSpan.Zero;
        _nextUpdate = TimeSpan.Zero;
        EntityManager.System<Content.Server._WH40K.Story.Wh40kStoryPaperSystem>().ConsumePapersForQuest(user, attempt.QuestId);
        if (followUp != null)
            OnQuestStarted(user, account, followUp, next.Attempts[^1]);
        return true;
    }

    // Check prerequisites against the completed attempt without changing the live account.
    // The turn-in and its successor are committed together in one revision.
    internal Wh40kQuestProgress? PrepareCompletion(NetUserId user, Wh40kQuestProgress state, Wh40kQuestAttempt attempt,
        Wh40kQuestPrototype quest, Wh40kQuestPrototype? followUp)
    {
        var next = WithAttempt(state, Completed(attempt, quest));
        if (followUp == null)
            return next;

        var now = DateTime.UtcNow;
        if (!IsAvailable(user, next, followUp, now))
            return null;

        next.Attempts.Add(NewAttempt(followUp, now));
        return next;
    }

    private static Wh40kQuestAttempt Completed(Wh40kQuestAttempt attempt, Wh40kQuestPrototype quest)
        => attempt with
        {
            Status = Wh40kQuestStatus.Completed,
            ClosedAt = DateTime.UtcNow,
            PendingAwards = quest.Rewards.Select(reward => new Wh40kQuestAward(reward.Id, reward.Type,
                reward.Amount, reward.Prototype?.Id)).ToList(),
        };

    private async Task<bool> CreditAsync(NetUserId user, QuestAccount account, Wh40kQuestAttempt attempt,
        Wh40kQuestObjective objective, string credit)
    {
        if (WithCredit(attempt, objective, credit) is not { } next || !await WriteAsync(user, account, next))
            return false;

        OnProgressSaved(user, account, attempt, next);
        return true;
    }

    private void OnProgressSaved(NetUserId user, QuestAccount account, Wh40kQuestAttempt attempt, Wh40kQuestAttempt next)
    {
        if (!next.IsOpen || next.Status == Wh40kQuestStatus.ReadyToTurnIn)
        {
            ClearWorld(user, attempt.Id);
            _nextUpdate = TimeSpan.Zero;
            if (next.Status == Wh40kQuestStatus.Completed)
            {
                account.NextRewardCheck = TimeSpan.Zero;
                EntityManager.System<Content.Server._WH40K.Story.Wh40kStoryPaperSystem>().ConsumePapersForQuest(user, attempt.QuestId);
            }
        }
        else if (next.StageId != attempt.StageId)
            ClearWorld(user, attempt.Id, keepAttemptLoans: true);
    }

    internal Wh40kQuestAttempt? WithCredit(Wh40kQuestAttempt attempt, Wh40kQuestObjective objective, string? credit, int amount = 1)
    {
        if (amount <= 0 || attempt.Status != Wh40kQuestStatus.Active || IsExpired(attempt) ||
            credit != null && attempt.Credits.Contains(credit) ||
            !TryStage(attempt, out var quest, out var stage))
            return null;

        var current = attempt.Progress.GetValueOrDefault(objective.Id);
        if (current >= EffectiveCount(attempt, objective))
            return null;

        var progress = new Dictionary<string, int>(attempt.Progress)
        {
            [objective.Id] = current + Math.Min(amount, EffectiveCount(attempt, objective) - current),
        };
        var credits = credit == null ? attempt.Credits : new HashSet<string>(attempt.Credits) { credit };
        return AdvanceIfComplete(attempt with { Progress = progress, Credits = credits }, quest, stage);
    }

    private Wh40kQuestAttempt AdvanceIfComplete(Wh40kQuestAttempt attempt, Wh40kQuestPrototype quest, Wh40kQuestStage stage)
    {
        if (attempt.Status != Wh40kQuestStatus.Active || !StageComplete(stage, attempt))
            return attempt;

        var index = quest.Stages.IndexOf(stage) + 1;
        return index < quest.Stages.Count
            ? EnterStage(attempt, quest, quest.Stages[index])
            : quest.AutoComplete ? Completed(attempt with { Deadline = null, DisconnectDeadline = null }, quest) : Ready(attempt, quest);
    }

    private Wh40kQuestAttempt EnterStage(Wh40kQuestAttempt attempt, Wh40kQuestPrototype quest, Wh40kQuestStage stage)
    {
        var rolledCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var rolledDeliveries = new List<Wh40kQuestRolledDelivery>();
        RollDailyObjectives(stage, rolledCounts, rolledDeliveries);

        var next = attempt with
        {
            StageId = stage.Id,
            Progress = new(),
            Anchors = new(),
            Replacements = new(),
            PacifiedStage = null,
            ObjectiveCounts = rolledCounts,
            RolledDeliveries = rolledDeliveries,
        };
        if (StageComplete(stage, next))
            return Ready(next, quest);

        if (quest.Timer is { } timer && next.Deadline == null && stage.Spawns.Count == 0 &&
            (timer.StartAtStage == stage.Id || timer.StartAtStage == null && stage == quest.Stages[0]))
            return next with
            {
                Deadline = DateTime.UtcNow.AddSeconds(timer.DurationSeconds),
                LastServerEpoch = _persistentInventory.ServerEpoch.Value,
            };
        return next;
    }

    private Wh40kQuestAttempt Ready(Wh40kQuestAttempt attempt, Wh40kQuestPrototype quest)
    {
        return attempt with
        {
            Status = Wh40kQuestStatus.ReadyToTurnIn,
            Deadline = quest.Timer?.Until == Wh40kQuestTimerUntil.TurnIn
                ? attempt.Deadline ?? DateTime.UtcNow.AddSeconds(quest.Timer.DurationSeconds)
                : null,
            DisconnectDeadline = quest.Timer?.Until == Wh40kQuestTimerUntil.TurnIn ? attempt.DisconnectDeadline : null,
            LastServerEpoch = _persistentInventory.ServerEpoch.Value,
        };
    }

    private static int EffectiveCount(Wh40kQuestAttempt attempt, Wh40kQuestObjective goal)
        => attempt.ObjectiveCounts.TryGetValue(goal.Id, out var rolled) && rolled > 0 ? rolled : goal.Count;

    private static bool StageComplete(Wh40kQuestStage stage, Wh40kQuestAttempt attempt)
        => stage.Objectives.All(goal =>
            goal.Type is Wh40kQuestObjectiveType.Deliver or Wh40kQuestObjectiveType.DeliverDynamicItems ||
            attempt.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(attempt, goal));

    private async Task<bool> RunAsync(NetUserId user, Func<QuestAccount, Task<bool>> operation)
    {
        if (_reset.IsResetting(user) || !_players.TryGetSessionById(user, out var session) ||
            !session.Channel.AuthType.HasStaticUserId())
            return false;

        if (!_accounts.TryGetValue(user, out var account))
            _accounts.Add(user, account = new QuestAccount());

        await account.Gate.WaitAsync();
        try
        {
            if (_reset.IsResetting(user) || _accounts.GetValueOrDefault(user) != account)
                return false;

            return await _reset.RunPlayerOperationAsync(user, async () =>
            {
                account.State ??= await _db.LoadWh40kQuestsAsync(user);
                if (!await ReconcileAttemptsAsync(user, account))
                    return false;

                var result = await operation(account);
                if (_timing.CurTime >= account.NextRewardCheck)
                    await ProcessAwardsAsync(user, account);
                SendJournal(user, account);
                return result;
            });
        }
        catch (Exception exception)
        {
            Log.Error($"Quest operation failed for {user}: {exception}");
            return false;
        }
        finally
        {
            account.Gate.Release();
        }
    }

    private async Task<bool> ReconcileAttemptsAsync(NetUserId user, QuestAccount account)
    {
        var now = DateTime.UtcNow;
        var currentEpoch = _persistentInventory.ServerEpoch.Value;
        var isConnected = _players.TryGetSessionById(user, out var session) &&
            session.Status is not (SessionStatus.Disconnected or SessionStatus.Zombie);

        foreach (var rawAttempt in account.State!.Attempts.Where(value => value.IsOpen).ToArray())
        {
            var attempt = rawAttempt;
            if (attempt.LastServerEpoch is { } previousEpoch && previousEpoch != currentEpoch)
            {
                var cleanShutdownAt = await GetEpochCleanShutdownAsync(previousEpoch);
                var restartAt = _epochStartedAt < now ? _epochStartedAt : now;
                var compensated = CompensateCleanShutdown(attempt, currentEpoch, cleanShutdownAt, restartAt);
                if (!ReferenceEquals(compensated, attempt))
                {
                    if (!await WriteAsync(user, account, compensated))
                        return false;
                    attempt = compensated;
                }
            }

            if (isConnected && attempt.DisconnectDeadline != null && GetExpiryKind(attempt, now) == Wh40kQuestExpiryKind.None)
            {
                var cleared = attempt with { DisconnectDeadline = null, LastServerEpoch = currentEpoch };
                if (!await WriteAsync(user, account, cleared))
                    return false;
                attempt = cleared;
            }

            var expiry = GetExpiryKind(attempt, now);
            if (TryStage(attempt, out var quest, out var stage) && expiry == Wh40kQuestExpiryKind.None)
            {
                // A balance change can lower the required count below the saved progress.
                // No further interaction is possible then, so advance during reconciliation.
                var next = AdvanceIfComplete(RestoreConduitProgress(attempt, stage), quest, stage);
                if (!ReferenceEquals(attempt, next))
                {
                    if (!await WriteAsync(user, account, next))
                        return false;
                    OnProgressSaved(user, account, attempt, next);
                }
                continue;
            }

            var outcome = quest == null
                ? "unavailable"
                : expiry == Wh40kQuestExpiryKind.Disconnect
                    ? "disconnected"
                    : "timed-out";
            var failure = quest == null
                ? null
                : expiry == Wh40kQuestExpiryKind.Disconnect
                    ? null
                    : quest.Timeout;
            if (!await FailAsync(user, account, attempt, failure, outcome, quest?.Timeout?.RetryAfterSeconds))
                return false;
        }
        return true;
    }

    private async Task<DateTime?> GetEpochCleanShutdownAsync(Guid epoch)
    {
        if (_epochShutdowns.TryGetValue(epoch, out var cached))
            return cached;

        var record = await _db.GetPersistentInventoryServerEpochAsync(new PersistentInventoryServerEpoch(epoch));
        var shutdownAt = record?.CleanShutdownAt;
        _epochShutdowns[epoch] = shutdownAt;
        return shutdownAt;
    }

    private async Task<bool> FailAsync(NetUserId user, QuestAccount account, Wh40kQuestAttempt attempt,
        Wh40kQuestFailure? failure, string outcome, int? fallbackRetryAfterSeconds = null)
    {
        var now = DateTime.UtcNow;
        var retryAfter = failure?.RetryAfterSeconds ?? fallbackRetryAfterSeconds;
        if (!await WriteAsync(user, account, attempt with
        {
            Status = Wh40kQuestStatus.Failed,
            ClosedAt = now,
            DisconnectDeadline = null,
            Outcome = failure?.Outcome ?? outcome,
            RetryAt = retryAfter is { } retry ? now.AddSeconds(retry) : null,
        }))
            return false;

        ClearWorld(user, attempt.Id);
        _nextUpdate = TimeSpan.Zero;
        return true;
    }

    private Task<bool> WriteAsync(NetUserId user, QuestAccount account, Wh40kQuestAttempt attempt)
        => SaveProgressAsync(user, account, WithAttempt(account.State!, attempt));

    private static Wh40kQuestProgress WithAttempt(Wh40kQuestProgress state, Wh40kQuestAttempt attempt)
    {
        var attempts = new List<Wh40kQuestAttempt>(state.Attempts);
        var index = attempts.FindIndex(value => value.Id == attempt.Id);
        if (index >= 0)
            attempts[index] = attempt;
        else
            attempts.Add(attempt);

        return state with { Attempts = attempts };
    }

    private async Task<bool> SaveProgressAsync(NetUserId user, QuestAccount account, Wh40kQuestProgress next)
    {
        if (!await _db.SaveWh40kQuestsAsync(user, next))
        {
            account.State = await _db.LoadWh40kQuestsAsync(user);
            return false;
        }

        account.State = next with { Revision = next.Revision + 1 };
        return true;
    }

    private async Task ProcessAwardsAsync(NetUserId user, QuestAccount account)
    {
        account.NextRewardCheck = _timing.CurTime + TimeSpan.FromSeconds(10);
        foreach (var attempt in account.State!.Attempts.Where(value => value.PendingAwards.Count > 0).ToArray())
        {
            var pending = new List<Wh40kQuestAward>();
            foreach (var award in attempt.PendingAwards)
            {
                var rewardId = $"quest:{attempt.Id:N}:{award.Id}";
                try
                {
                    if (award.Type == Wh40kQuestRewardType.Experience)
                    {
                        await _experience.AwardAsync(user, new Wh40kXpAwardRequest(rewardId,
                            Wh40kExperienceSourceType.Story, (long) award.Amount * 10));
                        continue;
                    }

                    var isCurrency = award.Type == Wh40kQuestRewardType.Currency;
                    var rewardType = isCurrency
                        ? Wh40kLevelRewardCatalog.CurrencyRewardType
                        : Wh40kLevelRewardCatalog.ItemRewardType;
                    var prototype = isCurrency ? null : award.Prototype;
                    var entries = await _db.EnqueueWh40kRewardDeliveriesAsync(user, [new Wh40kRewardDeliveryDraft(
                        rewardId, award.Id, rewardType, prototype, award.Amount, null)]);
                    if (entries.Any(entry => entry.Status == Wh40kRewardDeliveryStatus.Delivered))
                        continue;

                    await _delivery.TryDeliverForUserAsync(user);
                    var refreshed = await _db.EnqueueWh40kRewardDeliveriesAsync(user, [new Wh40kRewardDeliveryDraft(
                        rewardId, award.Id, rewardType, prototype, award.Amount, null)]);
                    if (refreshed.Any(entry => entry.Status == Wh40kRewardDeliveryStatus.Delivered))
                        continue;
                }
                catch (Exception exception)
                {
                    Log.Error($"Quest reward {rewardId} for {user} is pending: {exception}");
                }
                pending.Add(award);
            }

            if (pending.Count != attempt.PendingAwards.Count)
                await WriteAsync(user, account, attempt with { PendingAwards = pending });
        }
    }

    private void OnViewRequest(Wh40kQuestViewRequestEvent args, EntitySessionEventArgs session)
    {
        var user = session.SenderSession.UserId;
        if (!TryActor(user, out var player, out var actor))
            return;

        if (!_accounts.TryGetValue(user, out var account) || account.State == null)
        {
            _ = RunAsync(user, _ => Task.FromResult(true));
            return;
        }

        if (args.SetTracked)
        {
            account.Tracked = args.TrackedAttempt is { } tracked &&
                account.State.Attempts.Any(attempt => attempt.Id == tracked && attempt.IsOpen) ? tracked : null;
            account.UserClearedTracking = account.Tracked == null;
        }
        else
        {
            EnsureAutoTracked(account);
        }
        account.JournalRevision = -1;
        SendJournal(user, account);
        UpdateWorld(user, player, actor, account);
    }

    private void OnAbandonRequest(Wh40kQuestAbandonEvent args, EntitySessionEventArgs session)
    {
        if (_operations.IsStopping)
            return;

        var user = session.SenderSession.UserId;
        var operation = RunAsync(user, async account =>
        {
            if (!TryActor(user, out _, out _) ||
                account.State!.Attempts.Find(value => value.Id == args.Id && value.IsOpen) is not { } attempt ||
                !TryQuest(attempt.QuestId, out var quest) || !quest.AllowAbandon)
                return false;

            if (!await WriteAsync(user, account, attempt with
                { Status = Wh40kQuestStatus.Abandoned, ClosedAt = DateTime.UtcNow }))
                return false;

            ClearWorld(user, attempt.Id);
            return true;
        });
        _operations.TrackWork(operation);
    }

    private void SendJournal(NetUserId user, QuestAccount account)
    {
        if (account.State is not { } state || account.JournalRevision == state.Revision ||
            !_players.TryGetSessionById(user, out var session) || session.AttachedEntity == null)
            return;

        EnsureAutoTracked(account);

        var entries = new List<Wh40kQuestJournalEntry>();
        foreach (var attempt in state.Attempts)
        {
            if (!_prototypes.TryIndex<Wh40kQuestPrototype>(attempt.QuestId, out var quest))
            {
                entries.Add(new Wh40kQuestJournalEntry(attempt.Id, attempt.QuestId, "", Wh40kQuestCategory.General,
                    attempt.Status, attempt.Outcome, EffectiveDeadline(attempt), attempt.PendingAwards.Count > 0,
                    false, false, null, [], [], []));
                continue;
            }

            var stage = quest.Stages.Find(value => value.Id == attempt.StageId);
            var objectives = new List<Wh40kQuestJournalObjective>();
            if (stage != null)
            {
                foreach (var goal in stage.Objectives)
                {
                    if (goal.Type == Wh40kQuestObjectiveType.DeliverDynamicItems)
                    {
                        foreach (var dyn in attempt.RolledDeliveries.Where(d => d.GoalId == goal.Id))
                        {
                            objectives.Add(new Wh40kQuestJournalObjective(dyn.TextKey,
                                attempt.Status == Wh40kQuestStatus.Completed ? dyn.Count : 0,
                                dyn.Count, true));
                        }
                        continue;
                    }

                    var targetCount = EffectiveCount(attempt, goal);
                    objectives.Add(new Wh40kQuestJournalObjective(goal.Text.Id,
                        attempt.Status == Wh40kQuestStatus.Completed
                            ? targetCount : Math.Min(targetCount, attempt.Progress.GetValueOrDefault(goal.Id)),
                        targetCount, goal.Type == Wh40kQuestObjectiveType.Deliver));
                }
            }
            var rewards = quest.Rewards.Select(reward => new Wh40kQuestJournalReward(reward.Type, reward.Amount, reward.Prototype?.Id)).ToList();
            var canTrack = IsTrackable(attempt, quest);
            entries.Add(new Wh40kQuestJournalEntry(attempt.Id, quest.Title.Id, quest.Summary.Id,
                quest.Category ?? JournalCategory(stage), attempt.Status, attempt.Outcome, EffectiveDeadline(attempt),
                attempt.PendingAwards.Count > 0, attempt.IsOpen && quest.AllowAbandon, canTrack,
                quest.Location?.Id,
                quest.TurnIn.ReceiverText is { } receiver ? [receiver.Id] : [], objectives, rewards));
        }

        account.JournalRevision = state.Revision;
        RaiseNetworkEvent(new Wh40kQuestJournalEvent(entries, DateTime.UtcNow, account.Tracked), session);
    }

    private static bool IsTrackable(Wh40kQuestAttempt attempt, Wh40kQuestPrototype quest)
    {
        if (!attempt.IsOpen)
            return false;

        if (attempt.Status == Wh40kQuestStatus.ReadyToTurnIn)
            return quest.TurnIn.Guidance != Wh40kQuestGuidance.None;

        var stage = quest.Stages.Find(value => value.Id == attempt.StageId);
        return stage?.Objectives.Any(goal => goal.Guidance != Wh40kQuestGuidance.None &&
            attempt.Progress.GetValueOrDefault(goal.Id) < EffectiveCount(attempt, goal)) == true;
    }

    private void EnsureAutoTracked(QuestAccount account)
    {
        if (account.State is not { } state)
            return;

        if (account.Tracked is { } current)
        {
            var currentAttempt = state.Attempts.Find(value => value.Id == current);
            if (currentAttempt == null || !TryQuest(currentAttempt.QuestId, out var currentQuest) || !IsTrackable(currentAttempt, currentQuest))
                account.Tracked = null;
        }

        if (account.Tracked != null || account.UserClearedTracking)
            return;

        for (var i = state.Attempts.Count - 1; i >= 0; i--)
        {
            var attempt = state.Attempts[i];
            if (!TryQuest(attempt.QuestId, out var quest) || !quest.AutoTrack || !IsTrackable(attempt, quest))
                continue;

            account.Tracked = attempt.Id;
            return;
        }
    }

    private static Wh40kQuestCategory JournalCategory(Wh40kQuestStage? stage)
        => stage?.Objectives.FirstOrDefault()?.Type switch
        {
            Wh40kQuestObjectiveType.Interact => stage.Spawns.Count > 0 ? Wh40kQuestCategory.Search : Wh40kQuestCategory.Inspection,
            Wh40kQuestObjectiveType.ForensicScan => Wh40kQuestCategory.Inspection,
            Wh40kQuestObjectiveType.ReachArea => Wh40kQuestCategory.Travel,
            Wh40kQuestObjectiveType.Defeat or Wh40kQuestObjectiveType.Capture or Wh40kQuestObjectiveType.DefeatHostileMonsters => Wh40kQuestCategory.Combat,
            Wh40kQuestObjectiveType.DungeonBossDefeated => Wh40kQuestCategory.Boss,
            Wh40kQuestObjectiveType.Deliver or Wh40kQuestObjectiveType.DeliverDynamicItems or Wh40kQuestObjectiveType.SellCargoValue or Wh40kQuestObjectiveType.HaulToPallet or Wh40kQuestObjectiveType.DeliverReagent or Wh40kQuestObjectiveType.CraftDeliver => Wh40kQuestCategory.Delivery,
            Wh40kQuestObjectiveType.Dispose or Wh40kQuestObjectiveType.Mop or Wh40kQuestObjectiveType.CollectTrash => Wh40kQuestCategory.Cleanup,
            Wh40kQuestObjectiveType.Heal or Wh40kQuestObjectiveType.Surgery or Wh40kQuestObjectiveType.RepairConduit or Wh40kQuestObjectiveType.StoryObjective or Wh40kQuestObjectiveType.HealDamageTotal => Wh40kQuestCategory.General,
            _ => Wh40kQuestCategory.General,
        };

    private bool IsAvailable(NetUserId user, Wh40kQuestProgress state, Wh40kQuestPrototype quest, DateTime now)
    {
        var period = Period(quest.Repeat, now);
        var attempts = state.Attempts.Where(attempt => attempt.QuestId == quest.ID);
        if (quest.Repeat == Wh40kQuestRepeat.Daily)
        {
            if (attempts.Any(attempt => attempt.IsOpen))
                return false;
            if (attempts.LastOrDefault() is { } last &&
                (last.Status == Wh40kQuestStatus.Failed && last.RetryAt == null || DailyRetryAt(quest, last) > now))
                return false;
            return (quest.Team == null || _parties.TryGetParty(user, out var dParty) && dParty.Members.Count >= quest.Team.MinimumMembers) &&
                quest.RequiresCompleted.All(id => state.Attempts.Any(attempt => attempt.QuestId == id.Id &&
                    attempt.Status == Wh40kQuestStatus.Completed));
        }

        return (quest.Team == null || _parties.TryGetParty(user, out var party) && party.Members.Count >= quest.Team.MinimumMembers) &&
            !attempts.Any(attempt => attempt.IsOpen || attempt.Period == period && attempt.Status == Wh40kQuestStatus.Completed) &&
            (quest.RetryAfterAbandon || !attempts.Any(attempt => attempt.Period == period && attempt.Status == Wh40kQuestStatus.Abandoned)) &&
            (attempts.LastOrDefault(attempt => attempt.Period == period) is not { Status: Wh40kQuestStatus.Failed } failed ||
                failed.RetryAt is { } retry && retry <= now) &&
            quest.RequiresCompleted.All(id => state.Attempts.Any(attempt => attempt.QuestId == id.Id &&
                attempt.Status == Wh40kQuestStatus.Completed));
    }

    private bool TryQuest(string id, [NotNullWhen(true)] out Wh40kQuestPrototype? quest)
    {
        if (!_prototypes.TryIndex(id, out quest))
            return false;
        if (_validPrototypes.TryGetValue(id, out var valid))
            return valid;

        var error = Wh40kQuestValidator.Validate(quest, _prototypes, EntityManager.ComponentFactory);
        _validPrototypes.Add(id, error == null);
        if (error != null)
            Log.Error($"Quest {id}: {error}.");
        return error == null;
    }

    private bool TryStage(Wh40kQuestAttempt attempt, [NotNullWhen(true)] out Wh40kQuestPrototype? quest,
        [NotNullWhen(true)] out Wh40kQuestStage? stage)
    {
        stage = null;
        if (!TryQuest(attempt.QuestId, out quest) || attempt.Version != quest.Version)
        {
            quest = null;
            return false;
        }
        stage = quest.Stages.Find(value => value.Id == attempt.StageId);
        if (stage == null)
        {
            quest = null;
            return false;
        }
        return true;
    }

    private bool TryActor(NetUserId user, [NotNullWhen(true)] out ICommonSession? session, out EntityUid actor)
    {
        actor = default;
        if (!_players.TryGetSessionById(user, out session) || _reset.IsResetting(user) || session.AttachedEntity is not { } body ||
            TerminatingOrDeleted(body) || !_mobs.IsAlive(body))
            return false;

        actor = body;
        return true;
    }

    private bool CanTalk(NetUserId user, EntityUid actor, EntityUid npc)
    {
        if (!TryActor(user, out _, out var body) || body != actor || TerminatingOrDeleted(npc) ||
            !CanTalkToQuestTarget(actor, npc) ||
            !TryComp<DialogueInteractableComponent>(npc, out var dialogue) ||
            dialogue.MaxDialogueRange <= 0f)
            return false;

        if (dialogue.RequireLineOfSight)
            return _interaction.InRangeUnobstructed(actor, npc, range: dialogue.MaxDialogueRange);

        return Transform(actor).Coordinates.TryDistance(EntityManager, Transform(npc).Coordinates, out var distance) &&
               distance <= dialogue.MaxDialogueRange;
    }

    private bool MatchesNpc(EntityUid npc, string role)
        => TryComp<Wh40kNpcIdentityComponent>(npc, out var identity) && identity.Anchor.Id == role ||
            TryComp<Wh40kQuestAnchorComponent>(npc, out var anchor) && anchor.Id == role;

    private bool MatchesReceiver(EntityUid npc, Wh40kQuestPrototype quest)
        => quest.TurnIn.Receivers.Count == 0 ? MatchesNpc(npc, quest.Issuer) :
            quest.TurnIn.Receivers.Any(role => MatchesNpc(npc, role));

    private static bool IsExpired(Wh40kQuestAttempt attempt)
        => IsExpired(attempt, DateTime.UtcNow);

    internal static bool IsExpired(Wh40kQuestAttempt attempt, DateTime utc)
        => GetExpiryKind(attempt, utc) != Wh40kQuestExpiryKind.None;

    internal static Wh40kQuestExpiryKind GetExpiryKind(Wh40kQuestAttempt attempt, DateTime utc)
    {
        if (!attempt.IsOpen)
            return Wh40kQuestExpiryKind.None;

        var deadlineExpired = attempt.Deadline is { } deadline && utc >= deadline;
        var disconnectExpired = attempt.DisconnectDeadline is { } disconnect && utc >= disconnect;
        if (!deadlineExpired && !disconnectExpired)
            return Wh40kQuestExpiryKind.None;

        if (deadlineExpired && disconnectExpired)
        {
            return attempt.DisconnectDeadline!.Value < attempt.Deadline!.Value
                ? Wh40kQuestExpiryKind.Disconnect
                : Wh40kQuestExpiryKind.Deadline;
        }

        return deadlineExpired ? Wh40kQuestExpiryKind.Deadline : Wh40kQuestExpiryKind.Disconnect;
    }

    internal static DateTime? EffectiveDeadline(Wh40kQuestAttempt attempt)
    {
        if (attempt.Deadline is { } deadline && attempt.DisconnectDeadline is { } disconnect)
            return disconnect < deadline ? disconnect : deadline;
        return attempt.Deadline ?? attempt.DisconnectDeadline;
    }

    internal static bool ShouldArmDisconnectTimer(Wh40kQuestAttempt attempt, Wh40kQuestPrototype quest)
        => quest.Timer is { DisconnectTimeoutSeconds: > 0 } timer &&
           attempt.IsOpen &&
           attempt.DisconnectDeadline == null &&
           attempt.Deadline != null &&
           !(attempt.Status == Wh40kQuestStatus.ReadyToTurnIn && timer.Until == Wh40kQuestTimerUntil.ObjectivesComplete);

    internal static Wh40kQuestAttempt CompensateCleanShutdown(Wh40kQuestAttempt attempt, Guid currentEpoch,
        DateTime? previousCleanShutdownAt, DateTime now)
    {
        if (!attempt.IsOpen || attempt.LastServerEpoch is not { } previousEpoch || previousEpoch == currentEpoch)
            return attempt;

        if (previousCleanShutdownAt is not { } shutdownAt || now <= shutdownAt)
            return attempt with { LastServerEpoch = currentEpoch };

        var downtime = now - shutdownAt;
        var deadline = attempt.Deadline is { } currentDeadline && currentDeadline > shutdownAt
            ? currentDeadline + downtime
            : attempt.Deadline;
        var disconnect = attempt.DisconnectDeadline is { } currentDisconnect && currentDisconnect > shutdownAt
            ? currentDisconnect + downtime
            : attempt.DisconnectDeadline;

        return attempt with
        {
            Deadline = deadline,
            DisconnectDeadline = disconnect,
            LastServerEpoch = currentEpoch,
        };
    }

    internal static long Period(Wh40kQuestRepeat repeat, DateTime utc)
        => repeat switch
        {
            Wh40kQuestRepeat.Weekly => utc.Date.AddDays(-((int) utc.DayOfWeek + 6) % 7).Ticks,
            Wh40kQuestRepeat.Daily => utc.Ticks,
            _ => 0,
        };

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

    private void RequestWorldRefresh(NetUserId user)
    {
        _nextUpdate = TimeSpan.Zero;
        _taskManager.RunOnMainThread(() =>
        {
            if (_accounts.TryGetValue(user, out var acc) && acc.State != null && acc.Gate.CurrentCount > 0 &&
                TryActor(user, out var session, out var actor))
            {
                UpdateWorld(user, session, actor, acc);
                UpdateNpcMarkers(user, session, actor, acc);
            }
        });
    }

    private sealed class QuestAccount
    {
        public readonly SemaphoreSlim Gate = new(1, 1);
        public Wh40kQuestProgress? State;
        public TimeSpan NextRewardCheck;
        public long JournalRevision = -1;
        public Guid? Tracked;
        public (Guid Attempt, decimal Remainder) DailyHealing;
        public bool UserClearedTracking;
        public Wh40kQuestGuidanceView? LastGuidance;
        public List<Wh40kQuestGuidanceView> LastGuidances = new();
        public List<Wh40kQuestTargetView> LastPersonal = new();
        public List<Wh40kQuestNpcMarker>? LastNpcMarkers;
    }
}
