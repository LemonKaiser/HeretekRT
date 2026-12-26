using System.Linq;
using Content.Shared._WH40K.Quests;

namespace Content.Client._WH40K.Quests;

/// <summary>
/// The journal owns tracking. The server sends coordinates independently and only when they change,
/// so retain a target update even if its journal entry hasn't arrived yet.
/// </summary>
internal sealed class Wh40kQuestClientView
{
    private IReadOnlyList<Wh40kQuestGuidanceView> _targets = [];
    private DateTime _sentUtc;
    private TimeSpan _receivedAt;
    private IReadOnlyList<Wh40kQuestJournalEntry> _entries = [];

    public int Count => _entries.Count;
    public (int Active, int Ready) Counts { get; private set; }
    public Guid? Tracked { get; private set; }
    public IReadOnlyList<Wh40kQuestGuidanceView> Guidances =>
        _targets.Count > 0 && _targets[0].Id == Tracked ? _targets : [];

    public void ApplyJournal(Wh40kQuestJournalEvent journal, TimeSpan realTime)
    {
        _entries = journal.Entries;
        Counts = (_entries.Count(IsActive), _entries.Count(e => e.Status == Wh40kQuestStatus.ReadyToTurnIn));
        Tracked = journal.TrackedAttempt is { } id && _entries.Any(entry => entry.Attempt == id && entry.CanTrack)
            ? id
            : null;
        _sentUtc = journal.SentUtc;
        _receivedAt = realTime;
    }

    public void ApplyTargets(Wh40kQuestTargetViewEvent targets)
    {
        _targets = targets.Guidances is { Count: > 0 } multiple
            ? multiple
            : targets.Guidance is { } single ? new[] { single } : [];
    }

    public void ToggleTracking(Guid attempt)
    {
        Tracked = Tracked == attempt ? null : attempt;
        _targets = [];
    }

    public static bool IsActive(Wh40kQuestJournalEntry entry)
        => entry.Status is Wh40kQuestStatus.Active or Wh40kQuestStatus.ReadyToTurnIn;

    // Count both tabs without copying the entire history to reverse it.
    public List<Wh40kQuestJournalEntry> GetRows(bool archive, int archiveLimit, out int activeCount)
    {
        var rows = new List<Wh40kQuestJournalEntry>();
        activeCount = 0;
        for (var i = _entries.Count - 1; i >= 0; i--)
        {
            var entry = _entries[i];
            if (IsActive(entry))
            {
                activeCount++;
                if (!archive)
                    rows.Add(entry);
            }
            else if (archive && rows.Count < archiveLimit)
                rows.Add(entry);
        }

        return rows;
    }

    // Local wall-clock corrections must not move a countdown between server updates.
    public TimeSpan Remaining(DateTime deadline, TimeSpan realTime)
    {
        var remaining = deadline - _sentUtc - (realTime - _receivedAt);
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }
}
