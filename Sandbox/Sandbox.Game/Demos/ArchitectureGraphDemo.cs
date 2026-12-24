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
/// Interactive infinite-canvas node graph describing every engine module and its dependency
/// relationships (matching docs/architecture/module-dependencies.md). Pan by dragging empty canvas
/// or WASD/arrows, zoom with the wheel or +/-; click a node to pin its details, drag nodes to
/// rearrange them, F fits all nodes and H resets the layout. Edges A -> B mean "A depends on B".
/// </summary>
internal sealed class ArchitectureGraphDemo : IDemo
{
    private const string FontPath = "Assets/Fonts/Lato-Regular.ttf";
    private const float NodeWidth = 4.9f;
    private const float ColumnSpacing = 5.9f;
    private const float ColumnGap = 0.42f;
    private const float MinOrthographicSize = 1.8f;
    private const float MaxOrthographicSize = 34f;
    private const float DefaultOrthographicSize = 5.2f;
    private const float WorldTextRasterScale = 96f;

    private readonly List<GraphNode> _nodes = [];
    private readonly List<GraphEdge> _edges = [];
    private readonly List<DetailLine> _detailLines = [];

    private IGraphicsDevice? _device;
    private ILogger? _logger;
    private TextRenderer? _textRenderer;
    private FontFace? _font;
    private AssetHandle<FontFace>? _fontHandle;
    private ScreenTextCache? _screenText;
    private GraphNode? _hoveredNode;
    private GraphNode? _selectedNode;
    private GraphNode? _dragNode;
    private Vector2 _dragOffset;
    private bool _panning;
    private bool _built;
    private Vector2 _viewportSize = new(800f, 600f);
    private float _frameAccumulator;
    private int _frameSamples;

    public string Name => "architecture";

    public string Controls => "Architecture graph demo: drag canvas or WASD/arrows pan, mouse wheel or +/- zoom, click node for details, drag nodes to move, F fit all, H reset layout, Escape quit.";

    public Scene Scene { get; } = new("ArchitectureGraphDemo");

    public Camera2D Camera { get; } = new() { Position = Vector2.Zero, OrthographicSize = DefaultOrthographicSize };

    public bool EnableFreeCamera => false;

    public void Initialize(AssetManager assets, IAudioDevice? audioDevice, IGraphicsDevice device, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(logger);

        _device = device;
        _logger = logger;
        _fontHandle = assets.Load<FontFace>(FontPath);
        _font = _fontHandle.Asset;
        _textRenderer = new TextRenderer(device, logger);
        _screenText = new ScreenTextCache(_font);
        BuildGraph();
        Camera.Position = Vector2.Zero;
        Camera.OrthographicSize = DefaultOrthographicSize;

        logger.LogInformation(
            $"Architecture graph ready: {_nodes.Count} module nodes, {_edges.Count} dependency edges " +
            "(arrows point from dependent to dependency; drag/pan/zoom/hover/select supported).");
    }

    public void OnFixedUpdate(float fixedDeltaSeconds)
    {
    }

    public void OnUpdate(float deltaSeconds, float totalSeconds, IInputState input, Vector2 viewportSize)
    {
        if (!_built || viewportSize.X <= 0f || viewportSize.Y <= 0f)
        {
            return;
        }

        _viewportSize = viewportSize;
        var clampedDelta = Math.Clamp(deltaSeconds, 0f, 0.1f);
        var mouseWorld = Camera.ScreenToWorld(input.MousePosition, viewportSize);
        _hoveredNode = FindNodeAt(mouseWorld);

        HandlePanKeys(clampedDelta, input);
        HandleZoomKeys(input);

        if (input.ScrollDelta.Y != 0f)
        {
            ZoomAt(input.MousePosition, viewportSize, MathF.Pow(0.88f, Math.Clamp(input.ScrollDelta.Y, -6f, 6f)));
            mouseWorld = Camera.ScreenToWorld(input.MousePosition, viewportSize);
            _hoveredNode = FindNodeAt(mouseWorld);
        }

        if (input.WasKeyPressed(Key.F))
        {
            FitView(viewportSize);
            mouseWorld = Camera.ScreenToWorld(input.MousePosition, viewportSize);
            _hoveredNode = FindNodeAt(mouseWorld);
        }

        if (input.WasKeyPressed(Key.H))
        {
            ResetLayout();
            mouseWorld = Camera.ScreenToWorld(input.MousePosition, viewportSize);
            _hoveredNode = FindNodeAt(mouseWorld);
        }

        if (input.WasMouseButtonPressed(MouseButton.Left))
        {
            if (_hoveredNode is not null)
            {
                _selectedNode = _hoveredNode;
                _dragNode = _hoveredNode;
                _dragOffset = _hoveredNode.Position - mouseWorld;
                _panning = false;
            }
            else
            {
                _selectedNode = null;
                _dragNode = null;
                _panning = true;
            }
        }

        if (input.IsMouseButtonDown(MouseButton.Left))
        {
            if (_dragNode is not null)
            {
                _dragNode.Position = mouseWorld + _dragOffset;
                _hoveredNode = _dragNode;
            }
            else if (_panning)
            {
                var worldPerPixel = (Camera.OrthographicSize * 2f) / MathF.Max(1f, viewportSize.Y);
                Camera.Position -= new Vector2(
                    input.MouseDelta.X * worldPerPixel,
                    -input.MouseDelta.Y * worldPerPixel);
                _hoveredNode = null;
            }
        }
        else
        {
            _dragNode = null;
            _panning = false;
        }

        TrackFrame(deltaSeconds);
    }

    public void OnRender3D()
    {
    }

