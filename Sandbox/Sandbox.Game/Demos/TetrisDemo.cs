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
/// Classic Tetris arcade demo rendered in screen space: 10x20 board, 7-bag randomizer, next-piece
/// preview, ghost piece, soft/hard drop, line clears with level/speed progression, pause, restart
/// and ready/paused/game-over overlays.
/// </summary>
internal sealed class TetrisDemo : IDemo
{
    private const string FontPath = "Assets/Fonts/Lato-Regular.ttf";
    private const int Columns = 10;
    private const int Rows = 20;
    private const float HudHeight = 46f;
    private const int SeedBase = 20261224;

    private static readonly Color[] BlockColors =
    [
        Color.FromBytes(80, 220, 240),  // I
        Color.FromBytes(246, 220, 90),  // O
        Color.FromBytes(176, 120, 240), // T
        Color.FromBytes(110, 220, 130), // S
        Color.FromBytes(240, 96, 110),  // Z
        Color.FromBytes(90, 140, 240),  // J
        Color.FromBytes(242, 162, 80),  // L
    ];

    private static readonly CellOffset[][][] Shapes = BuildShapes();

    private readonly int[,] _board = new int[Columns, Rows];
    private readonly Queue<TetrominoType> _bag = new();

    private IGraphicsDevice? _device;
    private ILogger? _logger;
    private TextRenderer? _textRenderer;
    private AssetHandle<FontFace>? _fontHandle;
    private ScreenTextCache? _screenText;
    private Random _random = new(SeedBase);
    private int _gameCount;
    private TetrominoType _currentType;
    private TetrominoType _nextType;
    private int _pieceX;
    private int _pieceY;
    private int _pieceRotation;
    private TetrisState _state = TetrisState.Ready;
    private int _score;
    private int _bestScore;
    private int _lines;
    private int _level = 1;
    private float _elapsed;
    private float _dropAccumulator;
    private float _frameAccumulator;
    private int _frameSamples;

    public string Name => "tetris";

    public string Controls => "Tetris demo: Left/Right or A/D move, Up/W or X rotate CW, Z rotate CCW, Down/S soft drop, Space hard drop, P pause, R restart, Space/Enter start, Escape quit.";

    public Scene Scene { get; } = new("TetrisDemo");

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
        ResetGame();
        SetState(TetrisState.Ready);
        logger.LogInformation(
            $"Tetris demo ready: {Columns}x{Rows} board, 7-bag randomizer, next preview, ghost piece, soft/hard drop, line-clearing levels.");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        _elapsed = totalSeconds;

        if (input.WasKeyPressed(Key.R))
        {
            StartNewGame();
            TrackFrame(deltaSeconds);
            return;
        }

