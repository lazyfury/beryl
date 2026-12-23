using Engine.Core;

namespace Engine.Core.Tests;

public class GameLoopTests
{
    private static readonly TimeSpan Fixed = TimeSpan.FromMilliseconds(100);

    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private static GameLoopOptions Options(int maxCatchUp = 5, int maxFrameDeltaMs = 250) => new()
    {
        FixedTimestep = Fixed,
        MaxCatchUpSteps = maxCatchUp,
        MaxFrameDelta = TimeSpan.FromMilliseconds(maxFrameDeltaMs),
    };

    [Fact]
    public void FirstTick_HasZeroDelta_AndRunsNoFixedUpdates()
    {
        var time = new FakeTimeSource { Elapsed = TimeSpan.FromSeconds(5) };
        var host = new RecordingHost();
        var loop = new GameLoop(host, Options(), time);

        Assert.True(loop.Tick());

        var frame = Assert.Single(host.Updates);
        Assert.Equal(TimeSpan.Zero, frame.DeltaTime);
        Assert.Equal(TimeSpan.Zero, frame.TotalTime);
        Assert.Equal(Fixed, frame.FixedDeltaTime);
        Assert.Equal(0, frame.FixedUpdateCount);
        Assert.Equal(0f, frame.InterpolationAlpha);
        Assert.Empty(host.FixedDeltas);
        Assert.Equal(new[] { "events", "update", "render", "present" }, host.Calls);
        Assert.Equal(frame, loop.CurrentTime);
        Assert.False(loop.IsStopped);
    }

    [Fact]
    public void Tick_RunsFixedUpdatesAccumulatesRemainder_AndReportsAlpha()
    {
        var time = new FakeTimeSource();
        var host = new RecordingHost();
        var loop = new GameLoop(host, Options(), time);

        Assert.True(loop.Tick()); // first frame: delta 0

        time.Elapsed = Ms(250);
        Assert.True(loop.Tick());

        Assert.Equal(2, host.FixedDeltas.Count);
        Assert.All(host.FixedDeltas, delta => Assert.Equal(Fixed, delta));
        Assert.Equal(2, host.Updates[^1].FixedUpdateCount);
        Assert.Equal(Ms(250), host.Updates[^1].DeltaTime);
        Assert.Equal(Ms(250), host.Updates[^1].TotalTime);
        Assert.Equal(0.5f, host.Updates[^1].InterpolationAlpha, 5);
        Assert.Equal(
            ["events", "fixed", "fixed", "update", "render", "present"],
            host.Calls.Skip(4));

        time.Elapsed = Ms(280); // +30 ms -> 80 ms accumulated, no fixed step
        Assert.True(loop.Tick());

        Assert.Equal(2, host.FixedDeltas.Count);
        Assert.Equal(0, host.Updates[^1].FixedUpdateCount);
        Assert.Equal(Ms(280), host.Updates[^1].TotalTime);

        time.Elapsed = Ms(310); // +30 ms -> 110 ms accumulated -> 1 step, 10 ms remainder
        Assert.True(loop.Tick());

        Assert.Equal(3, host.FixedDeltas.Count);
        Assert.Equal(1, host.Updates[^1].FixedUpdateCount);
        Assert.Equal(0.1f, host.Updates[^1].InterpolationAlpha, 5);
        Assert.Equal(Ms(310), host.Updates[^1].TotalTime);
    }

    [Fact]
    public void Tick_ClampsElapsedToMaxFrameDelta()
    {
        var time = new FakeTimeSource();
        var host = new RecordingHost();
        var loop = new GameLoop(host, Options(maxCatchUp: 10, maxFrameDeltaMs: 250), time);

        loop.Tick();
        time.Elapsed = TimeSpan.FromSeconds(10);

        Assert.True(loop.Tick());

        var frame = host.Updates[^1];
        Assert.Equal(Ms(250), frame.DeltaTime);
        Assert.Equal(Ms(250), frame.TotalTime);
        Assert.Equal(2, frame.FixedUpdateCount);
        Assert.Equal(2, host.FixedDeltas.Count);
        Assert.Equal(0.5f, frame.InterpolationAlpha, 5);
    }

    [Fact]
    public void Tick_TreatsNegativeElapsedAsZero()
    {
        var time = new FakeTimeSource { Elapsed = Ms(100) };
        var host = new RecordingHost();
        var loop = new GameLoop(host, Options(), time);

        loop.Tick(); // first frame at 100 ms

        time.Elapsed = Ms(50); // clock goes backwards
        Assert.True(loop.Tick());

        Assert.Equal(TimeSpan.Zero, host.Updates[^1].DeltaTime);
        Assert.Equal(TimeSpan.Zero, host.Updates[^1].TotalTime);
        Assert.Empty(host.FixedDeltas);

        time.Elapsed = Ms(150); // +100 ms since 50 ms -> one fixed step
        Assert.True(loop.Tick());

        Assert.Equal(Ms(100), host.Updates[^1].DeltaTime);
        Assert.Single(host.FixedDeltas);
        Assert.Equal(Ms(100), host.Updates[^1].TotalTime);
    }

