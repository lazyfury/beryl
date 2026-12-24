namespace Engine.Scene.Tests;

public class SceneSystemSchedulerTests
{
    [Fact]
    public void Run_DispatchesMatchingPhase_InOrderWithRegistrationTieBreak()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();
        var log = new List<string>();

        scheduler.Add(SceneSystemPhase.VariableUpdate, 10, "Late", _ => log.Add("Late"));
        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "First", _ => log.Add("First"));
        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "Second", _ => log.Add("Second"));
        scheduler.Add(SceneSystemPhase.FixedUpdate, 0, "Fixed", _ => log.Add("Fixed"));

        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f, 1f);

        Assert.Equal(new[] { "First", "Second", "Late" }, log);

        log.Clear();
        scheduler.Run(scene, SceneSystemPhase.FixedUpdate, 0.016f, 1.016f);
        Assert.Equal(new[] { "Fixed" }, log);
    }

    [Fact]
    public void Run_ProvidesScenePhaseAndTimingContext()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene("ContextScene");
        SceneSystemContext? captured = null;

        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "Capture", context => captured = context);
        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.25f, 2.5f);

        Assert.True(captured.HasValue);
        var context = captured.Value;
        Assert.Same(scene, context.Scene);
        Assert.Equal(SceneSystemPhase.VariableUpdate, context.Phase);
        Assert.Equal(0.25f, context.DeltaSeconds);
        Assert.Equal(2.5f, context.TotalSeconds);
        Assert.False(context.IsScenePaused);
    }

    [Fact]
    public void Run_SkipsDisabledAndRemovedSystems()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();
        var log = new List<string>();
        SceneSystemHandle? third = null;

        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "Disabled", _ => log.Add("Disabled"), enabled: false);
        scheduler.Add(SceneSystemPhase.VariableUpdate, 1, "Remover", _ =>
        {
            log.Add("Remover");
            scheduler.Remove(third!);
        });
        third = scheduler.Add(SceneSystemPhase.VariableUpdate, 2, "Third", _ => log.Add("Third"));
        scheduler.Add(SceneSystemPhase.VariableUpdate, 3, "Last", _ => log.Add("Last"));

        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f);

        Assert.Equal(new[] { "Remover", "Last" }, log);
        Assert.False(third.IsRegistered);
        Assert.False(scheduler.Remove(third));
    }

    [Fact]
    public void Run_SnapshotsSystems_AddsDuringDispatchWaitUntilNextRun()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();
        var log = new List<string>();
        var added = false;

        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "Root", _ =>
        {
            log.Add("Root");
            if (!added)
            {
                added = true;
                scheduler.Add(SceneSystemPhase.VariableUpdate, -1, "Dynamic", _ => log.Add("Dynamic"));
            }
        });

        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f);
        Assert.Equal(new[] { "Root" }, log);

        log.Clear();
        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f);
        Assert.Equal(new[] { "Dynamic", "Root" }, log);
    }

    [Fact]
    public void Run_OrderChangesApplyOnNextRun()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();
        var log = new List<string>();

        var first = scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "First", _ => log.Add("First"));
        scheduler.Add(SceneSystemPhase.VariableUpdate, 1, "Second", _ => log.Add("Second"));

        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f);
        Assert.Equal(new[] { "First", "Second" }, log);

        first.Order = 2;
        log.Clear();
        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f);
        Assert.Equal(new[] { "Second", "First" }, log);
    }

    [Fact]
    public void Run_WhenPaused_SkipsSimulationUnlessOptIn_ButRenderAlwaysRuns()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene { IsPaused = true };
        var log = new List<string>();

        scheduler.Add(SceneSystemPhase.FixedUpdate, 0, "Fixed", _ => log.Add("Fixed"));
        scheduler.Add(SceneSystemPhase.FixedUpdate, 1, "FixedAlways", _ => log.Add("FixedAlways"), runWhenPaused: true);
        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "Variable", _ => log.Add("Variable"));
        scheduler.Add(SceneSystemPhase.VariableUpdate, 1, "VariableAlways", _ => log.Add("VariableAlways"), runWhenPaused: true);
        scheduler.Add(SceneSystemPhase.Render, 0, "Render", _ => log.Add("Render"));

        scheduler.Run(scene, SceneSystemPhase.FixedUpdate, 0.016f);
        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.016f);
        scheduler.Run(scene, SceneSystemPhase.Render, 0.016f);

        Assert.Equal(new[] { "FixedAlways", "VariableAlways", "Render" }, log);

        scene.IsPaused = false;
        log.Clear();
        scheduler.Run(scene, SceneSystemPhase.FixedUpdate, 0.016f);
        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.016f);
        scheduler.Run(scene, SceneSystemPhase.Render, 0.016f);
        Assert.Equal(new[] { "Fixed", "FixedAlways", "Variable", "VariableAlways", "Render" }, log);
    }

    [Fact]
    public void Run_ContinuesAfterFailures_ThenThrowsAggregateException()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();
        var log = new List<string>();

        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "BrokenA", _ =>
        {
            log.Add("BrokenA");
            throw new InvalidOperationException("first failure");
        });
        scheduler.Add(SceneSystemPhase.VariableUpdate, 1, "Healthy", _ => log.Add("Healthy"));
        scheduler.Add(SceneSystemPhase.VariableUpdate, 2, "BrokenB", _ =>
        {
            log.Add("BrokenB");
            throw new ArgumentException("second failure");
        });

        var exception = Assert.Throws<AggregateException>(
            () => scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f));

        Assert.Equal(new[] { "BrokenA", "Healthy", "BrokenB" }, log);
        Assert.Equal(2, exception.InnerExceptions.Count);
        Assert.IsType<InvalidOperationException>(exception.InnerExceptions[0]);
        Assert.IsType<ArgumentException>(exception.InnerExceptions[1]);
    }

    [Fact]
    public void Run_SingleFailure_RethrowsOriginalException_AndSchedulerRemainsUsable()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();
        var shouldFail = true;
        var healthyRuns = 0;

        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "Flaky", _ =>
        {
            if (shouldFail)
            {
                throw new InvalidOperationException("single failure");
            }
        });
        scheduler.Add(SceneSystemPhase.VariableUpdate, 1, "Healthy", _ => healthyRuns++);

        var exception = Assert.Throws<InvalidOperationException>(
            () => scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f));
        Assert.Equal("single failure", exception.Message);
        Assert.Equal(1, healthyRuns);

        shouldFail = false;
        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f);
        Assert.Equal(2, healthyRuns);
    }

    [Fact]
    public void Run_ReentrantCall_Throws()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();

        scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "Reentrant", _ =>
            scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f));

        var exception = Assert.Throws<InvalidOperationException>(
            () => scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f));
        Assert.Contains("re-entrantly", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Clear_InvalidatesHandles_AndStopsDispatch()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();
        var runs = 0;

        var handle = scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "System", _ => runs++);
        Assert.Equal(1, scheduler.Count);

        scheduler.Clear();

        Assert.Equal(0, scheduler.Count);
        Assert.False(handle.IsRegistered);
        Assert.False(scheduler.Remove(handle));

        scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f);
        Assert.Equal(0, runs);
    }

    [Fact]
    public void Remove_RejectsHandleFromAnotherScheduler()
    {
        var first = new SceneSystemScheduler();
        var second = new SceneSystemScheduler();
        var handle = first.Add(SceneSystemPhase.VariableUpdate, 0, "System", _ => { });

        Assert.Throws<InvalidOperationException>(() => second.Remove(handle));
        Assert.True(handle.IsRegistered);
        Assert.Equal(1, first.Count);
    }

    [Fact]
    public void AddAndRun_ValidateArguments()
    {
        var scheduler = new SceneSystemScheduler();
        var scene = new Scene();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => scheduler.Add((SceneSystemPhase)99, 0, "BadPhase", _ => { }));
        Assert.Throws<ArgumentException>(
            () => scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "   ", _ => { }));
        Assert.Throws<ArgumentNullException>(
            () => scheduler.Add(SceneSystemPhase.VariableUpdate, 0, "NullCallback", null!));

        Assert.Throws<ArgumentNullException>(
            () => scheduler.Run(null!, SceneSystemPhase.VariableUpdate, 0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => scheduler.Run(scene, (SceneSystemPhase)99, 0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => scheduler.Run(scene, SceneSystemPhase.VariableUpdate, -0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => scheduler.Run(scene, SceneSystemPhase.VariableUpdate, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => scheduler.Run(scene, SceneSystemPhase.VariableUpdate, 0.1f, float.PositiveInfinity));
    }
}
