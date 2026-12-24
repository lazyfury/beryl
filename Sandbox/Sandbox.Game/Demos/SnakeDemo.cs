using System.Numerics;
using Engine.Assets;
using Engine.Audio;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;
using Engine.Text;

namespace Sandbox.Game.Demos;

/// <summary>
/// Classic Snake arcade demo rendered in screen space: 24x16 grid, arrow/WASD steering with a
/// two-turn input queue, speed ramping with score, pause/restart and ready/paused/game-over overlays.
/// </summary>
internal sealed class SnakeDemo : IDemo
{
    private const string FontPath = "Assets/Fonts/Lato-Regular.ttf";
    private const int Columns = 24;
    private const int Rows = 16;
    private const float HudHeight = 54f;
    private const float FooterHeight = 28f;
    private const int StartLength = 4;

    private readonly List<GridCell> _snake = [];
    private readonly Queue<Direction> _directionQueue = new();

    private IGraphicsDevice? _device;
    private ILogger? _logger;
    private TextRenderer? _textRenderer;
    private AssetHandle<FontFace>? _fontHandle;
    private ScreenTextCache? _screenText;
    private Random _random = new(20261224);
    private GridCell _food;
    private Direction _direction = Direction.Right;
    private SnakeState _state = SnakeState.Ready;
    private int _score;
    private int _bestScore;
    private float _elapsed;
    private float _stepAccumulator;
    private float _frameAccumulator;
    private int _frameSamples;

    public string Name => "snake";

    public string Controls => "Snake demo: arrows/WASD turn, Space/Enter start, P/Space pause, R restart, Escape quit.";

    public Scene Scene { get; } = new("SnakeDemo");

    public Camera2D Camera { get; } = new();

    public bool EnableFreeCamera => false;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(logger);

        _device = device;
        _logger = logger;
        _fontHandle = assets.Load<FontFace>(FontPath);
        _textRenderer = new TextRenderer(device, logger);
        _screenText = new ScreenTextCache(_fontHandle.Asset);
        ResetBoard();
        SetState(SnakeState.Ready);
        logger.LogInformation(
            $"Snake demo ready: {Columns}x{Rows} grid, deterministic food stream, arrows/WASD turn, P pause, R restart.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        _elapsed = totalSeconds;

        if (input.WasKeyPressed(Key.R))
        {
            Restart();
            TrackFrame(deltaSeconds);
            return;
        }

        switch (_state)
        {
            case SnakeState.Ready:
                HandleReadyInput(input);
                break;

            case SnakeState.Running:
                HandleRunningInput(input);
                if (_state == SnakeState.Running)
                {
                    Advance(deltaSeconds);
                }

                break;

            case SnakeState.Paused:
                if (input.WasKeyPressed(Key.P) || input.WasKeyPressed(Key.Space))
                {
                    SetState(SnakeState.Running);
                }

                break;

            case SnakeState.GameOver:
            case SnakeState.Won:
                if (input.WasKeyPressed(Key.Enter) || input.WasKeyPressed(Key.Space))
                {
                    Restart();
                }

                break;
        }

        TrackFrame(deltaSeconds);
    }

    public void OnRender3D()
    {
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
    }

    public void OnRenderScreen(Renderer2D renderer, Vector2 viewportSize)
    {
        if (_device is null || _textRenderer is null || _screenText is null ||
            viewportSize.X <= 0f || viewportSize.Y <= 0f)
        {
            return;
        }

        var layout = ComputeLayout(viewportSize);
        var rasterScale = MathF.Max(0.5f, _device.FramebufferHeight / viewportSize.Y);

        renderer.BeginScreen(viewportSize.X, viewportSize.Y);

        try
        {
            DrawBackground(renderer, viewportSize, layout);
            DrawBoard(renderer, viewportSize, layout);
            DrawHud(renderer, viewportSize, layout, rasterScale);
            DrawOverlay(renderer, viewportSize, layout, rasterScale);
        }
        finally
        {
            renderer.End();
        }
    }

    public void OnRenderComplete(Renderer2DStats stats)
    {
    }

    public void Dispose()
    {
        _screenText = null;
        _textRenderer?.Dispose();
        _textRenderer = null;
        _fontHandle?.Dispose();
        _fontHandle = null;
        _device = null;
        _logger = null;
    }