    [Fact]
    public void Tick_CapsFixedUpdates_AndDiscardsExcessBacklog()
    {
        var time = new FakeTimeSource();
        var host = new RecordingHost();
        var loop = new GameLoop(host, Options(maxCatchUp: 3, maxFrameDeltaMs: 1000), time);

        loop.Tick();
        time.Elapsed = Ms(1000);

        Assert.True(loop.Tick());

        Assert.Equal(3, host.FixedDeltas.Count);
        Assert.Equal(3, host.Updates[^1].FixedUpdateCount);
        Assert.Equal(0f, host.Updates[^1].InterpolationAlpha);

        time.Elapsed = Ms(1050); // +50 ms; the backlog was discarded, so only 50 ms accumulate
        Assert.True(loop.Tick());

        Assert.Equal(3, host.FixedDeltas.Count);
        Assert.Equal(0, host.Updates[^1].FixedUpdateCount);
        Assert.Equal(0.5f, host.Updates[^1].InterpolationAlpha, 5);
    }

    [Fact]
    public void Tick_StopRequestedDuringEventProcessing_SkipsRestOfFrame()
    {
        var time = new FakeTimeSource();
        var host = new RecordingHost { StopOnProcessEvents = true };
        var loop = new GameLoop(host, Options(), time);

        Assert.False(loop.Tick());
        Assert.True(loop.IsStopped);
        Assert.Equal(new[] { "events" }, host.Calls);
        Assert.Empty(host.FixedDeltas);
        Assert.Empty(host.Updates);
        Assert.Empty(host.Renders);

        // Stopped loops must not invoke the host again.
        Assert.False(loop.Tick());
        Assert.Equal(new[] { "events" }, host.Calls);
    }

    [Fact]
    public void Tick_StopRequestedDuringUpdate_CompletesFrameThenStops()
    {
        var time = new FakeTimeSource();
        var host = new RecordingHost { StopOnUpdate = true };
        var loop = new GameLoop(host, Options(), time);

        Assert.False(loop.Tick());
        Assert.True(loop.IsStopped);
        Assert.Equal(new[] { "events", "update", "render", "present" }, host.Calls);
    }

    [Fact]
    public void Run_ExecutesFramesUntilHostRequestsStop()
    {
        var time = new FakeTimeSource();
        var host = new RecordingHost
        {
            StopAfterUpdates = 3,
            OnPresent = () => time.Elapsed += Ms(16)
        };
        var loop = new GameLoop(host, Options(), time);

        loop.Run();

        Assert.True(loop.IsStopped);
        Assert.Equal(3, host.Updates.Count);
        Assert.Equal(3, host.Renders.Count);
        Assert.Equal(3, host.Calls.Count(call => call == "events"));
        Assert.Equal(3, host.Calls.Count(call => call == "present"));
    }

    [Fact]
    public void Constructor_RejectsInvalidOptions()
    {
        var host = new RecordingHost();
        var time = new FakeTimeSource();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GameLoop(host, new GameLoopOptions { FixedTimestep = TimeSpan.Zero }, time));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GameLoop(host, new GameLoopOptions { FixedTimestep = Ms(-1) }, time));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GameLoop(host, new GameLoopOptions { MaxCatchUpSteps = 0 }, time));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GameLoop(host, new GameLoopOptions { MaxFrameDelta = Ms(-1) }, time));
    }

    [Fact]
    public void Constructor_RejectsNullArguments()
    {
        var host = new RecordingHost();
        var options = Options();
        var time = new FakeTimeSource();

        Assert.Throws<ArgumentNullException>(() => new GameLoop(null!, options, time));
        Assert.Throws<ArgumentNullException>(() => new GameLoop(host, null!, time));
        Assert.Throws<ArgumentNullException>(() => new GameLoop(host, options, null!));
    }

    [Fact]
    public void DefaultOptions_HaveExpectedValues()
    {
        var options = new GameLoopOptions();

        Assert.Equal(TimeSpan.FromSeconds(1.0 / 60.0), options.FixedTimestep);
        Assert.Equal(5, options.MaxCatchUpSteps);
        Assert.Equal(TimeSpan.FromMilliseconds(250), options.MaxFrameDelta);
    }

    private sealed class FakeTimeSource : ITimeSource
    {
        public TimeSpan Elapsed { get; set; }
    }

    private sealed class RecordingHost : IGameLoopHost
    {
        private int _updateCount;

        public List<string> Calls { get; } = [];

        public List<TimeSpan> FixedDeltas { get; } = [];

        public List<GameTime> Updates { get; } = [];

        public List<GameTime> Renders { get; } = [];

        public bool StopOnProcessEvents { get; set; }

        public bool StopOnUpdate { get; set; }

        public int StopAfterUpdates { get; set; } = -1;

        public Action? OnPresent { get; set; }

        public bool IsStopRequested { get; private set; }

        public void ProcessEvents()
        {
            Calls.Add("events");
            if (StopOnProcessEvents)
            {
                IsStopRequested = true;
            }
        }

        public void FixedUpdate(TimeSpan fixedDelta)
        {
            Calls.Add("fixed");
            FixedDeltas.Add(fixedDelta);
        }

        public void Update(GameTime time)
        {
            Calls.Add("update");
            Updates.Add(time);

            _updateCount++;
            if (StopOnUpdate || (StopAfterUpdates >= 0 && _updateCount >= StopAfterUpdates))
            {
                IsStopRequested = true;
            }
        }

        public void Render(GameTime time)
        {
            Calls.Add("render");
            Renders.Add(time);
        }

        public void Present()
        {
            Calls.Add("present");
            OnPresent?.Invoke();
        }
    }
}