    public void OnRenderWorld(Renderer2D renderer)
    {
        if (!_built || _font is null || _textRenderer is null || _viewportSize.X <= 0f || _viewportSize.Y <= 0f)
        {
            return;
        }

        var aspect = _viewportSize.X / _viewportSize.Y;
        var visibleBounds = Camera.GetVisibleWorldBounds(aspect);
        var pixelsPerWorldUnit = _viewportSize.Y / (Camera.OrthographicSize * 2f);
        var activeNode = _dragNode ?? _hoveredNode ?? _selectedNode;

        DrawGrid(renderer, visibleBounds);
        DrawEdges(renderer, activeNode);
        DrawNodeCards(renderer, activeNode);
        DrawNodeText(renderer, pixelsPerWorldUnit);
    }

    public void OnRenderScreen(Renderer2D renderer, Vector2 viewportSize)
    {
        if (!_built || _screenText is null || _textRenderer is null || viewportSize.X <= 0f || viewportSize.Y <= 0f)
        {
            return;
        }

        var rasterScale = MathF.Max(1f, _device!.FramebufferHeight / viewportSize.Y);
        var activeNode = _dragNode ?? _hoveredNode ?? _selectedNode;

        renderer.BeginScreen(viewportSize.X, viewportSize.Y);

        try
        {
            DrawHudPanel(renderer, viewportSize, rasterScale);
            DrawDetailPanel(renderer, viewportSize, rasterScale, activeNode);
            DrawMinimap(renderer, viewportSize, rasterScale);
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
        _nodes.Clear();
        _edges.Clear();
        _detailLines.Clear();
        _screenText = null;
        _textRenderer?.Dispose();
        _textRenderer = null;
        _font = null;
        _fontHandle?.Dispose();
        _fontHandle = null;
        _logger = null;
        _device = null;
        _hoveredNode = null;
        _selectedNode = null;
        _dragNode = null;
        _built = false;
    }

    private void BuildGraph()
    {
        _nodes.Clear();
        _edges.Clear();

        var definitions = new (string Name, string Subtitle, Color Accent, int Column, string[] Lines)[]
        {
            ("Sandbox.Game", "COMPOSITION ROOT · 12 DEMOS", Color.FromBytes(255, 196, 96), 0,
            [
                "Program · SandboxApplication",
                "Demos: showcase, physics, stress, ui, 3d,",
                "graybox, model, atlas, lighting, snake,",
                "tetris, sensor",
            ]),
            ("Engine.UI", "MODULE · RETAINED UI + INPUT", Color.FromBytes(244, 150, 210), 1,
            [
                "UIViewport, UIPanel, UILabel, UIButton",
                "UIImage, UINineSliceImage, UIStats",
                "UISystem: input, scissor, layout cache",
            ]),
            ("Engine.Audio.OpenAL", "BACKEND · OPENAL", Color.FromBytes(244, 170, 120), 1,
            [
                "OpenALAudioDevice",
                "OpenALAudioSource",
                "Wraps Silk.NET.OpenAL 2.23.0",
            ]),
            ("Engine.Text", "MODULE · FONTS + TEXT", Color.FromBytes(244, 150, 210), 2,
            [
                "FontFace, TrueTypeFontLoader",
                "TextLayoutEngine, TextRenderer",
                "TextLabel (world-space text)",
            ]),
            ("Engine.Audio", "MODULE · AUDIO CONTRACTS", Color.FromBytes(244, 170, 120), 2,
            [
                "AudioClip, IAudioDevice, IAudioSource",
                "WavLoader, AudioException",
            ]),
            ("Engine.Animation", "MODULE · SPRITE ANIMATION", Color.FromBytes(188, 146, 250), 2,
            [
                "SpriteAnimationClip, Frame",
                "SpriteAnimator, SpriteAnimationSystem",
            ]),
            ("Engine.Procedural", "MODULE · PROTOTYPE ASSETS", Color.FromBytes(188, 146, 250), 2,
            [
                "ProceduralTextures, PrototypeMeshes",
                "PrototypePalette, Prototype2D",
            ]),
            ("Engine.Models", "MODULE · OBJ MODEL IMPORT", Color.FromBytes(188, 146, 250), 2,
            [
                "MeshAsset, ObjMeshLoader",
                "OBJ geometry import (crate.obj)",
            ]),
            ("Engine.Rendering", "MODULE · 2D / 3D / LIGHTING", Color.FromBytes(96, 214, 246), 3,
            [
                "Camera2D/3D, Renderer2D/3D",
                "SpriteRenderer, Mesh, MeshRenderer",
                "PointLight2D, occluders, Lighting2DRenderer",
                "Visibility2D/Query/Sensor, stats",
            ]),
            ("Engine.Assets", "MODULE · ASSET CACHE", Color.FromBytes(188, 146, 250), 3,
            [
                "AssetPath, AssetManager, AssetHandle<T>",
                "TextureAsset, SpriteAtlas, limits",
                "Textures/WAV/OBJ/font loaders",
            ]),
            ("Engine.Runtime", "RUNTIME · ORCHESTRATION", Color.FromBytes(112, 162, 248), 3,
            [
                "EngineRuntime, RuntimeOptions",
                "Game loop phase coordination",
                "Input advance + clear/present",
            ]),
            ("Engine.Graphics.OpenGL", "BACKEND · OPENGL 3.3 CORE", Color.FromBytes(96, 214, 246), 3,
            [
                "OpenGLGraphicsDevice",
                "GLSL 330 shaders · GPU resources",
                "Blend/cull/depth/scissor state",
            ]),
            ("Engine.Graphics", "CONTRACT · GRAPHICS", Color.FromBytes(96, 214, 246), 4,
            [
                "IGraphicsDevice, IShader, IBuffer",
                "ITexture, IVertexArray",
                "BlendMode, CullFaceMode, scissor",
            ]),
            ("Engine.Platform", "PLATFORM · SILK.NET WINDOW", Color.FromBytes(112, 162, 248), 4,
            [
                "IPlatformWindow, IGraphicsContext",
                "SilkPlatformWindow",
                "SilkInputSource (IInputSource)",
            ]),
            ("Engine.Core", "CORE · LIFECYCLE & TIME", Color.FromBytes(112, 162, 248), 5,
            [
                "IApplication, GameLoop, GameTime",
                "ILogger, ConsoleLogger",
                "ITimeSource, GameLoopOptions",
            ]),
            ("Engine.Physics", "MODULE · PHYSICS", Color.FromBytes(255, 150, 120), 5,
            [
                "Rigidbody2D, Box/CircleCollider2D",
                "PhysicsSystem, PhysicsContact",
                "Wraps Aether.Physics2D 2.2.0",
            ]),
            ("Engine.Mathematics", "FOUNDATION · NO PROJECT REFS", Color.FromBytes(120, 236, 190), 6,
            [
                "Color, Polygon2D",
                "Shared 2D visibility geometry",
            ]),
            ("Engine.Scene", "FOUNDATION · NO PROJECT REFS", Color.FromBytes(120, 236, 190), 6,
            [
                "Entity, Component, Transform",
                "Cached local/world matrices",
                "Scene hierarchy & lifecycle",
            ]),
            ("Engine.Input", "FOUNDATION · NO PROJECT REFS", Color.FromBytes(120, 236, 190), 6,
            [
                "Key, MouseButton, IInputState",
                "InputSystem frame snapshot",
            ]),
        };

        foreach (var definition in definitions)
        {
            var height = 1.18f + (definition.Lines.Length * 0.26f);
            var node = new GraphNode
            {
                Name = definition.Name,
                Subtitle = definition.Subtitle,
                Accent = definition.Accent,
                Column = definition.Column,
                Lines = definition.Lines,
                Height = height,
            };
            _nodes.Add(node);
        }

        var nodeByName = _nodes.ToDictionary(node => node.Name, StringComparer.Ordinal);
        var columnNodes = new List<GraphNode>[7];

        for (var column = 0; column < columnNodes.Length; column++)
        {
            columnNodes[column] = [];
        }

        foreach (var node in _nodes)
        {
            columnNodes[node.Column].Add(node);
        }

        for (var column = 0; column < columnNodes.Length; column++)
        {
            var columnList = columnNodes[column];
            var totalHeight = 0f;

            for (var index = 0; index < columnList.Count; index++)
            {
                totalHeight += columnList[index].Height;

                if (index < columnList.Count - 1)
                {
                    totalHeight += ColumnGap;
                }
            }

            var x = (column - 3) * ColumnSpacing;
            var cursorY = totalHeight * 0.5f;

            for (var index = 0; index < columnList.Count; index++)
            {
                var node = columnList[index];
                var position = new Vector2(x, cursorY - (node.Height * 0.5f));
                node.HomePosition = position;
                node.Position = position;
                cursorY -= node.Height + ColumnGap;
            }
        }

        AddEdges(nodeByName);
        BuildLayouts();
        BuildRelationTexts();

        _built = true;
    }

    private void AddEdges(Dictionary<string, GraphNode> nodes)
    {
        var dependencies = new (string From, string[] To)[]
        {
            ("Sandbox.Game", ["Engine.Animation", "Engine.Assets", "Engine.Audio", "Engine.Audio.OpenAL", "Engine.Core", "Engine.Graphics", "Engine.Graphics.OpenGL", "Engine.Input", "Engine.Models", "Engine.Physics", "Engine.Platform", "Engine.Procedural", "Engine.Rendering", "Engine.Runtime", "Engine.Scene", "Engine.Text", "Engine.UI"]),
            ("Engine.Core", ["Engine.Mathematics"]),
            ("Engine.Platform", ["Engine.Core", "Engine.Input", "Engine.Mathematics"]),
            ("Engine.Graphics", ["Engine.Core", "Engine.Mathematics"]),
            ("Engine.Graphics.OpenGL", ["Engine.Graphics", "Engine.Platform"]),
            ("Engine.Rendering", ["Engine.Graphics", "Engine.Mathematics", "Engine.Scene"]),
            ("Engine.Runtime", ["Engine.Core", "Engine.Platform", "Engine.Graphics", "Engine.Input"]),
            ("Engine.Assets", ["Engine.Graphics"]),
            ("Engine.Animation", ["Engine.Graphics", "Engine.Rendering", "Engine.Scene"]),
            ("Engine.Physics", ["Engine.Scene"]),
            ("Engine.Audio", ["Engine.Assets"]),
            ("Engine.Audio.OpenAL", ["Engine.Audio"]),
            ("Engine.Text", ["Engine.Assets", "Engine.Core", "Engine.Graphics", "Engine.Mathematics", "Engine.Rendering", "Engine.Scene"]),
            ("Engine.UI", ["Engine.Core", "Engine.Graphics", "Engine.Input", "Engine.Mathematics", "Engine.Rendering", "Engine.Text"]),
            ("Engine.Procedural", ["Engine.Assets", "Engine.Graphics", "Engine.Mathematics", "Engine.Rendering", "Engine.Scene"]),
            ("Engine.Models", ["Engine.Assets", "Engine.Graphics", "Engine.Mathematics", "Engine.Rendering"]),
        };

        foreach (var (fromName, targets) in dependencies)
        {
            var from = nodes[fromName];

            foreach (var targetName in targets)
            {
                _edges.Add(new GraphEdge(from, nodes[targetName]));
            }
        }
    }

    private void BuildLayouts()
    {
        if (_font is null)
        {
            return;
        }

        foreach (var node in _nodes)
        {
            node.TitleLayout = TextLayoutEngine.Layout(
                _font,
                node.Name,
                new TextLayoutOptions { FontSize = 0.33f, RasterScale = WorldTextRasterScale });
            node.SubtitleLayout = TextLayoutEngine.Layout(
                _font,
                node.Subtitle,
                new TextLayoutOptions { FontSize = 0.155f, RasterScale = WorldTextRasterScale });
            node.DetailsLayout = TextLayoutEngine.Layout(
                _font,
                string.Join('\n', node.Lines),
                new TextLayoutOptions
                {
                    FontSize = 0.185f,
                    RasterScale = WorldTextRasterScale,
                    LineSpacing = 1.1f,
                });
        }
    }

    private void BuildRelationTexts()
    {
        foreach (var node in _nodes)
        {
            var depends = new List<string>();
            var usedBy = new List<string>();

            foreach (var edge in _edges)
            {
                if (ReferenceEquals(edge.From, node))
                {
                    depends.Add(edge.To.Name);
                }

                if (ReferenceEquals(edge.To, node))
                {
                    usedBy.Add(edge.From.Name);
                }
            }

            node.DependsText = WrapNames(depends);
            node.UsedByText = WrapNames(usedBy);
        }
    }

    private static string WrapNames(List<string> names)
    {
        if (names.Count == 0)
        {
            return "—";
        }

        const int maxChars = 40;
        var builder = new System.Text.StringBuilder();
        var lineLength = 0;

        for (var index = 0; index < names.Count; index++)
        {
            var name = names[index];
            var separator = lineLength == 0 ? string.Empty : ", ";
            var needed = separator.Length + name.Length;

            if (lineLength > 0 && lineLength + needed > maxChars)
            {
                builder.Append('\n');
                lineLength = 0;
                separator = string.Empty;
                needed = name.Length;
            }

            builder.Append(separator);
            builder.Append(name);
            lineLength += needed;
        }

        return builder.ToString();
    }

    private GraphNode? FindNodeAt(Vector2 worldPoint)
    {
        for (var index = _nodes.Count - 1; index >= 0; index--)
        {
            var node = _nodes[index];

            if (MathF.Abs(worldPoint.X - node.Position.X) <= NodeWidth * 0.5f &&
                MathF.Abs(worldPoint.Y - node.Position.Y) <= node.Height * 0.5f)
            {
                return node;
            }
        }

        return null;
    }

    private void HandlePanKeys(float deltaSeconds, IInputState input)
    {
        var pan = Vector2.Zero;

        if (input.IsKeyDown(Key.A) || input.IsKeyDown(Key.Left))
        {
            pan.X -= 1f;
        }

        if (input.IsKeyDown(Key.D) || input.IsKeyDown(Key.Right))
        {
            pan.X += 1f;
        }

        if (input.IsKeyDown(Key.W) || input.IsKeyDown(Key.Up))
        {
            pan.Y += 1f;
        }

        if (input.IsKeyDown(Key.S) || input.IsKeyDown(Key.Down))
        {
            pan.Y -= 1f;
        }

        if (pan != Vector2.Zero)
        {
            Camera.Position += Vector2.Normalize(pan) * Camera.OrthographicSize * 1.35f * deltaSeconds;
        }
    }

    private void HandleZoomKeys(IInputState input)
    {
        if (input.WasKeyPressed(Key.Equal))
        {
            ZoomAtViewportCenter(0.86f);
        }

        if (input.WasKeyPressed(Key.Minus))
        {
            ZoomAtViewportCenter(1f / 0.86f);
        }
    }

    private void ZoomAtViewportCenter(float factor)
    {
        Camera.OrthographicSize = Math.Clamp(
            Camera.OrthographicSize * factor,
            MinOrthographicSize,
            MaxOrthographicSize);
    }

    private void ZoomAt(Vector2 screenPosition, Vector2 viewportSize, float factor)
    {
        var before = Camera.ScreenToWorld(screenPosition, viewportSize);
        Camera.OrthographicSize = Math.Clamp(
            Camera.OrthographicSize * factor,
            MinOrthographicSize,
            MaxOrthographicSize);
        var after = Camera.ScreenToWorld(screenPosition, viewportSize);
        Camera.Position += before - after;
    }

    private void FitView(Vector2 viewportSize)
    {
        if (_nodes.Count == 0)
        {
            return;
        }

        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;

        foreach (var node in _nodes)
        {
            minX = MathF.Min(minX, node.Position.X - (NodeWidth * 0.5f));
            maxX = MathF.Max(maxX, node.Position.X + (NodeWidth * 0.5f));
            minY = MathF.Min(minY, node.Position.Y - (node.Height * 0.5f));
            maxY = MathF.Max(maxY, node.Position.Y + (node.Height * 0.5f));
        }

        const float padding = 0.9f;
        minX -= padding;
        maxX += padding;
        minY -= padding;
        maxY += padding;

        var detailWidth = Math.Clamp(viewportSize.X * 0.38f, 250f, 330f);
        var rightInset = MathF.Min(viewportSize.X * 0.45f, detailWidth + 24f);
        var usableWidth = MathF.Max(120f, viewportSize.X - rightInset);
        var usableAspect = usableWidth / MathF.Max(1f, viewportSize.Y);
        var requiredOrtho = MathF.Max((maxY - minY) * 0.5f, (maxX - minX) * 0.5f / usableAspect);
        Camera.OrthographicSize = Math.Clamp(requiredOrtho * 1.06f, MinOrthographicSize, MaxOrthographicSize);
        var pixelsPerWorldUnit = viewportSize.Y / (Camera.OrthographicSize * 2f);
        Camera.Position = new Vector2(
            ((minX + maxX) * 0.5f) + ((rightInset * 0.5f) / MathF.Max(0.1f, pixelsPerWorldUnit)),
            (minY + maxY) * 0.5f);
        _logger?.LogInformation(
            $"Architecture graph fitted: {_nodes.Count} nodes, {_edges.Count} edges, zoom={Camera.OrthographicSize:0.00}.");
    }

    private void ResetLayout()
    {
        foreach (var node in _nodes)
        {
            node.Position = node.HomePosition;
        }

        _selectedNode = null;
        _dragNode = null;
        _panning = false;
        Camera.Position = Vector2.Zero;
        Camera.OrthographicSize = DefaultOrthographicSize;
        _logger?.LogInformation("Architecture graph layout and view reset.");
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
            $"Architecture graph stats: nodes={_nodes.Count}, edges={_edges.Count}, " +
            $"zoom={Camera.OrthographicSize:0.00}, hovered={_hoveredNode?.Name ?? "none"}, " +
            $"selected={_selectedNode?.Name ?? "none"}, avgFrame={averageMilliseconds:0.00} ms.");
        _frameAccumulator = 0f;
        _frameSamples = 0;
    }

