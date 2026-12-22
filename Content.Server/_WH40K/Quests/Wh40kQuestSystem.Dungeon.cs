using System.Linq;
using System.Threading.Tasks;
using Content.Shared._WH40K.Quests;
using Robust.Shared.Network;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    private readonly Dictionary<Guid, DungeonBattle> _dungeonBattles = new();

    private void InitializeDungeon()
    {
        SubscribeLocalEvent<Wh40kQuestBattleStartedEvent>(OnBattleStarted);
        SubscribeLocalEvent<Wh40kQuestBattleWonEvent>(OnBattleWon);
        SubscribeLocalEvent<Wh40kQuestBattleEndedEvent>(args => _dungeonBattles.Remove(args.Id));
    }

    private void OnBattleStarted(Wh40kQuestBattleStartedEvent args)
    {
        var parties = new Dictionary<NetUserId, Guid>();
        foreach (var user in args.Participants)
        {
            if (_parties.TryGetParty(user, out var party))
                parties[user] = party.Id;
        }

        _dungeonBattles[args.Id] = new DungeonBattle(args.Dungeon, DateTime.UtcNow, parties);
    }

    private void OnBattleWon(Wh40kQuestBattleWonEvent args)
    {
        if (!_dungeonBattles.Remove(args.Id, out var battle) || args.Living.Count == 0)
            return;

        var teamMembers = new Dictionary<Guid, List<NetUserId>>();
        foreach (var user in args.Participants)
        {
            if (!battle.Parties.TryGetValue(user, out var id) || !_parties.TryGetParty(user, out var current) || current.Id != id)
                continue;
            if (!teamMembers.TryGetValue(id, out var members))
                teamMembers.Add(id, members = new List<NetUserId>());
            members.Add(user);
        }

        var eligible = new Dictionary<NetUserId, int>();
        foreach (var members in teamMembers.Values.Where(members => members.Any(args.Living.Contains)))
        {
            foreach (var user in members)
                eligible[user] = members.Count;
        }

        _operations.TrackWork(CreditBattleAsync(args.Id, battle, args.Participants, eligible));
    }

    private async Task CreditBattleAsync(Guid id, DungeonBattle battle, IReadOnlyCollection<NetUserId> participants,
        Dictionary<NetUserId, int> eligible)
    {
        var accounts = participants.Distinct().OrderBy(user => user.UserId)
            .Select(user =>
            {
                if (!_accounts.TryGetValue(user, out var account))
                    _accounts.Add(user, account = new QuestAccount());
                return (User: user, Account: account);
            }).ToArray();
        foreach (var (_, account) in accounts)
            await account.Gate.WaitAsync();

        try
        {
            const int maxAttempts = 3;
            for (var attemptNumber = 0; attemptNumber < maxAttempts; attemptNumber++)
            {
                var changes = new Dictionary<NetUserId, Wh40kQuestProgress>();
                var transitions = new List<(NetUserId User, QuestAccount Account, Guid AttemptId, Wh40kQuestStatus Status, bool StageChanged)>();
                foreach (var (user, account) in accounts)
                {
                    if (_reset.IsResetting(user))
                        continue;

                    if (attemptNumber > 0 || account.State == null)
                        account.State = await _db.LoadWh40kQuestsAsync(user);

                    var attempts = new List<Wh40kQuestAttempt>(account.State.Attempts);
                    for (var index = 0; index < attempts.Count; index++)
                    {
                        var attempt = attempts[index];
                        if (attempt.AcceptedAt > battle.StartedAt || attempt.Status != Wh40kQuestStatus.Active ||
                            !TryStage(attempt, out var quest, out var stage) ||
                            quest.Team is { } team && eligible.GetValueOrDefault(user) < team.MinimumMembers)
                            continue;

                        var goal = stage.Objectives.Find(objective => objective.Type == Wh40kQuestObjectiveType.DungeonBossDefeated &&
                            objective.Dungeon == battle.Dungeon);
                        if (goal != null && WithCredit(attempt, goal, $"{stage.Id}:{goal.Id}:{id:N}") is { } next)
                        {
                            attempts[index] = next;
                            changes[user] = account.State with { Attempts = attempts };
                            if (next.Status != Wh40kQuestStatus.Active || next.StageId != attempt.StageId)
                                transitions.Add((user, account, next.Id, next.Status, next.StageId != attempt.StageId));
                        }
                    }
                }

                if (changes.Count == 0)
                    return;

                if (changes.Keys.Any(user => _reset.IsResetting(user)))
                    continue;

                if (!await _db.SaveWh40kQuestBattleAsync(changes))
                    continue;

                foreach (var (user, account) in accounts)
                {
                    if (!changes.TryGetValue(user, out var state))
                        continue;
                    account.State = state with { Revision = state.Revision + 1 };
                    SendJournal(user, account);
                }

                foreach (var (user, account, attemptId, status, stageChanged) in transitions)
                {
                    if (status is Wh40kQuestStatus.Completed or Wh40kQuestStatus.ReadyToTurnIn)
                    {
                        ClearWorld(user, attemptId);
                        if (status == Wh40kQuestStatus.Completed)
                            account.NextRewardCheck = TimeSpan.Zero;
                    }
                    else if (stageChanged)
                    {
                        ClearWorld(user, attemptId, keepAttemptLoans: true);
                    }
                }
                return;
            }

            Log.Warning($"Quest credit for dungeon battle {id} conflicted {maxAttempts} times.");
        }
        catch (Exception exception)
        {
            Log.Error($"Quest credit for dungeon battle {id} failed: {exception}");
        }
        finally
        {
            foreach (var (_, account) in accounts)
                account.Gate.Release();
        }
    }

    private sealed record DungeonBattle(string Dungeon, DateTime StartedAt, Dictionary<NetUserId, Guid> Parties);
}

public sealed class Wh40kQuestBattleStartedEvent(Guid id, string dungeon, IReadOnlyCollection<NetUserId> participants) : EntityEventArgs
{
    public Guid Id { get; } = id;
    public string Dungeon { get; } = dungeon;
    public IReadOnlyCollection<NetUserId> Participants { get; } = participants;
}

public sealed class Wh40kQuestBattleWonEvent(Guid id, IReadOnlyCollection<NetUserId> participants, HashSet<NetUserId> living) : EntityEventArgs
{
    public Guid Id { get; } = id;
    public IReadOnlyCollection<NetUserId> Participants { get; } = participants;
    public HashSet<NetUserId> Living { get; } = living;
}

public sealed class Wh40kQuestBattleEndedEvent(Guid id) : EntityEventArgs
{
    public Guid Id { get; } = id;
}