    private void HandleReadyInput(IInputState input)
    {
        if (input.WasKeyPressed(Key.Space) || input.WasKeyPressed(Key.Enter))
        {
            SetState(SnakeState.Running);
            return;
        }

        if (input.WasKeyPressed(Key.Up) || input.WasKeyPressed(Key.W))
        {
            StartWithDirection(Direction.Up);
        }
        else if (input.WasKeyPressed(Key.Down) || input.WasKeyPressed(Key.S))
        {
            StartWithDirection(Direction.Down);
        }
        else if (input.WasKeyPressed(Key.Right) || input.WasKeyPressed(Key.D))
        {
            StartWithDirection(Direction.Right);
        }
        else if (input.WasKeyPressed(Key.Left) || input.WasKeyPressed(Key.A))
        {
            // Initial body extends to the left, so left is the reverse of the starting heading.
            StartWithDirection(Direction.Right);
        }
    }

    private void HandleRunningInput(IInputState input)
    {
        if (input.WasKeyPressed(Key.Up) || input.WasKeyPressed(Key.W))
        {
            QueueTurn(Direction.Up);
        }

        if (input.WasKeyPressed(Key.Down) || input.WasKeyPressed(Key.S))
        {
            QueueTurn(Direction.Down);
        }

        if (input.WasKeyPressed(Key.Left) || input.WasKeyPressed(Key.A))
        {
            QueueTurn(Direction.Left);
        }

        if (input.WasKeyPressed(Key.Right) || input.WasKeyPressed(Key.D))
        {
            QueueTurn(Direction.Right);
        }

        if (input.WasKeyPressed(Key.P) || input.WasKeyPressed(Key.Space))
        {
            SetState(SnakeState.Paused);
        }
    }

    private void StartWithDirection(Direction direction)
    {
        _direction = direction;
        _directionQueue.Clear();
        _stepAccumulator = 0f;
        SetState(SnakeState.Running);
    }

    private void QueueTurn(Direction direction)
    {
        if (_directionQueue.Count >= 2)
        {
            return;
        }

        var last = _direction;

        foreach (var queued in _directionQueue)
        {
            last = queued;
        }

        if (direction == last || IsOpposite(direction, last))
        {
            return;
        }

        _directionQueue.Enqueue(direction);
    }

    private void Advance(float deltaSeconds)
    {
        var clampedDelta = Math.Clamp(deltaSeconds, 0f, 0.1f);
        _stepAccumulator += clampedDelta;
        var interval = StepInterval;
        var steps = 0;

        while (_state == SnakeState.Running && _stepAccumulator >= interval && steps < 4)
        {
            _stepAccumulator -= interval;
            Step();
            interval = StepInterval;
            steps++;
        }

        if (_stepAccumulator > interval)
        {
            _stepAccumulator = 0f;
        }
    }

    private void Step()
    {
        if (_directionQueue.Count > 0)
        {
            _direction = _directionQueue.Dequeue();
        }

        var next = Move(_snake[0], _direction);

        if (next.X < 0 || next.X >= Columns || next.Y < 0 || next.Y >= Rows)
        {
            EndGame();
            return;
        }

        var eating = next == _food;

        for (var index = 0; index < _snake.Count; index++)
        {
            if (!eating && index == _snake.Count - 1)
            {
                continue;
            }

            if (_snake[index] == next)
            {
                EndGame();
                return;
            }
        }

        _snake.Insert(0, next);

        if (eating)
        {
            _score += 10;

            if (_score > _bestScore)
            {
                _bestScore = _score;
            }

            if (_snake.Count >= Columns * Rows)
            {
                _stepAccumulator = 0f;
                SetState(SnakeState.Won);
                return;
            }

            SpawnFood();
        }
        else
        {
            _snake.RemoveAt(_snake.Count - 1);
        }
    }

    private void EndGame()
    {
        _stepAccumulator = 0f;
        SetState(SnakeState.GameOver);
    }

    private void Restart()
    {
        ResetBoard();
        SetState(SnakeState.Running);
    }

    private void ResetBoard()
    {
        _snake.Clear();
        _directionQueue.Clear();

        var startY = Rows / 2;
        var headX = Columns / 3;

        for (var index = 0; index < StartLength; index++)
        {
            _snake.Add(new GridCell(headX - index, startY));
        }

        _direction = Direction.Right;
        _score = 0;
        _stepAccumulator = 0f;
        _random = new Random(20261224);
        SpawnFood();
    }