    private void DrawGrid(Renderer2D renderer, WorldBounds2D bounds)
    {
        var step = Camera.OrthographicSize > 24f ? 4f : Camera.OrthographicSize > 13f ? 2f : 1f;
        var thickness = MathF.Max(0.012f, Camera.OrthographicSize * 0.0035f);
        var minorColor = Color.FromBytes(120, 156, 204, 28);
        var majorColor = Color.FromBytes(140, 178, 226, 48);
        var axisColor = Color.FromBytes(160, 198, 240, 78);
        var startX = MathF.Floor(bounds.MinX / step) * step;
        var startY = MathF.Floor(bounds.MinY / step) * step;

        for (var x = startX; x <= bounds.MaxX + step; x += step)
        {
            var isAxis = MathF.Abs(x) < 0.001f;
            var isMajor = MathF.Abs(x / (step * 5f) - MathF.Round(x / (step * 5f))) < 0.001f;
            var color = isAxis ? axisColor : isMajor ? majorColor : minorColor;
            DrawWorldLine(renderer, new Vector2(x, bounds.MinY), new Vector2(x, bounds.MaxY), thickness, color);
        }

        for (var y = startY; y <= bounds.MaxY + step; y += step)
        {
            var isAxis = MathF.Abs(y) < 0.001f;
            var isMajor = MathF.Abs(y / (step * 5f) - MathF.Round(y / (step * 5f))) < 0.001f;
            var color = isAxis ? axisColor : isMajor ? majorColor : minorColor;
            DrawWorldLine(renderer, new Vector2(bounds.MinX, y), new Vector2(bounds.MaxX, y), thickness, color);
        }
    }

