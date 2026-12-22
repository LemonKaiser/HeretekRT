using System.Linq;
using System.Threading.Tasks;
using Content.Server._WH40K.Localizations;
using Content.Server._WH40K.Progression;
using Content.Server.Cargo.Systems;
using Content.Shared._WH40K.Npcs;
using Content.Shared._WH40K.Quests;
using Content.Shared.Damage;
using Content.Shared.GameTicking;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Components;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    [Dependency] private IRobustRandom _questRandom = default!;
    [Dependency] private WH40KPlayerCultureManager _questCulture = default!;

    private readonly Dictionary<(EntityUid Attacker, EntityUid Victim), TimeSpan> _recentPlayerInflictedDamage = new();
    private readonly Dictionary<EntityUid, (EntityUid Helper, TimeSpan At)> _recentMedicalHelper = new();

    private void InitializeDaily()
    {
        SubscribeLocalEvent<Wh40kCargoPalletSaleCompletedEvent>(OnDailyCargoSale);
        SubscribeLocalEvent<MobStateComponent, DamageChangedEvent>(OnDailyTrackPlayerDamage);
    }

    private void RecordRecentMedicalHelper(EntityUid helper, EntityUid target)
    {
        if (helper == target || !HasComp<ActorComponent>(helper) || HasComp<Wh40kQuestPatientComponent>(target))
            return;

        if (_recentMedicalHelper.Count > 512)
        {
            var cutoff = _timing.CurTime - TimeSpan.FromSeconds(60);
            foreach (var (k, v) in _recentMedicalHelper.ToArray())
            {
                if (v.At < cutoff)
                    _recentMedicalHelper.Remove(k);
            }
        }

        _recentMedicalHelper[target] = (helper, _timing.CurTime);
    }

    private void RollDailyObjectives(
        Wh40kQuestStage stage,
        Dictionary<string, int> rolledCounts,
        List<Wh40kQuestRolledDelivery> rolledDeliveries)
    {
        foreach (var goal in stage.Objectives)
        {
            if (goal.MinCount is { } minC && goal.MaxCount is { } maxC && maxC >= minC)
            {
                var step = Math.Max(1, goal.CountStep);
                var steps = (maxC - minC) / step;
                rolledCounts[goal.Id] = minC + _questRandom.Next(0, steps + 1) * step;
            }

            if (goal.Type == Wh40kQuestObjectiveType.DeliverDynamicItems &&
                goal.DynamicPickCount > 0 &&
                goal.DynamicPool.Count >= goal.DynamicPickCount)
            {
                var pool = goal.DynamicPool.ToList();
                _questRandom.Shuffle(pool);
                foreach (var entry in pool.Take(goal.DynamicPickCount))
                {
                    var count = entry.MaxCount > entry.MinCount
                        ? _questRandom.Next(entry.MinCount, entry.MaxCount + 1)
                        : entry.MinCount;
                    rolledDeliveries.Add(new Wh40kQuestRolledDelivery(goal.Id, entry.Prototype.Id, count, entry.Text.Id));
                }
            }
        }
    }

    public TimeSpan GetCooldownRemaining(NetUserId user, ProtoId<Wh40kQuestPrototype> id)
    {
        if (!TryQuest(id.Id, out var quest) || quest.Repeat != Wh40kQuestRepeat.Daily ||
            !_accounts.TryGetValue(user, out var account) || account.State is not { } state)
            return TimeSpan.Zero;

        var attempts = state.Attempts.Where(a => a.QuestId == id.Id).ToList();
        if (attempts.Any(a => a.IsOpen))
            return TimeSpan.Zero;

        var lastCompleted = attempts.LastOrDefault(a => a.Status == Wh40kQuestStatus.Completed && a.ClosedAt != null);
        if (lastCompleted == null)
            return TimeSpan.Zero;

        var remaining = lastCompleted.ClosedAt!.Value.AddHours(24) - DateTime.UtcNow;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    public bool IsOnCooldown(NetUserId user, ProtoId<Wh40kQuestPrototype> id)
        => GetCooldownRemaining(user, id) > TimeSpan.Zero;

    public string FormatCooldownRemaining(NetUserId user, EntityUid player, ProtoId<Wh40kQuestPrototype> id)
    {
        var rem = GetCooldownRemaining(user, id);
        if (rem <= TimeSpan.Zero)
            return "0";

        return _questCulture.GetPlayerString(player, "wh40k-daily-cooldown-format",
            ("hours", (int) rem.TotalHours),
            ("minutes", rem.Minutes));
    }

    public async Task ClearDailyCooldownsForDebugAsync(NetUserId user)
    {
        await RunAsync(user, async account =>
        {
            var state = account.State!;
            var kept = state.Attempts
                .Where(a => !(TryQuest(a.QuestId, out var q) && q.Repeat == Wh40kQuestRepeat.Daily && !a.IsOpen))
                .ToList();
            if (kept.Count == state.Attempts.Count)
                return false;

            var next = state with { Attempts = kept };
            if (!await _db.SaveWh40kQuestsAsync(user, next))
            {
                account.State = await _db.LoadWh40kQuestsAsync(user);
                return false;
            }

            account.State = next with { Revision = state.Revision + 1 };
            account.JournalRevision = -1;
            return true;
        });
    }

    private Task<bool> CreditAmountAsync(NetUserId user, Guid attemptId, string stageId, string objectiveId, int amount, string creditKey)
    {
        if (amount <= 0)
            return Task.FromResult(false);

        return RunAsync(user, async account =>
        {
            var attempt = account.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active && v.StageId == stageId);
            if (attempt == null || IsExpired(attempt) || attempt.Credits.Contains(creditKey) ||
                !TryStage(attempt, out var quest, out var stage) ||
                stage.Objectives.Find(g => g.Id == objectiveId) is not { } objective)
                return false;

            var targetCount = EffectiveCount(attempt, objective);
            var current = attempt.Progress.GetValueOrDefault(objective.Id);
            if (current >= targetCount)
                return false;

            var nextProgress = Math.Min(targetCount, current + amount);
            var progress = new Dictionary<string, int>(attempt.Progress) { [objective.Id] = nextProgress };
            var credits = new HashSet<string>(attempt.Credits) { creditKey };
            var next = attempt with { Progress = progress, Credits = credits };

            if (StageComplete(stage, next))
            {
                var index = quest.Stages.IndexOf(stage) + 1;
                next = index < quest.Stages.Count
                    ? EnterStage(next, quest, quest.Stages[index])
                    : quest.AutoComplete
                        ? Completed(next with { Deadline = null, DisconnectDeadline = null }, quest)
                        : Ready(next, quest);
            }

            if (!await WriteAsync(user, account, next))
                return false;

            if (!next.IsOpen || next.Status == Wh40kQuestStatus.ReadyToTurnIn)
                ClearWorld(user, attempt.Id);

            if (TryActor(user, out var session, out var actor))
            {
                UpdateWorld(user, session, actor, account);
                UpdateNpcMarkers(user, session, actor, account);
            }

            return true;
        });
    }

    private void OnDailyCargoSale(ref Wh40kCargoPalletSaleCompletedEvent args)
    {
        if (args.Amount <= 0 || !_players.TryGetSessionByEntity(args.Seller, out var session) ||
            !_accounts.TryGetValue(session.UserId, out var account) || account.State == null)
            return;

        foreach (var attempt in account.State.Attempts.Where(a => a.Status == Wh40kQuestStatus.Active).ToArray())
        {
            if (!TryStage(attempt, out _, out var stage))
                continue;

            var goal = stage.Objectives.FirstOrDefault(g =>
                g.Type == Wh40kQuestObjectiveType.SellCargoValue &&
                attempt.Progress.GetValueOrDefault(g.Id) < EffectiveCount(attempt, g));
            if (goal == null)
                continue;

            var key = $"{stage.Id}:{goal.Id}:sale:{Guid.NewGuid():N}";
            _ = CreditAmountAsync(session.UserId, attempt.Id, stage.Id, goal.Id, args.Amount, key);
        }
    }

    private void OnDailyTrackPlayerDamage(EntityUid uid, MobStateComponent component, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased)
        {
            if (args.Origin is not { Valid: true } attacker || attacker == uid ||
                !HasComp<ActorComponent>(attacker))
                return;

            if (_recentPlayerInflictedDamage.Count > 512)
            {
                var cutoff = _timing.CurTime - TimeSpan.FromSeconds(120);
                foreach (var (k, t) in _recentPlayerInflictedDamage.ToArray())
                {
                    if (t < cutoff)
                        _recentPlayerInflictedDamage.Remove(k);
                }
            }

            _recentPlayerInflictedDamage[(attacker, uid)] = _timing.CurTime;
            return;
        }

        if (args.Origin == null &&
            args.DamageDelta != null &&
            !HasComp<Wh40kQuestPatientComponent>(uid) &&
            _recentMedicalHelper.TryGetValue(uid, out var med) &&
            _timing.CurTime - med.At <= TimeSpan.FromSeconds(45) &&
            med.Helper != uid)
        {
            var healed = 0f;
            foreach (var value in args.DamageDelta.DamageDict.Values)
            {
                if (value < 0)
                    healed += -value.Float();
            }

            if (healed > 0f)
                CreditDailyHealing(med.Helper, uid, healed);
        }
    }

    private void OnDailyUsefulHealing(Wh40kUsefulHealingCompletedEvent args)
        => CreditDailyHealing(args.Helper, args.Target, args.HealedDamage);

    private void CreditDailyHealing(EntityUid helper, EntityUid target, float healedDamage)
    {
        if (helper == target || healedDamage <= 0f ||
            HasComp<Wh40kQuestPatientComponent>(target) ||
            !_players.TryGetSessionByEntity(helper, out var session) ||
            !_accounts.TryGetValue(session.UserId, out var account) || account.State == null)
            return;

        if (_recentPlayerInflictedDamage.TryGetValue((helper, target), out var lastHit) &&
            _timing.CurTime - lastHit < TimeSpan.FromSeconds(60))
            return;

        var healed = Math.Max(1, (int) MathF.Round(healedDamage));
        foreach (var attempt in account.State.Attempts.Where(a => a.Status == Wh40kQuestStatus.Active).ToArray())
        {
            if (!TryStage(attempt, out _, out var stage))
                continue;

            var goal = stage.Objectives.FirstOrDefault(g =>
                g.Type == Wh40kQuestObjectiveType.HealDamageTotal &&
                attempt.Progress.GetValueOrDefault(g.Id) < EffectiveCount(attempt, g));
            if (goal == null)
                continue;

            var key = $"{stage.Id}:{goal.Id}:heal:{Guid.NewGuid():N}";
            _ = CreditAmountAsync(session.UserId, attempt.Id, stage.Id, goal.Id, healed, key);
        }
    }

    private bool IsHostileMonsterForPlayer(EntityUid target, EntityUid playerActor)
    {
        if (!TryComp<NpcFactionMemberComponent>(target, out var factions))
            return false;

        foreach (var f in factions.Factions)
        {
            if (_questFactions.IsFactionHostile(f, playerActor))
                return true;

            if (_prototypes.TryIndex<Content.Shared.NPC.Prototypes.NpcFactionPrototype>(f, out var fProto) &&
                TryComp<NpcFactionMemberComponent>(playerActor, out var playerFactions) &&
                playerFactions.Factions.Any(pf => fProto.Hostile.Contains(pf.Id)))
                return true;
        }

        return false;
    }

    private void HandleDailyMonsterKill(MobStateChangedEvent args)
    {
        if (args.Origin is not { Valid: true } origin || origin == args.Target ||
            HasComp<ActorComponent>(args.Target) ||
            HasComp<Wh40kQuestSpawnedComponent>(args.Target) ||
            HasComp<Wh40kNpcProtectionComponent>(args.Target) ||
            !_players.TryGetSessionByEntity(origin, out var session))
            return;

        CreditDailyMonsterKill(session.UserId, origin, args.Target);
    }

    private void HandleDailyMonsterKillFromReport(ref Content.Server.KillTracking.KillReportedEvent args)
    {
        if (args.Suicide ||
            HasComp<ActorComponent>(args.Entity) ||
            HasComp<Wh40kQuestSpawnedComponent>(args.Entity) ||
            HasComp<Wh40kNpcProtectionComponent>(args.Entity))
            return;

        if (args.Primary is Content.Server.KillTracking.KillPlayerSource primary &&
            TryActor(primary.PlayerId, out _, out var primaryActor) &&
            primaryActor != args.Entity)
        {
            CreditDailyMonsterKill(primary.PlayerId, primaryActor, args.Entity);
        }

        if (args.Assist is Content.Server.KillTracking.KillPlayerSource assist &&
            (args.Primary as Content.Server.KillTracking.KillPlayerSource)?.PlayerId != assist.PlayerId &&
            TryActor(assist.PlayerId, out _, out var assistActor) &&
            assistActor != args.Entity)
        {
            CreditDailyMonsterKill(assist.PlayerId, assistActor, args.Entity);
        }
    }

    private void CreditDailyMonsterKill(NetUserId userId, EntityUid killerActor, EntityUid target)
    {
        if (!_accounts.TryGetValue(userId, out var account) || account.State == null ||
            !IsHostileMonsterForPlayer(target, killerActor))
            return;

        foreach (var attempt in account.State.Attempts.Where(a => a.Status == Wh40kQuestStatus.Active).ToArray())
        {
            if (!TryStage(attempt, out _, out var stage))
                continue;

            var goal = stage.Objectives.FirstOrDefault(g =>
                g.Type == Wh40kQuestObjectiveType.DefeatHostileMonsters &&
                attempt.Progress.GetValueOrDefault(g.Id) < EffectiveCount(attempt, g));
            if (goal == null)
                continue;

            var key = $"{stage.Id}:{goal.Id}:kill:{_worldEpoch:N}:{target}";
            _ = CreditAmountAsync(userId, attempt.Id, stage.Id, goal.Id, 1, key);
        }
    }
}