    private void SpawnFood()
    {
        var attempts = 0;

        while (attempts < 256)
        {
            var candidate = new GridCell(_random.Next(Columns), _random.Next(Rows));

            if (!ContainsSnake(candidate))
            {
                _food = candidate;
                return;
            }

            attempts++;
        }

        for (var y = 0; y < Rows; y++)
        {
            for (var x = 0; x < Columns; x++)
            {
                var candidate = new GridCell(x, y);

                if (!ContainsSnake(candidate))
                {
                    _food = candidate;
                    return;
                }
            }
        }

        _food = new GridCell(-1, -1);
    }

    private bool ContainsSnake(GridCell cell)
    {
        for (var index = 0; index < _snake.Count; index++)
        {
            if (_snake[index] == cell)
            {
                return true;
            }
        }

        return false;
    }

    private void SetState(SnakeState state)
    {
        if (_state == state)
        {
            return;
        }

        _state = state;
        _logger?.LogInformation(
            state switch
            {
                SnakeState.Ready => "Snake ready.",
                SnakeState.Running => $"Snake running (score={_score}, length={_snake.Count}).",
                SnakeState.Paused => "Snake paused.",
                SnakeState.GameOver => $"Snake game over (score={_score}, best={_bestScore}, length={_snake.Count}).",
                SnakeState.Won => $"Snake won! (score={_score}, best={_bestScore}).",
                _ => $"Snake state: {state}.",
            });
    }

    private void TrackFrame(float deltaSeconds)
    {
        _frameAccumulator += deltaSeconds;
        _frameSamples++;

        if (_frameSamples < 30)
        {
            return;
        }

        var averageMilliseconds = _frameAccumulator / _frameSamples * 1000f;
        _logger?.LogInformation(
            $"Snake stats: state={_state}, score={_score}, best={_bestScore}, length={_snake.Count}, " +
            $"food=({_food.X},{_food.Y}), grid={Columns}x{Rows}, avgFrame={averageMilliseconds:0.00} ms.");
        _frameAccumulator = 0f;
        _frameSamples = 0;
    }

    private static void DrawBackground(Renderer2D renderer, Vector2 viewportSize, SnakeLayout layout)
    {
        ArcadeScreen.FillRect(renderer, viewportSize.Y, 0f, 0f, viewportSize.X, viewportSize.Y, Color.FromBytes(10, 14, 26));

        // Subtle top glow strip behind the HUD.
        ArcadeScreen.FillRect(
            renderer,
            viewportSize.Y,
            0f,
            0f,
            viewportSize.X,
            HudHeight,
            Color.FromBytes(14, 20, 34));

        ArcadeScreen.FillRect(
            renderer,
            viewportSize.Y,
            layout.BoardX - 6f,
            layout.BoardY - 6f,
            layout.BoardWidth + 12f,
            layout.BoardHeight + 12f,
            Color.FromBytes(38, 62, 92));

        ArcadeScreen.FillRect(
            renderer,
            viewportSize.Y,
            layout.BoardX,
            layout.BoardY,
            layout.BoardWidth,
            layout.BoardHeight,
            Color.FromBytes(14, 22, 38));
    }

    private void DrawBoard(Renderer2D renderer, Vector2 viewportSize, SnakeLayout layout)
    {
        var cell = layout.CellSize;

        for (var y = 0; y < Rows; y++)
        {
            for (var x = 0; x < Columns; x++)
            {
                if (((x + y) & 1) == 0)
                {
                    ArcadeScreen.FillRect(
                        renderer,
                        viewportSize.Y,
                        layout.BoardX + (x * cell),
                        layout.BoardY + (y * cell),
                        cell,
                        cell,
                        Color.FromBytes(19, 30, 50));
                }
            }
        }

        DrawFood(renderer, viewportSize, layout);

        for (var index = _snake.Count - 1; index >= 0; index--)
        {
            var segment = _snake[index];
            var inset = MathF.Max(1f, cell * 0.08f);
            var x = layout.BoardX + (segment.X * cell) + inset;
            var y = layout.BoardY + (segment.Y * cell) + inset;
            var size = cell - (inset * 2f);
            var t = _snake.Count > 1 ? index / (float)(_snake.Count - 1) : 0f;
            var color = index == 0
                ? Color.FromBytes(150, 255, 200)
                : ArcadeScreen.Lerp(Color.FromBytes(84, 222, 154), Color.FromBytes(36, 142, 112), t);

            ArcadeScreen.FillRect(renderer, viewportSize.Y, x, y, size, size, color);

            if (index == 0)
            {
                DrawEyes(renderer, viewportSize, layout, segment, cell);
            }
        }
    }

