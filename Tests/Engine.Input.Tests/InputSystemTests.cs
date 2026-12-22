using System.Numerics;
using Engine.Input;

namespace Engine.Input.Tests;

public class InputSystemTests
{
    [Fact]
    public void Constructor_NullSource_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new InputSystem(null!));
    }

    [Fact]
    public void BeforeFirstUpdate_AllInputIsReleased_AndDeltasAreZero()
    {
        var source = new FakeInputSource();
        source.DownKeys.Add(Key.A);
        source.DownButtons.Add(MouseButton.Left);
        source.MousePosition = new Vector2(12f, 34f);
        source.ScrollDelta = new Vector2(1f, 2f);

        var input = new InputSystem(source);

        Assert.False(input.IsKeyDown(Key.A));
        Assert.False(input.WasKeyPressed(Key.A));
        Assert.False(input.WasKeyReleased(Key.A));
        Assert.False(input.IsMouseButtonDown(MouseButton.Left));
        Assert.False(input.WasMouseButtonPressed(MouseButton.Left));
        Assert.False(input.WasMouseButtonReleased(MouseButton.Left));
        Assert.Equal(Vector2.Zero, input.MousePosition);
        Assert.Equal(Vector2.Zero, input.MouseDelta);
        Assert.Equal(Vector2.Zero, input.ScrollDelta);
        Assert.Equal(0, source.ResetCallCount);
    }

    [Fact]
    public void KeyHeldAcrossFrames_IsDown_AndPressedEdgeOnlyOnFirstFrame()
    {
        var source = new FakeInputSource();
        var input = new InputSystem(source);

        source.DownKeys.Add(Key.W);
        input.Update();

        Assert.True(input.IsKeyDown(Key.W));
        Assert.True(input.WasKeyPressed(Key.W));
        Assert.False(input.WasKeyReleased(Key.W));

        input.Update();

        Assert.True(input.IsKeyDown(Key.W));
        Assert.False(input.WasKeyPressed(Key.W));
        Assert.False(input.WasKeyReleased(Key.W));
    }

    [Fact]
    public void KeyReleased_ReportsReleasedEdgeOnce()
    {
        var source = new FakeInputSource();
        var input = new InputSystem(source);

        source.DownKeys.Add(Key.Space);
        input.Update();

        source.DownKeys.Remove(Key.Space);
        input.Update();

        Assert.False(input.IsKeyDown(Key.Space));
        Assert.False(input.WasKeyPressed(Key.Space));
        Assert.True(input.WasKeyReleased(Key.Space));

        input.Update();

        Assert.False(input.IsKeyDown(Key.Space));
        Assert.False(input.WasKeyReleased(Key.Space));
    }

    [Fact]
    public void KeyRepressedAfterRelease_RaisesPressedEdgeAgain()
    {
        var source = new FakeInputSource();
        var input = new InputSystem(source);

        source.DownKeys.Add(Key.A);
        input.Update();
        source.DownKeys.Remove(Key.A);
        input.Update();
        source.DownKeys.Add(Key.A);
        input.Update();

        Assert.True(input.IsKeyDown(Key.A));
        Assert.True(input.WasKeyPressed(Key.A));
        Assert.False(input.WasKeyReleased(Key.A));
    }

    [Fact]
    public void MultipleKeys_TrackIndependentEdges()
    {
        var source = new FakeInputSource();
        var input = new InputSystem(source);

        source.DownKeys.Add(Key.A);
        input.Update();

        source.DownKeys.Add(Key.B);
        input.Update();

        Assert.True(input.IsKeyDown(Key.A));
        Assert.False(input.WasKeyPressed(Key.A));
        Assert.True(input.IsKeyDown(Key.B));
        Assert.True(input.WasKeyPressed(Key.B));

        source.DownKeys.Remove(Key.A);
        input.Update();

        Assert.False(input.IsKeyDown(Key.A));
        Assert.True(input.WasKeyReleased(Key.A));
        Assert.True(input.IsKeyDown(Key.B));
        Assert.False(input.WasKeyReleased(Key.B));
    }

    [Fact]
    public void MouseButtons_TrackEdgesIndependently()
    {
        var source = new FakeInputSource();
        var input = new InputSystem(source);

        source.DownButtons.Add(MouseButton.Left);
        input.Update();

        Assert.True(input.IsMouseButtonDown(MouseButton.Left));
        Assert.True(input.WasMouseButtonPressed(MouseButton.Left));
        Assert.False(input.WasMouseButtonReleased(MouseButton.Left));
        Assert.False(input.IsMouseButtonDown(MouseButton.Right));

        source.DownButtons.Remove(MouseButton.Left);
        source.DownButtons.Add(MouseButton.Right);
        input.Update();

        Assert.False(input.IsMouseButtonDown(MouseButton.Left));
        Assert.True(input.WasMouseButtonReleased(MouseButton.Left));
        Assert.True(input.IsMouseButtonDown(MouseButton.Right));
        Assert.True(input.WasMouseButtonPressed(MouseButton.Right));
    }

    [Fact]
    public void MousePosition_FirstFrameDeltaIsZero_ThenReportsDifference()
    {
        var source = new FakeInputSource { MousePosition = new Vector2(10f, 20f) };
        var input = new InputSystem(source);

        input.Update();

        Assert.Equal(new Vector2(10f, 20f), input.MousePosition);
        Assert.Equal(Vector2.Zero, input.MouseDelta);

        source.MousePosition = new Vector2(15f, 17f);
        input.Update();

        Assert.Equal(new Vector2(15f, 17f), input.MousePosition);
        Assert.Equal(new Vector2(5f, -3f), input.MouseDelta);
    }

    [Fact]
    public void MouseDelta_ZeroWhenPositionDoesNotChange()
    {
        var source = new FakeInputSource { MousePosition = new Vector2(4f, 5f) };
        var input = new InputSystem(source);

        input.Update();
        input.Update();

        Assert.Equal(Vector2.Zero, input.MouseDelta);
    }

    [Fact]
    public void ScrollDelta_IsCapturedAndResetOnNextUpdate()
    {
        var source = new FakeInputSource { ScrollDelta = new Vector2(1f, 2.5f) };
        var input = new InputSystem(source);

        input.Update();

        Assert.Equal(new Vector2(1f, 2.5f), input.ScrollDelta);
        Assert.Equal(1, source.ResetCallCount);

        input.Update();

        Assert.Equal(Vector2.Zero, input.ScrollDelta);
        Assert.Equal(2, source.ResetCallCount);
    }

    [Fact]
    public void Update_ResetsSourceFrameStateExactlyOnce()
    {
        var source = new FakeInputSource();
        var input = new InputSystem(source);

        input.Update();
        input.Update();
        input.Update();

        Assert.Equal(3, source.ResetCallCount);
    }

    [Fact]
    public void UnknownKey_IsAlwaysReleased()
    {
        var source = new FakeInputSource();
        var input = new InputSystem(source);

        input.Update();

        Assert.False(input.IsKeyDown((Key)999));
        Assert.False(input.WasKeyPressed((Key)999));
        Assert.False(input.WasKeyReleased((Key)999));
    }

    private sealed class FakeInputSource : IInputSource
    {
        public HashSet<Key> DownKeys { get; } = new();

        public HashSet<MouseButton> DownButtons { get; } = new();

        public Vector2 MousePosition { get; set; }

        public Vector2 ScrollDelta { get; set; }

        public int ResetCallCount { get; private set; }

        public bool IsKeyDown(Key key) => DownKeys.Contains(key);

        public bool IsMouseButtonDown(MouseButton button) => DownButtons.Contains(button);

        public void ResetFrameState()
        {
            ResetCallCount++;
            ScrollDelta = Vector2.Zero;
        }

        public void Dispose()
        {
        }
    }
}
