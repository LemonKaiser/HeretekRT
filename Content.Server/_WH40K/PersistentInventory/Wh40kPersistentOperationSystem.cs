using System.Linq;
using System.Threading.Tasks;
using Content.Shared.GameTicking;
using Robust.Shared.Asynchronous;

namespace Content.Server._WH40K.PersistentInventory;

/// <summary>Coordinates in-flight merchant and inventory operations with world shutdown.</summary>
public sealed partial class Wh40kPersistentOperationSystem : EntitySystem
{
    [Dependency] private ITaskManager _tasks = default!;

    private readonly HashSet<Task> _pending = new();
    private int _simulationThread;

    public Guid Generation { get; private set; } = Guid.NewGuid();
    public bool IsStopping { get; private set; }

    public override void Initialize()
    {
        base.Initialize();
        _simulationThread = Environment.CurrentManagedThreadId;
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    public override void Shutdown()
    {
        _tasks.BlockWaitOnTask(DrainAsync());
        base.Shutdown();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        Generation = Guid.NewGuid();
        IsStopping = false;
    }

    public void TrackWork(Task task)
    {
        lock (_pending)
            _pending.Add(task);

        _ = task.ContinueWith(completed =>
        {
            lock (_pending)
                _pending.Remove(completed);
        }, TaskScheduler.Default);
    }

    internal async Task DrainAsync()
    {
        IsStopping = true;
        Task pending;
        lock (_pending)
            pending = Task.WhenAll(_pending.ToArray());

        await pending.WaitAsync(TimeSpan.FromSeconds(10));
    }

    internal Task ResumeAfterAbortedDrainAsync() => OnSimulationThread(() => IsStopping = false);

    internal Task OnSimulationThread(Action action)
    {
        // SQLite's synchronous test mode must finish ECS callbacks before returning from the DB command.
        // Production DB workers still marshal through the engine task queue.
        if (Environment.CurrentManagedThreadId == _simulationThread)
        {
            try { action(); return Task.CompletedTask; }
            catch (Exception error) { return Task.FromException(error); }
        }
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _tasks.RunOnMainThread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        });
        return completion.Task;
    }
}