    private void DrawEdges(Renderer2D renderer, GraphNode? activeNode)
    {
        var hasActive = activeNode is not null;
        const float arrowLength = 0.24f;
        const float arrowHalfWidth = 0.115f;

        foreach (var edge in _edges)
        {
            var incident = hasActive && (ReferenceEquals(edge.From, activeNode) || ReferenceEquals(edge.To, activeNode));
            var isRootEdge = ReferenceEquals(edge.From, _nodes[0]);

            if (hasActive && !incident)
            {
                if (isRootEdge)
                {
                    continue;
                }
            }

            var alpha = hasActive
                ? (byte)(incident ? 235 : 30)
                : (byte)(isRootEdge ? 52 : 92);
            var thickness = incident ? 0.06f : 0.036f;
            var color = incident
                ? WithAlpha(ArcadeScreen.Lerp(edge.From.Accent, Color.White, 0.25f), alpha)
                : Color.FromBytes(142, 174, 214, alpha);

            var fromCenter = edge.From.Position;
            var toCenter = edge.To.Position;
            var delta = toCenter - fromCenter;

            if (delta.LengthSquared() <= 1e-6f)
            {
                continue;
            }

            var fromBoundary = RectBoundaryPoint(edge.From, delta);
            var toBoundary = RectBoundaryPoint(edge.To, -delta);
            var direction = Vector2.Normalize(toBoundary - fromBoundary);
            var tip = toBoundary;
            var baseCenter = tip - (direction * arrowLength);
            var lineEnd = baseCenter;
            var lineVector = lineEnd - fromBoundary;

            if (lineVector.LengthSquared() > 0.0004f)
            {
                if (incident)
                {
                    DrawWorldLine(renderer, fromBoundary, lineEnd, thickness * 2.4f, WithAlpha(color, 52));
                }

                DrawWorldLine(renderer, fromBoundary, lineEnd, thickness, color);
            }

            var side = new Vector2(-direction.Y, direction.X);
            renderer.DrawTriangle(
                tip,
                baseCenter + (side * arrowHalfWidth),
                baseCenter - (side * arrowHalfWidth),
                color);
        }
    }