        switch (_state)
        {
            case TetrisState.Ready:
                if (input.WasKeyPressed(Key.Space) || input.WasKeyPressed(Key.Enter))
                {
                    StartNewGame();
                }

                break;

            case TetrisState.Running:
                HandleRunningInput(input);

                if (_state == TetrisState.Running)
                {
                    AdvanceGravity(deltaSeconds, input);
                }

                break;

            case TetrisState.Paused:
                if (input.WasKeyPressed(Key.P) || input.WasKeyPressed(Key.Space))
                {
                    SetState(TetrisState.Running);
                }

                break;

            case TetrisState.GameOver:
                if (input.WasKeyPressed(Key.Enter) || input.WasKeyPressed(Key.Space))
                {
                    StartNewGame();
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
            DrawPiece(renderer, viewportSize, layout);
            DrawPanel(renderer, viewportSize, layout, rasterScale);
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

    private void HandleRunningInput(IInputState input)
    {
        if (input.WasKeyPressed(Key.P))
        {
            SetState(TetrisState.Paused);
            return;
        }

        if (input.WasKeyPressed(Key.Left) || input.WasKeyPressed(Key.A))
        {
            TryMove(-1);
        }

        if (input.WasKeyPressed(Key.Right) || input.WasKeyPressed(Key.D))
        {
            TryMove(1);
        }

        if (input.WasKeyPressed(Key.Up) || input.WasKeyPressed(Key.W) || input.WasKeyPressed(Key.X))
        {
            TryRotate(1);
        }

        if (input.WasKeyPressed(Key.Z))
        {
            TryRotate(-1);
        }

        if (input.WasKeyPressed(Key.Space))
        {
            HardDrop();
        }
    }

    private void AdvanceGravity(float deltaSeconds, IInputState input)
    {
        var softDrop = input.IsKeyDown(Key.Down) || input.IsKeyDown(Key.S);
        var interval = softDrop ? MathF.Min(0.045f, GravityInterval) : GravityInterval;
        _dropAccumulator += Math.Clamp(deltaSeconds, 0f, 0.1f);
        var steps = 0;

        while (_state == TetrisState.Running && _dropAccumulator >= interval && steps < 4)
        {
            _dropAccumulator -= interval;

            if (CanPlace(_pieceX, _pieceY + 1, _pieceRotation))
            {
                _pieceY++;

                if (softDrop)
                {
                    AddScore(1);
                }
            }
            else
            {
                _dropAccumulator = 0f;
                LockPiece();
                break;
            }

            interval = softDrop ? MathF.Min(0.045f, GravityInterval) : GravityInterval;
            steps++;
        }

        if (_state == TetrisState.Running && _dropAccumulator > interval)
        {
            _dropAccumulator = 0f;
        }
    }

    private void TryMove(int dx)
    {
        if (CanPlace(_pieceX + dx, _pieceY, _pieceRotation))
        {
            _pieceX += dx;
        }
    }

    private void TryRotate(int direction)
    {
        var nextRotation = (_pieceRotation + direction + 4) % 4;

        if (_currentType == TetrominoType.O)
        {
            _pieceRotation = nextRotation;
            return;
        }

        int[] kicksX = [0, -1, 1, -2, 2, 0, 0];
        int[] kicksY = [0, 0, 0, 0, 0, -1, 1];

        for (var kickIndex = 0; kickIndex < kicksX.Length; kickIndex++)
        {
            var targetX = _pieceX + kicksX[kickIndex];
            var targetY = _pieceY + kicksY[kickIndex];

            if (CanPlace(targetX, targetY, nextRotation))
            {
                _pieceRotation = nextRotation;
                _pieceX = targetX;
                _pieceY = targetY;
                return;
            }
        }
    }

    private void HardDrop()
    {
        var distance = 0;

        while (CanPlace(_pieceX, _pieceY + 1, _pieceRotation))
        {
            _pieceY++;
            distance++;
        }

        if (distance > 0)
        {
            AddScore(distance * 2);
        }

        _dropAccumulator = 0f;
        LockPiece();
    }

    private bool CanPlace(int pieceX, int pieceY, int rotation)
    {
        var cells = Shapes[(int)_currentType][rotation];

        for (var index = 0; index < cells.Length; index++)
        {
            var x = pieceX + cells[index].X;
            var y = pieceY + cells[index].Y;

            if (x < 0 || x >= Columns || y >= Rows)
            {
                return false;
            }

            if (y >= 0 && _board[x, y] != 0)
            {
                return false;
            }
        }

        return true;
    }

    private void LockPiece()
    {
        var cells = Shapes[(int)_currentType][_pieceRotation];
        var aboveTop = false;

        for (var index = 0; index < cells.Length; index++)
        {
            var x = _pieceX + cells[index].X;
            var y = _pieceY + cells[index].Y;

            if (y < 0)
            {
                aboveTop = true;
                continue;
            }

            if (y < Rows && x >= 0 && x < Columns)
            {
                _board[x, y] = (int)_currentType + 1;
            }
        }

        if (aboveTop)
        {
            EndGame();
            return;
        }

        ClearLines();

        var upcoming = _nextType;
        _nextType = NextFromBag();

        if (!SpawnPiece(upcoming))
        {
            EndGame();
        }
    }

    private void ClearLines()
    {
        var cleared = 0;

        for (var y = Rows - 1; y >= 0; y--)
        {
            var full = true;

            for (var x = 0; x < Columns; x++)
            {
                if (_board[x, y] == 0)
                {
                    full = false;
                    break;
                }
            }

            if (!full)
            {
                continue;
            }

            cleared++;

            for (var row = y; row > 0; row--)
            {
                for (var x = 0; x < Columns; x++)
                {
                    _board[x, row] = _board[x, row - 1];
                }
            }

            for (var x = 0; x < Columns; x++)
            {
                _board[x, 0] = 0;
            }

            y++;
        }

        if (cleared == 0)
        {
            return;
        }

        var levelAtClear = _level;
        _lines += cleared;
        _level = 1 + (_lines / 10);
        var points = cleared switch
        {
            1 => 100,
            2 => 300,
            3 => 500,
            _ => 800,
        };
        AddScore(points * levelAtClear);
        _logger?.LogInformation(
            $"Tetris cleared {cleared} line(s): score={_score}, lines={_lines}, level={_level}.");
    }

    private void EndGame()
    {
        _dropAccumulator = 0f;
        SetState(TetrisState.GameOver);
    }

    private void StartNewGame()
    {
        ResetGame();
        SetState(TetrisState.Running);
    }

    private void ResetGame()
    {
        Array.Clear(_board);
        _bag.Clear();
        _random = new Random(SeedBase + (_gameCount * 7919));
        _gameCount++;
        _score = 0;
        _lines = 0;
        _level = 1;
        _dropAccumulator = 0f;
        _currentType = NextFromBag();
        _nextType = NextFromBag();

        if (!SpawnPiece(_currentType))
        {
            EndGame();
        }
    }

    private bool SpawnPiece(TetrominoType type)
    {
        _currentType = type;
        _pieceRotation = 0;
        var width = ShapeWidth(type, 0);
        _pieceX = (Columns - width) / 2;
        _pieceY = 0;
        return CanPlace(_pieceX, _pieceY, 0);
    }

    private void AddScore(int points)
    {
        _score += points;

        if (_score > _bestScore)
        {
            _bestScore = _score;
        }
    }

    private TetrominoType NextFromBag()
    {
        if (_bag.Count == 0)
        {
            var types = Enum.GetValues<TetrominoType>();

            for (var index = types.Length - 1; index > 0; index--)
            {
                var swapIndex = _random.Next(index + 1);
                (types[index], types[swapIndex]) = (types[swapIndex], types[index]);
            }

            for (var index = 0; index < types.Length; index++)
            {
                _bag.Enqueue(types[index]);
            }
        }

        return _bag.Dequeue();
    }

    private void SetState(TetrisState state)
    {
        if (_state == state)
        {
            return;
        }

        _state = state;
        _logger?.LogInformation(
            state switch
            {
                TetrisState.Ready => "Tetris ready.",
                TetrisState.Running => $"Tetris running (score={_score}, level={_level}, best={_bestScore}).",
                TetrisState.Paused => "Tetris paused.",
                TetrisState.GameOver => $"Tetris game over (score={_score}, best={_bestScore}, lines={_lines}, level={_level}).",
                _ => $"Tetris state: {state}.",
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
            $"Tetris stats: state={_state}, score={_score}, best={_bestScore}, lines={_lines}, level={_level}, " +
            $"next={_nextType}, board={Columns}x{Rows}, avgFrame={averageMilliseconds:0.00} ms.");
        _frameAccumulator = 0f;
        _frameSamples = 0;
    }

    private static void DrawBackground(Renderer2D renderer, Vector2 viewportSize, TetrisLayout layout)
    {
        ArcadeScreen.FillRect(renderer, viewportSize.Y, 0f, 0f, viewportSize.X, viewportSize.Y, Color.FromBytes(10, 14, 26));
        ArcadeScreen.FillRect(renderer, viewportSize.Y, 0f, 0f, viewportSize.X, HudHeight, Color.FromBytes(14, 20, 34));

        ArcadeScreen.FillRect(
            renderer,
            viewportSize.Y,
            layout.BoardX - 5f,
            layout.BoardY - 5f,
            layout.BoardWidth + 10f,
            layout.BoardHeight + 10f,
            Color.FromBytes(43, 68, 100));

        ArcadeScreen.FillRect(
            renderer,
            viewportSize.Y,
            layout.BoardX,
            layout.BoardY,
            layout.BoardWidth,
            layout.BoardHeight,
            Color.FromBytes(13, 20, 36));

        ArcadeScreen.FillRect(
            renderer,
            viewportSize.Y,
            layout.PanelX - 4f,
            layout.PanelY - 4f,
            layout.PanelWidth + 8f,
            layout.PanelHeight + 8f,
            Color.FromBytes(36, 54, 82));

        ArcadeScreen.FillRect(
            renderer,
            viewportSize.Y,
            layout.PanelX,
            layout.PanelY,
            layout.PanelWidth,
            layout.PanelHeight,
            Color.FromBytes(15, 23, 40));
    }

    private void DrawBoard(Renderer2D renderer, Vector2 viewportSize, TetrisLayout layout)
    {
        var cell = layout.CellSize;
        var gridColor = Color.FromBytes(23, 34, 55);
        var lineThickness = MathF.Max(1f, cell * 0.055f);

        for (var x = 1; x < Columns; x++)
        {
            ArcadeScreen.FillRect(
                renderer,
                viewportSize.Y,
                layout.BoardX + (x * cell) - (lineThickness * 0.5f),
                layout.BoardY,
                lineThickness,
                layout.BoardHeight,
                gridColor);
        }

        for (var y = 1; y < Rows; y++)
        {
            ArcadeScreen.FillRect(
                renderer,
                viewportSize.Y,
                layout.BoardX,
                layout.BoardY + (y * cell) - (lineThickness * 0.5f),
                layout.BoardWidth,
                lineThickness,
                gridColor);
        }

        for (var y = 0; y < Rows; y++)
        {
            for (var x = 0; x < Columns; x++)
            {
                var value = _board[x, y];

                if (value != 0)
                {
                    DrawBlock(
                        renderer,
                        viewportSize.Y,
                        layout.BoardX + (x * cell),
                        layout.BoardY + (y * cell),
                        cell,
                        BlockColors[value - 1]);
                }
            }
        }
    }

    private void DrawPiece(Renderer2D renderer, Vector2 viewportSize, TetrisLayout layout)
    {
        if (_state is TetrisState.Ready or TetrisState.GameOver)
        {
            return;
        }

        var cell = layout.CellSize;
        var cells = Shapes[(int)_currentType][_pieceRotation];
        var ghostY = _pieceY;

        while (CanPlace(_pieceX, ghostY + 1, _pieceRotation))
        {
            ghostY++;
        }

        var color = BlockColors[(int)_currentType];

        if (ghostY != _pieceY)
        {
            var ghostColor = new Color(color.R, color.G, color.B, 0.32f);

            for (var index = 0; index < cells.Length; index++)
            {
                var y = ghostY + cells[index].Y;

                if (y >= 0 && y < Rows)
                {
                    DrawGhostBlock(
                        renderer,
                        viewportSize.Y,
                        layout.BoardX + ((_pieceX + cells[index].X) * cell),
                        layout.BoardY + (y * cell),
                        cell,
                        ghostColor);
                }
            }
        }

        for (var index = 0; index < cells.Length; index++)
        {
            var y = _pieceY + cells[index].Y;

            if (y >= 0 && y < Rows)
            {
                DrawBlock(
                    renderer,
                    viewportSize.Y,
                    layout.BoardX + ((_pieceX + cells[index].X) * cell),
                    layout.BoardY + (y * cell),
                    cell,
                    color);
            }
        }
    }

    private void DrawPanel(Renderer2D renderer, Vector2 viewportSize, TetrisLayout layout, float rasterScale)
    {
        var text = _screenText!;
        var textRenderer = _textRenderer!;
        var leftX = layout.PanelX + 16f;
        var rightX = layout.PanelX + layout.PanelWidth - 16f;

        text.DrawLeft(
            textRenderer,
            renderer,
            "NEXT",
            leftX,
            layout.PanelY + 12f,
            10.5f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(132, 158, 190));

        var boxSize = MathF.Min(layout.PanelWidth - 32f, layout.CellSize * 6.2f);
        var boxX = layout.PanelX + ((layout.PanelWidth - boxSize) * 0.5f);
        var boxY = layout.PanelY + 30f;

        ArcadeScreen.FillRect(renderer, viewportSize.Y, boxX, boxY, boxSize, boxSize, Color.FromBytes(11, 17, 30));
        ArcadeScreen.StrokeRect(renderer, viewportSize.Y, boxX, boxY, boxSize, boxSize, 1.5f, Color.FromBytes(55, 82, 116));

        var previewCells = Shapes[(int)_nextType][0];
        var previewWidth = ShapeWidth(_nextType, 0);
        var previewHeight = ShapeHeight(_nextType, 0);
        var maxDimension = Math.Max(previewWidth, previewHeight);
        var miniCell = MathF.Min(layout.CellSize * 0.78f, (boxSize - 20f) / Math.Max(1, maxDimension));
        var originX = boxX + ((boxSize - (previewWidth * miniCell)) * 0.5f);
        var originY = boxY + ((boxSize - (previewHeight * miniCell)) * 0.5f);

        for (var index = 0; index < previewCells.Length; index++)
        {
            DrawBlock(
                renderer,
                viewportSize.Y,
                originX + (previewCells[index].X * miniCell),
                originY + (previewCells[index].Y * miniCell),
                miniCell,
                BlockColors[(int)_nextType]);
        }

        var rowTop = boxY + boxSize + 12f;
        DrawStat(renderer, viewportSize, text, textRenderer, leftX, rightX, rowTop, "SCORE", $"{_score:000000}", rasterScale, Color.FromBytes(236, 244, 255));
        DrawStat(renderer, viewportSize, text, textRenderer, leftX, rightX, rowTop + 38f, "BEST", $"{_bestScore:000000}", rasterScale, Color.FromBytes(160, 210, 246));
        DrawStat(renderer, viewportSize, text, textRenderer, leftX, rightX, rowTop + 76f, "LINES", $"{_lines:000}", rasterScale, Color.FromBytes(140, 240, 186));
        DrawStat(renderer, viewportSize, text, textRenderer, leftX, rightX, rowTop + 114f, "LEVEL", $"{_level:00}", rasterScale, Color.FromBytes(255, 210, 124));

        var controlsY = rowTop + 152f;
        var controls =
            "←/→ move   ↑/X rotate\n" +
            "Z rotate CCW   ↓ soft drop\n" +
            "SPACE hard drop   P pause\n" +
            "R restart   ESC quit";
        text.DrawLeft(
            textRenderer,
            renderer,
            controls,
            leftX,
            controlsY,
            9.5f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(126, 148, 178));
    }

    private static void DrawStat(
        Renderer2D renderer,
        Vector2 viewportSize,
        ScreenTextCache text,
        TextRenderer textRenderer,
        float leftX,
        float rightX,
        float y,
        string label,
        string value,
        float rasterScale,
        Color valueColor)
    {
        text.DrawLeft(textRenderer, renderer, label, leftX, y, 9.5f, rasterScale, viewportSize.Y, Color.FromBytes(126, 148, 178));
        text.DrawRight(textRenderer, renderer, value, rightX, y + 10f, 19f, rasterScale, viewportSize.Y, valueColor);
    }

    private void DrawHud(Renderer2D renderer, Vector2 viewportSize, TetrisLayout layout, float rasterScale)
    {
        var text = _screenText!;
        var textRenderer = _textRenderer!;

        text.DrawLeft(
            textRenderer,
            renderer,
            "TETRIS",
            layout.BoardX,
            10f,
            21f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(122, 226, 252));

        var rightEdge = layout.PanelX + layout.PanelWidth;
        text.DrawRight(
            textRenderer,
            renderer,
            "7-bag · ghost · soft/hard drop",
            rightEdge,
            16f,
            10.5f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(126, 148, 178));
    }

    private void DrawOverlay(Renderer2D renderer, Vector2 viewportSize, TetrisLayout layout, float rasterScale)
    {
        if (_state == TetrisState.Running)
        {
            return;
        }

        var totalWidth = (layout.PanelX + layout.PanelWidth) - layout.BoardX;
        var centerX = layout.BoardX + (totalWidth * 0.5f);
        var overlayWidth = MathF.Min(MathF.Max(240f, totalWidth - 16f), 360f);
        var overlayHeight = 130f;
        var overlayX = centerX - (overlayWidth * 0.5f);
        var overlayY = layout.BoardY + ((layout.BoardHeight - overlayHeight) * 0.5f);

        ArcadeScreen.FillRect(renderer, viewportSize.Y, overlayX, overlayY, overlayWidth, overlayHeight, Color.FromBytes(8, 13, 24));
        ArcadeScreen.StrokeRect(renderer, viewportSize.Y, overlayX, overlayY, overlayWidth, overlayHeight, 2f, Color.FromBytes(70, 112, 146));

        var text = _screenText!;
        var textRenderer = _textRenderer!;

        switch (_state)
        {
            case TetrisState.Ready:
                text.DrawCentered(textRenderer, renderer, "TETRIS", centerX, overlayY + 14f, 24f, rasterScale, viewportSize.Y, Color.FromBytes(122, 226, 252));
                text.DrawCentered(textRenderer, renderer, "Press SPACE / ENTER to start", centerX, overlayY + 54f, 12.5f, rasterScale, viewportSize.Y, Color.FromBytes(228, 236, 250));
                text.DrawCentered(textRenderer, renderer, "←/→ move  ·  ↑/X rotate  ·  Z CCW  ·  ↓ soft drop", centerX, overlayY + 80f, 10f, rasterScale, viewportSize.Y, Color.FromBytes(156, 176, 202));
                text.DrawCentered(textRenderer, renderer, "SPACE hard drop  ·  P pause  ·  R restart  ·  ESC quit", centerX, overlayY + 100f, 10f, rasterScale, viewportSize.Y, Color.FromBytes(156, 176, 202));
                break;

            case TetrisState.Paused:
                text.DrawCentered(textRenderer, renderer, "PAUSED", centerX, overlayY + 24f, 24f, rasterScale, viewportSize.Y, Color.FromBytes(255, 214, 120));
                text.DrawCentered(textRenderer, renderer, "Press P or SPACE to resume", centerX, overlayY + 72f, 12.5f, rasterScale, viewportSize.Y, Color.FromBytes(226, 236, 250));
                break;

            case TetrisState.GameOver:
                text.DrawCentered(textRenderer, renderer, "GAME OVER", centerX, overlayY + 18f, 23f, rasterScale, viewportSize.Y, Color.FromBytes(255, 120, 130));
                text.DrawCentered(textRenderer, renderer, $"Score {_score}   ·   Lines {_lines}   ·   Level {_level}", centerX, overlayY + 58f, 12.5f, rasterScale, viewportSize.Y, Color.FromBytes(228, 236, 250));
                text.DrawCentered(textRenderer, renderer, "Press R / ENTER / SPACE to restart", centerX, overlayY + 86f, 11f, rasterScale, viewportSize.Y, Color.FromBytes(160, 180, 206));
                break;
        }
    }

    private static void DrawBlock(
        Renderer2D renderer,
        float screenHeight,
        float x,
        float y,
        float cell,
        Color color)
    {
        var inset = MathF.Max(0.75f, cell * 0.06f);
        var size = cell - (inset * 2f);
        var left = x + inset;
        var top = y + inset;

        ArcadeScreen.FillRect(renderer, screenHeight, left, top, size, size, color);

        var highlight = MathF.Max(1f, size * 0.28f);
        var lighter = ArcadeScreen.Lerp(color, Color.White, 0.32f);
        ArcadeScreen.FillRect(renderer, screenHeight, left + 1f, top + 1f, size * 0.5f, highlight, lighter);
        ArcadeScreen.FillRect(renderer, screenHeight, left + 1f, top + 1f, highlight, size - 2f, lighter);
    }

    private static void DrawGhostBlock(
        Renderer2D renderer,
        float screenHeight,
        float x,
        float y,
        float cell,
        Color color)
    {
        var inset = MathF.Max(1.5f, cell * 0.12f);
        ArcadeScreen.FillRect(renderer, screenHeight, x + inset, y + inset, cell - (inset * 2f), cell - (inset * 2f), color);
    }

    private static TetrisLayout ComputeLayout(Vector2 viewportSize)
    {
        var availableHeight = MathF.Max(120f, viewportSize.Y - HudHeight - 16f);
        var maxBoardWidth = MathF.Max(80f, viewportSize.X * 0.48f);
        var cell = MathF.Max(6f, MathF.Floor(MathF.Min(maxBoardWidth / Columns, availableHeight / Rows)));
        var boardWidth = cell * Columns;
        var boardHeight = cell * Rows;
        var gap = MathF.Max(16f, cell * 0.9f);
        var panelWidth = Math.Clamp(viewportSize.X * 0.24f, 150f, 210f);
        var totalWidth = boardWidth + gap + panelWidth;
        var boardX = MathF.Max(12f, (viewportSize.X - totalWidth) * 0.5f);
        var boardY = HudHeight + MathF.Max(0f, (viewportSize.Y - HudHeight - 16f - boardHeight) * 0.5f);
        var panelX = boardX + boardWidth + gap;
        return new TetrisLayout(cell, boardX, boardY, boardWidth, boardHeight, panelX, boardY, panelWidth, boardHeight);
    }

    private float GravityInterval => MathF.Max(0.07f, 0.8f - ((_level - 1) * 0.07f));

    private static int ShapeWidth(TetrominoType type, int rotation)
    {
        var cells = Shapes[(int)type][rotation];
        var max = 0;

        for (var index = 0; index < cells.Length; index++)
        {
            if (cells[index].X > max)
            {
                max = cells[index].X;
            }
        }

        return max + 1;
    }

    private static int ShapeHeight(TetrominoType type, int rotation)
    {
        var cells = Shapes[(int)type][rotation];
        var max = 0;

        for (var index = 0; index < cells.Length; index++)
        {
            if (cells[index].Y > max)
            {
                max = cells[index].Y;
            }
        }

        return max + 1;
    }

    private static CellOffset[][][] BuildShapes()
    {
        var definitions = new (TetrominoType Type, int GridSize, (int X, int Y)[] Base)[]
        {
            (TetrominoType.I, 4, [(0, 0), (1, 0), (2, 0), (3, 0)]),
            (TetrominoType.O, 2, [(0, 0), (1, 0), (0, 1), (1, 1)]),
            (TetrominoType.T, 3, [(1, 0), (0, 1), (1, 1), (2, 1)]),
            (TetrominoType.S, 3, [(1, 0), (2, 0), (0, 1), (1, 1)]),
            (TetrominoType.Z, 3, [(0, 0), (1, 0), (1, 1), (2, 1)]),
            (TetrominoType.J, 3, [(0, 0), (0, 1), (1, 1), (2, 1)]),
            (TetrominoType.L, 3, [(2, 0), (0, 1), (1, 1), (2, 1)]),
        };

        var shapes = new CellOffset[7][][];

        foreach (var (type, gridSize, baseCells) in definitions)
        {
            var rotations = new CellOffset[4][];

            for (var rotation = 0; rotation < 4; rotation++)
            {
                var cells = new (int X, int Y)[baseCells.Length];
                Array.Copy(baseCells, cells, baseCells.Length);

                for (var turn = 0; turn < rotation; turn++)
                {
                    for (var index = 0; index < cells.Length; index++)
                    {
                        var (x, y) = cells[index];
                        cells[index] = (gridSize - 1 - y, x);
                    }
                }

                var minX = int.MaxValue;
                var minY = int.MaxValue;

                for (var index = 0; index < cells.Length; index++)
                {
                    minX = Math.Min(minX, cells[index].X);
                    minY = Math.Min(minY, cells[index].Y);
                }

                var normalized = new CellOffset[cells.Length];

                for (var index = 0; index < cells.Length; index++)
                {
                    normalized[index] = new CellOffset(cells[index].X - minX, cells[index].Y - minY);
                }

                rotations[rotation] = normalized;
            }

            shapes[(int)type] = rotations;
        }

        return shapes;
    }

    private readonly record struct CellOffset(int X, int Y);

    private readonly record struct TetrisLayout(
        float CellSize,
        float BoardX,
        float BoardY,
        float BoardWidth,
        float BoardHeight,
        float PanelX,
        float PanelY,
        float PanelWidth,
        float PanelHeight);

    private enum TetrominoType
    {
        I,
        O,
        T,
        S,
        Z,
        J,
        L,
    }

    private enum TetrisState
    {
        Ready,
        Running,
        Paused,
        GameOver,
    }
}