    private void DrawFood(Renderer2D renderer, Vector2 viewportSize, SnakeLayout layout)
    {
        if (_food.X < 0 || _food.Y < 0)
        {
            return;
        }

        var cell = layout.CellSize;
        var pulse = 0.5f + (0.5f * MathF.Sin(_elapsed * 5.5f));
        var inset = cell * (0.24f - (0.05f * pulse));
        var x = layout.BoardX + (_food.X * cell) + inset;
        var y = layout.BoardY + (_food.Y * cell) + inset;
        var size = cell - (inset * 2f);

        ArcadeScreen.FillRect(renderer, viewportSize.Y, x, y, size, size, Color.FromBytes(255, 92, 104));

        var highlight = MathF.Max(2f, size * 0.28f);
        ArcadeScreen.FillRect(
            renderer,
            viewportSize.Y,
            x + (size * 0.18f),
            y + (size * 0.18f),
            highlight,
            highlight,
            Color.FromBytes(255, 205, 190));
    }

    private void DrawEyes(Renderer2D renderer, Vector2 viewportSize, SnakeLayout layout, GridCell head, float cell)
    {
        var (dx, dy) = DirectionVector(_direction);
        var cellX = layout.BoardX + (head.X * cell);
        var cellY = layout.BoardY + (head.Y * cell);
        var center = new Vector2(
            cellX + (cell * 0.5f) + (dx * cell * 0.18f),
            cellY + (cell * 0.5f) + (dy * cell * 0.18f));
        var side = new Vector2(-dy, dx) * (cell * 0.2f);
        var eyeSize = MathF.Max(1.5f, cell * 0.14f);

        for (var sign = -1; sign <= 1; sign += 2)
        {
            var eye = center + (side * sign);
            ArcadeScreen.FillRect(
                renderer,
                viewportSize.Y,
                eye.X - (eyeSize * 0.5f),
                eye.Y - (eyeSize * 0.5f),
                eyeSize,
                eyeSize,
                Color.FromBytes(10, 26, 24));
        }
    }

    private void DrawHud(Renderer2D renderer, Vector2 viewportSize, SnakeLayout layout, float rasterScale)
    {
        var text = _screenText!;
        var textRenderer = _textRenderer!;

        text.DrawLeft(
            textRenderer,
            renderer,
            "SNAKE",
            layout.BoardX,
            11f,
            22f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(126, 246, 190));

        var stats = $"SCORE {_score:0000}   BEST {_bestScore:0000}   LEN {_snake.Count:00}";
        text.DrawRight(
            textRenderer,
            renderer,
            stats,
            layout.BoardX + layout.BoardWidth,
            18f,
            12.5f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(212, 226, 246));

        var hint = "Arrows / WASD turn   ·   P pause   ·   R restart   ·   Esc quit";
        text.DrawCentered(
            textRenderer,
            renderer,
            hint,
            viewportSize.X * 0.5f,
            viewportSize.Y - 19f,
            10.5f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(126, 146, 176));
    }