    private void DrawNodeCards(Renderer2D renderer, GraphNode? activeNode)
    {
        const float borderThickness = 0.045f;

        foreach (var node in _nodes)
        {
            var isActive = ReferenceEquals(node, activeNode);
            var isSelected = ReferenceEquals(node, _selectedNode);
            var left = node.Position.X - (NodeWidth * 0.5f);
            var top = node.Position.Y + (node.Height * 0.5f);
            var bottom = node.Position.Y - (node.Height * 0.5f);

            // Card drop shadow.
            DrawWorldRect(
                renderer,
                new Vector2(node.Position.X + 0.12f, node.Position.Y - 0.16f),
                new Vector2(NodeWidth, node.Height),
                Color.FromBytes(2, 5, 10, 125));

            if (isActive)
            {
                var glowColor = WithAlpha(node.Accent, 58);
                DrawWorldRect(
                    renderer,
                    node.Position,
                    new Vector2(NodeWidth + 0.22f, node.Height + 0.22f),
                    glowColor);
            }

            var borderColor = isActive
                ? ArcadeScreen.Lerp(node.Accent, Color.White, 0.2f)
                : Color.FromBytes(52, 74, 108);

            DrawWorldRect(
                renderer,
                node.Position,
                new Vector2(NodeWidth, node.Height),
                borderColor);

            var innerSize = new Vector2(NodeWidth - (borderThickness * 2f), node.Height - (borderThickness * 2f));
            DrawWorldRect(
                renderer,
                node.Position,
                innerSize,
                Color.FromBytes(15, 22, 38));

            // Accent header strip.
            DrawWorldRect(
                renderer,
                new Vector2(node.Position.X, top - borderThickness - 0.055f),
                new Vector2(NodeWidth - (borderThickness * 2f), 0.11f),
                WithAlpha(node.Accent, 235));

            if (isSelected)
            {
                DrawWorldRect(
                    renderer,
                    new Vector2(left - 0.08f, node.Position.Y),
                    new Vector2(0.09f, node.Height - 0.16f),
                    node.Accent);
            }

            if (isActive)
            {
                DrawWorldLine(
                    renderer,
                    new Vector2(left, bottom + borderThickness),
                    new Vector2(left + NodeWidth, bottom + borderThickness),
                    borderThickness,
                    node.Accent);
            }
        }
    }

    private void DrawNodeText(Renderer2D renderer, float pixelsPerWorldUnit)
    {
        var font = _font!;
        var textRenderer = _textRenderer!;
        var showSubtitle = pixelsPerWorldUnit >= 24f;
        var showDetails = pixelsPerWorldUnit >= 28f;

        foreach (var node in _nodes)
        {
            if (node.TitleLayout is null)
            {
                continue;
            }

            var left = node.Position.X - (NodeWidth * 0.5f) + 0.24f;
            var top = node.Position.Y + (node.Height * 0.5f);

            textRenderer.DrawWorldLayout(
                renderer,
                font,
                node.TitleLayout,
                Matrix4x4.CreateTranslation(left, top - 0.16f, 0f),
                Color.FromBytes(238, 244, 255));
        }

        if (showSubtitle)
        {
            foreach (var node in _nodes)
            {
                if (node.SubtitleLayout is null)
                {
                    continue;
                }

                var left = node.Position.X - (NodeWidth * 0.5f) + 0.24f;
                var top = node.Position.Y + (node.Height * 0.5f);

                textRenderer.DrawWorldLayout(
                    renderer,
                    font,
                    node.SubtitleLayout,
                    Matrix4x4.CreateTranslation(left, top - 0.56f, 0f),
                    WithAlpha(ArcadeScreen.Lerp(node.Accent, Color.White, 0.15f), 220));
            }
        }

        if (!showDetails)
        {
            return;
        }

        foreach (var node in _nodes)
        {
            if (node.DetailsLayout is null)
            {
                continue;
            }

            var left = node.Position.X - (NodeWidth * 0.5f) + 0.24f;
            var top = node.Position.Y + (node.Height * 0.5f);

            textRenderer.DrawWorldLayout(
                renderer,
                font,
                node.DetailsLayout,
                Matrix4x4.CreateTranslation(left, top - 0.86f, 0f),
                Color.FromBytes(190, 205, 226));
        }
    }

    private void DrawHudPanel(Renderer2D renderer, Vector2 viewportSize, float rasterScale)
    {
        var detailWidth = Math.Clamp(viewportSize.X * 0.38f, 250f, 330f);
        var leftWidth = MathF.Max(220f, MathF.Min(460f, viewportSize.X - detailWidth - 36f));
        const float x = 12f;
        const float y = 12f;
        const float height = 108f;

        ArcadeScreen.FillRect(renderer, viewportSize.Y, x, y, leftWidth, height, Color.FromBytes(10, 15, 27, 236));
        ArcadeScreen.StrokeRect(renderer, viewportSize.Y, x, y, leftWidth, height, 1.5f, Color.FromBytes(58, 86, 120));

        var text = _screenText!;
        var textRenderer = _textRenderer!;
        text.DrawLeft(
            textRenderer,
            renderer,
            "BERYL · ENGINE ARCHITECTURE GRAPH",
            x + 14f,
            y + 10f,
            14f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(122, 222, 250));

        text.DrawLeft(
            textRenderer,
            renderer,
            $"{_nodes.Count} modules · {_edges.Count} dependency edges · drag/pan/zoom infinite canvas",
            x + 14f,
            y + 34f,
            10.5f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(176, 194, 220));

        text.DrawLeft(
            textRenderer,
            renderer,
            "Drag canvas / WASD pan · Wheel or +/- zoom · F fit all · H reset layout",
            x + 14f,
            y + 56f,
            9.8f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(148, 170, 200));

        text.DrawLeft(
            textRenderer,
            renderer,
            "Click a node to pin details · drag nodes to rearrange · hover highlights edges",
            x + 14f,
            y + 73f,
            9.8f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(148, 170, 200));

        text.DrawLeft(
            textRenderer,
            renderer,
            "Edge A → B means module A depends on module B  ·  colors mark module groups",
            x + 14f,
            y + 90f,
            9.5f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(126, 208, 184));
    }