    private void DrawOverlay(Renderer2D renderer, Vector2 viewportSize, SnakeLayout layout, float rasterScale)
    {
        if (_state == SnakeState.Running)
        {
            return;
        }

        var overlayWidth = MathF.Min(MathF.Max(180f, layout.BoardWidth - 28f), 390f);
        var overlayHeight = 122f;
        var overlayX = layout.BoardX + ((layout.BoardWidth - overlayWidth) * 0.5f);
        var overlayY = layout.BoardY + ((layout.BoardHeight - overlayHeight) * 0.5f);
        var centerX = overlayX + (overlayWidth * 0.5f);

        ArcadeScreen.FillRect(renderer, viewportSize.Y, overlayX, overlayY, overlayWidth, overlayHeight, Color.FromBytes(8, 13, 24));
        ArcadeScreen.StrokeRect(renderer, viewportSize.Y, overlayX, overlayY, overlayWidth, overlayHeight, 2f, Color.FromBytes(70, 112, 146));

        var text = _screenText!;
        var textRenderer = _textRenderer!;

        switch (_state)
        {
            case SnakeState.Ready:
                text.DrawCentered(textRenderer, renderer, "SNAKE", centerX, overlayY + 14f, 22f, rasterScale, viewportSize.Y, Color.FromBytes(140, 250, 196));
                text.DrawCentered(textRenderer, renderer, "Press SPACE / ENTER or an arrow key to start", centerX, overlayY + 52f, 12f, rasterScale, viewportSize.Y, Color.FromBytes(224, 234, 248));
                text.DrawCentered(textRenderer, renderer, "Eat the glowing food, avoid walls and your own tail", centerX, overlayY + 76f, 10.5f, rasterScale, viewportSize.Y, Color.FromBytes(156, 176, 202));
                break;

            case SnakeState.Paused:
                text.DrawCentered(textRenderer, renderer, "PAUSED", centerX, overlayY + 22f, 24f, rasterScale, viewportSize.Y, Color.FromBytes(255, 214, 120));
                text.DrawCentered(textRenderer, renderer, "Press P or SPACE to resume", centerX, overlayY + 66f, 12.5f, rasterScale, viewportSize.Y, Color.FromBytes(224, 234, 248));
                break;

            case SnakeState.GameOver:
                text.DrawCentered(textRenderer, renderer, "GAME OVER", centerX, overlayY + 18f, 23f, rasterScale, viewportSize.Y, Color.FromBytes(255, 120, 130));
                text.DrawCentered(textRenderer, renderer, $"Score {_score}   ·   Best {_bestScore}   ·   Length {_snake.Count}", centerX, overlayY + 58f, 12.5f, rasterScale, viewportSize.Y, Color.FromBytes(226, 234, 248));
                text.DrawCentered(textRenderer, renderer, "Press R / ENTER / SPACE to restart", centerX, overlayY + 84f, 11f, rasterScale, viewportSize.Y, Color.FromBytes(160, 180, 206));
                break;

            case SnakeState.Won:
                text.DrawCentered(textRenderer, renderer, "YOU WIN!", centerX, overlayY + 18f, 23f, rasterScale, viewportSize.Y, Color.FromBytes(140, 250, 196));
                text.DrawCentered(textRenderer, renderer, $"Board filled!   Score {_score}", centerX, overlayY + 58f, 12.5f, rasterScale, viewportSize.Y, Color.FromBytes(226, 234, 248));
                text.DrawCentered(textRenderer, renderer, "Press R / ENTER / SPACE to play again", centerX, overlayY + 84f, 11f, rasterScale, viewportSize.Y, Color.FromBytes(160, 180, 206));
                break;
        }
    }

    private static SnakeLayout ComputeLayout(Vector2 viewportSize)
    {
        var availableWidth = MathF.Max(120f, viewportSize.X - 32f);
        var availableHeight = MathF.Max(120f, viewportSize.Y - HudHeight - FooterHeight - 12f);
        var cell = MathF.Max(6f, MathF.Floor(MathF.Min(availableWidth / Columns, availableHeight / Rows)));
        var boardWidth = cell * Columns;
        var boardHeight = cell * Rows;
        var boardX = (viewportSize.X - boardWidth) * 0.5f;
        var boardY = HudHeight + MathF.Max(0f, (viewportSize.Y - HudHeight - FooterHeight - boardHeight) * 0.5f);
        return new SnakeLayout(cell, boardX, boardY, boardWidth, boardHeight);
    }

    private float StepInterval => MathF.Max(0.065f, 0.16f - ((_score / 10) * 0.006f));

    private static GridCell Move(GridCell cell, Direction direction)
    {
        var (dx, dy) = DirectionVector(direction);
        return new GridCell(cell.X + dx, cell.Y + dy);
    }

    private static (int X, int Y) DirectionVector(Direction direction) => direction switch
    {
        Direction.Up => (0, -1),
        Direction.Right => (1, 0),
        Direction.Down => (0, 1),
        Direction.Left => (-1, 0),
        _ => (0, 0),
    };

    private static bool IsOpposite(Direction first, Direction second) =>
        (first == Direction.Up && second == Direction.Down) ||
        (first == Direction.Down && second == Direction.Up) ||
        (first == Direction.Left && second == Direction.Right) ||
        (first == Direction.Right && second == Direction.Left);

    private readonly record struct GridCell(int X, int Y);

    private readonly record struct SnakeLayout(float CellSize, float BoardX, float BoardY, float BoardWidth, float BoardHeight);

    private enum Direction
    {
        Up,
        Right,
        Down,
        Left,
    }

    private enum SnakeState
    {
        Ready,
        Running,
        Paused,
        GameOver,
        Won,
    }
}