    private void DrawDetailPanel(Renderer2D renderer, Vector2 viewportSize, float rasterScale, GraphNode? activeNode)
    {
        var panelWidth = Math.Clamp(viewportSize.X * 0.38f, 250f, 330f);
        var panelX = viewportSize.X - panelWidth - 12f;
        const float panelY = 12f;
        var text = _screenText!;
        var textRenderer = _textRenderer!;

        _detailLines.Clear();

        if (activeNode is null)
        {
            AddDetailLine("NODE INSPECTOR", 13f, Color.FromBytes(122, 222, 250), 5f);
            AddDetailLine("Hover or click a module node", 10.5f, Color.FromBytes(220, 232, 248), 2f);
            AddDetailLine("to see its parts and dependencies.", 10.5f, Color.FromBytes(220, 232, 248), 8f);
            AddDetailLine("GRAPH LEGEND", 9f, Color.FromBytes(126, 208, 184), 3f);
            AddDetailLine("Bright edge: selected/hovered relationship", 9.5f, Color.FromBytes(160, 180, 206), 1f);
            AddDetailLine("Arrow points to the dependency", 9.5f, Color.FromBytes(160, 180, 206), 1f);
            AddDetailLine($"Total: {_nodes.Count} modules · {_edges.Count} edges", 9.5f, Color.FromBytes(160, 180, 206), 1f);
            AddDetailLine("F fits all nodes · H resets layout", 9.5f, Color.FromBytes(160, 180, 206), 0f);
        }
        else
        {
            AddDetailLine(activeNode.Name, 13.5f, ArcadeScreen.Lerp(activeNode.Accent, Color.White, 0.45f), 3f);
            AddDetailLine(activeNode.Subtitle, 8.8f, WithAlpha(ArcadeScreen.Lerp(activeNode.Accent, Color.White, 0.2f), 225), 6f);
            AddDetailLine("KEY PARTS", 8.5f, Color.FromBytes(126, 208, 184), 2f);

            foreach (var line in activeNode.Lines)
            {
                AddDetailLine(line, 10f, Color.FromBytes(222, 234, 250), 1f);
            }

            AddDetailLine(string.Empty, 4f, Color.White, 4f);
            AddDetailLine("DEPENDS ON", 8.5f, Color.FromBytes(126, 208, 184), 2f);
            AddDetailLine(activeNode.DependsText, 9.5f, Color.FromBytes(170, 188, 214), 6f);
            AddDetailLine("USED BY", 8.5f, Color.FromBytes(126, 208, 184), 2f);
            AddDetailLine(activeNode.UsedByText, 9.5f, Color.FromBytes(170, 188, 214), 0f);
        }

        var totalHeight = 16f;

        foreach (var line in _detailLines)
        {
            totalHeight += (line.FontSize * 1.32f) + line.GapAfter;
        }

        totalHeight = MathF.Min(totalHeight, viewportSize.Y - panelY - 12f);
        var borderColor = activeNode is not null
            ? WithAlpha(ArcadeScreen.Lerp(activeNode.Accent, Color.White, 0.15f), 235)
            : Color.FromBytes(58, 86, 120);

        ArcadeScreen.FillRect(renderer, viewportSize.Y, panelX, panelY, panelWidth, totalHeight, Color.FromBytes(10, 15, 27, 236));
        ArcadeScreen.StrokeRect(renderer, viewportSize.Y, panelX, panelY, panelWidth, totalHeight, 1.5f, borderColor);

        var cursorY = panelY + 10f;

        foreach (var line in _detailLines)
        {
            if (!string.IsNullOrEmpty(line.Text))
            {
                text.DrawLeft(
                    textRenderer,
                    renderer,
                    line.Text,
                    panelX + 14f,
                    cursorY,
                    line.FontSize,
                    rasterScale,
                    viewportSize.Y,
                    line.Color);
            }

            cursorY += (line.FontSize * 1.32f) + line.GapAfter;
        }
    }

    private void AddDetailLine(string text, float fontSize, Color color, float gapAfter)
    {
        _detailLines.Add(new DetailLine(text, fontSize, color, gapAfter));
    }

    private void DrawMinimap(Renderer2D renderer, Vector2 viewportSize, float rasterScale)
    {
        const float mapWidth = 176f;
        const float mapHeight = 122f;
        var mapX = viewportSize.X - mapWidth - 12f;
        var mapY = viewportSize.Y - mapHeight - 12f;
        const float headerHeight = 18f;
        const float padding = 7f;
        var innerX = mapX + padding;
        var innerY = mapY + headerHeight;
        var innerWidth = mapWidth - (padding * 2f);
        var innerHeight = mapHeight - headerHeight - padding;

        ArcadeScreen.FillRect(renderer, viewportSize.Y, mapX, mapY, mapWidth, mapHeight, Color.FromBytes(10, 15, 27, 228));
        ArcadeScreen.StrokeRect(renderer, viewportSize.Y, mapX, mapY, mapWidth, mapHeight, 1.5f, Color.FromBytes(58, 86, 120));
        _screenText!.DrawLeft(
            _textRenderer!,
            renderer,
            "MINIMAP · F FIT",
            mapX + 8f,
            mapY + 4f,
            8.5f,
            rasterScale,
            viewportSize.Y,
            Color.FromBytes(142, 170, 202));

        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;

        foreach (var node in _nodes)
        {
            minX = MathF.Min(minX, node.Position.X - (NodeWidth * 0.5f));
            maxX = MathF.Max(maxX, node.Position.X + (NodeWidth * 0.5f));
            minY = MathF.Min(minY, node.Position.Y - (node.Height * 0.5f));
            maxY = MathF.Max(maxY, node.Position.Y + (node.Height * 0.5f));
        }

        var graphWidth = MathF.Max(1f, maxX - minX);
        var graphHeight = MathF.Max(1f, maxY - minY);
        var scale = MathF.Min(innerWidth / graphWidth, innerHeight / graphHeight);
        var offsetX = innerX + ((innerWidth - (graphWidth * scale)) * 0.5f);
        var offsetY = innerY + ((innerHeight - (graphHeight * scale)) * 0.5f);

        Vector2 ToMap(Vector2 world) => new(
            offsetX + ((world.X - minX) * scale),
            offsetY + ((maxY - world.Y) * scale));

        foreach (var node in _nodes)
        {
            var topLeft = ToMap(new Vector2(node.Position.X - (NodeWidth * 0.5f), node.Position.Y + (node.Height * 0.5f)));
            var bottomRight = ToMap(new Vector2(node.Position.X + (NodeWidth * 0.5f), node.Position.Y - (node.Height * 0.5f)));
            var width = MathF.Max(3f, bottomRight.X - topLeft.X);
            var height = MathF.Max(2f, bottomRight.Y - topLeft.Y);
            var isActive = ReferenceEquals(node, _hoveredNode) || ReferenceEquals(node, _selectedNode);
            ArcadeScreen.FillRect(
                renderer,
                viewportSize.Y,
                topLeft.X,
                topLeft.Y,
                width,
                height,
                WithAlpha(node.Accent, isActive ? (byte)255 : (byte)185));
        }

        if (_viewportSize.Y > 0f)
        {
            var aspect = viewportSize.X / viewportSize.Y;
            var visible = Camera.GetVisibleWorldBounds(aspect);
            var topLeft = ToMap(new Vector2(visible.MinX, visible.MaxY));
            var bottomRight = ToMap(new Vector2(visible.MaxX, visible.MinY));
            var width = MathF.Max(4f, MathF.Abs(bottomRight.X - topLeft.X));
            var height = MathF.Max(4f, MathF.Abs(bottomRight.Y - topLeft.Y));
            var left = Math.Clamp(topLeft.X, innerX, innerX + innerWidth);
            var top = Math.Clamp(topLeft.Y, innerY, innerY + innerHeight);
            width = MathF.Min(width, innerWidth);
            height = MathF.Min(height, innerHeight);
            left = MathF.Min(left, innerX + innerWidth - width);
            top = MathF.Min(top, innerY + innerHeight - height);
            ArcadeScreen.FillRect(renderer, viewportSize.Y, left, top, width, 1.5f, Color.FromBytes(235, 244, 255, 220));
            ArcadeScreen.FillRect(renderer, viewportSize.Y, left, top + height - 1.5f, width, 1.5f, Color.FromBytes(235, 244, 255, 220));
            ArcadeScreen.FillRect(renderer, viewportSize.Y, left, top, 1.5f, height, Color.FromBytes(235, 244, 255, 220));
            ArcadeScreen.FillRect(renderer, viewportSize.Y, left + width - 1.5f, top, 1.5f, height, Color.FromBytes(235, 244, 255, 220));
        }
    }

    private static Vector2 RectBoundaryPoint(GraphNode node, Vector2 direction)
    {
        var halfWidth = NodeWidth * 0.5f;
        var halfHeight = node.Height * 0.5f;
        var absX = MathF.Abs(direction.X);
        var absY = MathF.Abs(direction.Y);
        var scale = float.PositiveInfinity;

        if (absX > 1e-6f)
        {
            scale = MathF.Min(scale, halfWidth / absX);
        }

        if (absY > 1e-6f)
        {
            scale = MathF.Min(scale, halfHeight / absY);
        }

        if (!float.IsFinite(scale))
        {
            return node.Position;
        }

        return node.Position + (direction * scale);
    }

    private static void DrawWorldRect(Renderer2D renderer, Vector2 center, Vector2 size, Color color)
    {
        renderer.DrawSprite(
            Matrix4x4.CreateTranslation(center.X, center.Y, 0f),
            size,
            null,
            color);
    }

    private static void DrawWorldLine(Renderer2D renderer, Vector2 start, Vector2 end, float thickness, Color color)
    {
        var delta = end - start;
        var length = delta.Length();

        if (length <= 1e-4f)
        {
            return;
        }

        var angle = MathF.Atan2(delta.Y, delta.X);
        var mid = (start + end) * 0.5f;
        var transform = Matrix4x4.CreateRotationZ(angle) * Matrix4x4.CreateTranslation(mid.X, mid.Y, 0f);
        renderer.DrawSprite(transform, new Vector2(length, thickness), null, color);
    }

    private static Color WithAlpha(Color color, float alpha) =>
        new(color.R, color.G, color.B, Math.Clamp(alpha, 0f, 255f) / 255f);

    private sealed class GraphNode
    {
        public string Name { get; init; } = string.Empty;

        public string Subtitle { get; init; } = string.Empty;

        public Color Accent { get; init; }

        public int Column { get; init; }

        public string[] Lines { get; init; } = [];

        public float Height { get; init; }

        public Vector2 HomePosition { get; set; }

        public Vector2 Position { get; set; }

        public string DependsText { get; set; } = "—";

        public string UsedByText { get; set; } = "—";

        public TextLayoutResult? TitleLayout { get; set; }

        public TextLayoutResult? SubtitleLayout { get; set; }

        public TextLayoutResult? DetailsLayout { get; set; }
    }

    private readonly record struct GraphEdge(GraphNode From, GraphNode To);

    private readonly record struct DetailLine(string Text, float FontSize, Color Color, float GapAfter);
}
