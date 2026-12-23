using System.Numerics;
using Engine.Core;
using Engine.Graphics;
using Engine.Input;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Text;

namespace Engine.UI;

/// <summary>
/// Manages retained UI viewports: resolves layout, routes logical-pixel mouse input to buttons and
/// draws viewports in screen space after the world pass using <see cref="Renderer2D"/> and
/// <see cref="TextRenderer"/>. Single-threaded; must be created with an initialized graphics device
/// and used on the context thread. Does not own the text renderer or graphics device.
/// </summary>
public sealed class UISystem : IDisposable
{
    private readonly IGraphicsDevice _device;
    private readonly TextRenderer _textRenderer;
    private readonly ILogger _logger;
    private readonly List<UIViewport> _viewports = new();
    private readonly List<UIViewport> _orderedViewports = new();
    private readonly List<UIButton> _buttons = new();
    private UIButton? _pressedButton;
    private bool _disposed;
    private bool _updatedThisFrame;
    private int _layoutResolveCount;
    private int _visibleViewportCount;
    private int _drawPassCount;
    private int _drawnElementCount;
    private int _nineSliceQuadCount;
    private int _textLayoutBuildCount;
    private int _textLayoutCacheHitCount;

    /// <summary>Creates a UI system bound to an initialized device and shared text renderer.</summary>
    /// <param name="device">Initialized graphics device (used for framebuffer scale and scissor).</param>
    /// <param name="textRenderer">Shared text renderer owning glyph atlases (not disposed by UISystem).</param>
    /// <param name="logger">Logger for diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the device is not initialized.</exception>
    public UISystem(IGraphicsDevice device, TextRenderer textRenderer, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(textRenderer);
        ArgumentNullException.ThrowIfNull(logger);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device must be initialized before creating a UISystem.");
        }

        _device = device;
        _textRenderer = textRenderer;
        _logger = logger;
    }

    /// <summary>Gets the registered UI viewports (mutable list for composition/UI building).</summary>
    public IList<UIViewport> Viewports => _viewports;

    /// <summary>Gets whether the pointer was over a blocking UI element during the last update.</summary>
    public bool PointerOverUI { get; private set; }

    /// <summary>
    /// Gets diagnostics for the most recent update/draw cycle: viewport/element counts, layout
    /// resolves (0 on cache hits), draw passes, nine-slice quads and text layout cache builds/hits.
    /// </summary>
    public UIStats Stats => new(
        _viewports.Count,
        _visibleViewportCount,
        _buttons.Count,
        _layoutResolveCount,
        _drawPassCount,
        _drawnElementCount,
        _nineSliceQuadCount,
        _textLayoutBuildCount,
        _textLayoutCacheHitCount);

    /// <summary>
    /// Resolves viewport/element layout and routes pointer input (hover/press/click) for the current
    /// frame. Call once per frame during variable update before drawing.
    /// </summary>
    /// <param name="input">Current frame input snapshot (mouse position in logical pixels).</param>
    /// <param name="screenLogicalSize">Logical client size in pixels (positive, finite).</param>
    /// <param name="deltaSeconds">Frame delta in seconds (finite, non-negative).</param>
    /// <exception cref="ObjectDisposedException">Thrown when the UI system has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="input"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when screen size or delta are invalid.</exception>
    public void Update(IInputState input, Vector2 screenLogicalSize, float deltaSeconds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(input);
        UILayoutValidation.ScreenSize(screenLogicalSize, nameof(screenLogicalSize));

        if (!float.IsFinite(deltaSeconds) || deltaSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), deltaSeconds, "Delta must be finite and non-negative.");
        }

        ResetCounters();
        _updatedThisFrame = true;

        ResolveLayout(screenLogicalSize);
        UpdateVisibleViewportCount();
        UpdateOrderedViewports();
        CollectButtons();

        var pointer = input.MousePosition;
        var topElement = FindTopElement(_orderedViewports, pointer);
        var topButton = topElement as UIButton;

        PointerOverUI = topElement is not null;

        if (input.WasMouseButtonPressed(MouseButton.Left))
        {
            _pressedButton = topButton;
        }

        var leftDown = input.IsMouseButtonDown(MouseButton.Left);

        for (var index = 0; index < _buttons.Count; index++)
        {
            var button = _buttons[index];
            var hovered = ReferenceEquals(button, topButton);
            button.IsHovered = hovered;
            button.IsPressed = ReferenceEquals(button, _pressedButton) && leftDown && hovered;
        }

        if (input.WasMouseButtonReleased(MouseButton.Left))
        {
            var pressed = _pressedButton;
            _pressedButton = null;

            if (pressed is not null)
            {
                pressed.IsPressed = false;

                if (ReferenceEquals(topButton, pressed))
                {
                    pressed.RaiseClicked();
                }
            }
        }
        else if (_pressedButton is not null && !leftDown)
        {
            _pressedButton.IsPressed = false;
            _pressedButton = null;
        }
    }

    /// <summary>
    /// Draws all visible viewports in screen space after the world pass. Each viewport is drawn in its
    /// own <see cref="Renderer2D.BeginScreen"/> pass with optional scissor clipping.
    /// </summary>
    /// <param name="renderer">Renderer to use (must not be inside another pass).</param>
    /// <param name="screenLogicalSize">Logical client size in pixels (positive, finite).</param>
    /// <exception cref="ObjectDisposedException">Thrown when the UI system has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="renderer"/> is null.</exception>
    public void Draw(Renderer2D renderer, Vector2 screenLogicalSize)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(renderer);
        UILayoutValidation.ScreenSize(screenLogicalSize, nameof(screenLogicalSize));

        var updatedThisFrame = _updatedThisFrame;
        _updatedThisFrame = false;

        if (!updatedThisFrame)
        {
            _layoutResolveCount = 0;
            UpdateVisibleViewportCount();
        }

        _drawPassCount = 0;
        _drawnElementCount = 0;
        _nineSliceQuadCount = 0;
        _textLayoutBuildCount = 0;
        _textLayoutCacheHitCount = 0;

        ResolveLayout(screenLogicalSize);

        if (_device.FramebufferWidth <= 0 || _device.FramebufferHeight <= 0)
        {
            return;
        }

        UpdateOrderedViewports();

        var scaleX = _device.FramebufferWidth / screenLogicalSize.X;
        var scaleY = _device.FramebufferHeight / screenLogicalSize.Y;
        var dpiScale = MathF.Max(scaleY, 0.0001f);
        var scissorActive = false;

        try
        {
            for (var viewportIndex = 0; viewportIndex < _orderedViewports.Count; viewportIndex++)
            {
                var viewport = _orderedViewports[viewportIndex];

                if (!viewport.Visible)
                {
                    continue;
                }

                var rect = viewport.Rect;

                if (rect.Width <= 0f || rect.Height <= 0f)
                {
                    continue;
                }

                if (viewport.ClipContent)
                {
                    var scissorX = (int)MathF.Floor(rect.X * scaleX);
                    var scissorY = (int)MathF.Floor(rect.Y * scaleY);
                    var scissorWidth = (int)MathF.Ceiling(rect.Width * scaleX);
                    var scissorHeight = (int)MathF.Ceiling(rect.Height * scaleY);
                    scissorX = Math.Clamp(scissorX, 0, _device.FramebufferWidth);
                    scissorY = Math.Clamp(scissorY, 0, _device.FramebufferHeight);
                    scissorWidth = Math.Clamp(scissorWidth, 0, _device.FramebufferWidth - scissorX);
                    scissorHeight = Math.Clamp(scissorHeight, 0, _device.FramebufferHeight - scissorY);

                    if (scissorWidth <= 0 || scissorHeight <= 0)
                    {
                        continue;
                    }

                    _device.SetScissor(scissorX, scissorY, scissorWidth, scissorHeight);
                    scissorActive = true;
                }
                else if (scissorActive)
                {
                    _device.ResetScissor();
                    scissorActive = false;
                }

                renderer.BeginScreen(screenLogicalSize.X, screenLogicalSize.Y);
                _drawPassCount++;

                try
                {
                    DrawElements(renderer, viewport.Elements, screenLogicalSize, dpiScale);
                }
                finally
                {
                    renderer.End();
                }

                if (scissorActive)
                {
                    _device.ResetScissor();
                    scissorActive = false;
                }
            }
        }
        finally
        {
            if (scissorActive)
            {
                _device.ResetScissor();
            }
        }
    }

    /// <summary>Marks the UI system disposed. Idempotent; does not dispose the text renderer/device.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pressedButton = null;
        _logger.LogDebug("UISystem disposed.");
    }

    private void ResetCounters()
    {
        _layoutResolveCount = 0;
        _visibleViewportCount = 0;
        _drawPassCount = 0;
        _drawnElementCount = 0;
        _nineSliceQuadCount = 0;
        _textLayoutBuildCount = 0;
        _textLayoutCacheHitCount = 0;
    }

    private void ResolveLayout(Vector2 screenLogicalSize)
    {
        for (var index = 0; index < _viewports.Count; index++)
        {
            if (_viewports[index].ResolveLayoutIfNeeded(screenLogicalSize))
            {
                _layoutResolveCount++;
            }
        }
    }

    private void UpdateVisibleViewportCount()
    {
        var count = 0;

        for (var index = 0; index < _viewports.Count; index++)
        {
            if (_viewports[index].Visible)
            {
                count++;
            }
        }

        _visibleViewportCount = count;
    }

    private void UpdateOrderedViewports()
    {
        _orderedViewports.Clear();

        for (var index = 0; index < _viewports.Count; index++)
        {
            _orderedViewports.Add(_viewports[index]);
        }

        // Stable insertion sort by SortOrder: equal orders keep registration order.
        for (var index = 1; index < _orderedViewports.Count; index++)
        {
            var current = _orderedViewports[index];
            var currentOrder = current.SortOrder;
            var insertIndex = index - 1;

            while (insertIndex >= 0 && _orderedViewports[insertIndex].SortOrder > currentOrder)
            {
                _orderedViewports[insertIndex + 1] = _orderedViewports[insertIndex];
                insertIndex--;
            }

            _orderedViewports[insertIndex + 1] = current;
        }
    }

    private void CollectButtons()
    {
        _buttons.Clear();

        for (var viewportIndex = 0; viewportIndex < _orderedViewports.Count; viewportIndex++)
        {
            var elements = _orderedViewports[viewportIndex].Elements;

            for (var elementIndex = 0; elementIndex < elements.Count; elementIndex++)
            {
                CollectButtons(elements[elementIndex], _buttons);
            }
        }
    }

    private static void CollectButtons(UIElement element, List<UIButton> buttons)
    {
        if (!element.Visible)
        {
            return;
        }

        if (element is UIButton button)
        {
            buttons.Add(button);
        }

        var children = element.Children;

        for (var index = 0; index < children.Count; index++)
        {
            CollectButtons(children[index], buttons);
        }
    }

    private static UIElement? FindTopElement(IReadOnlyList<UIViewport> ordered, Vector2 pointer)
    {
        for (var viewportIndex = ordered.Count - 1; viewportIndex >= 0; viewportIndex--)
        {
            var viewport = ordered[viewportIndex];

            if (!viewport.Visible)
            {
                continue;
            }

            if (viewport.ClipContent && !viewport.Rect.Contains(pointer))
            {
                continue;
            }

            var element = FindTopElement(viewport.Elements, pointer);

            if (element is not null)
            {
                return element;
            }
        }

        return null;
    }

    private static UIElement? FindTopElement(IReadOnlyList<UIElement> elements, Vector2 pointer)
    {
        for (var index = elements.Count - 1; index >= 0; index--)
        {
            var element = elements[index];

            if (!element.Visible)
            {
                continue;
            }

            var child = FindTopElement(element.Children, pointer);

            if (child is not null)
            {
                return child;
            }

            if (element.Enabled && element.BlocksPointer && element.ResolvedRect.Contains(pointer))
            {
                return element;
            }
        }

        return null;
    }

    private void DrawElements(
        Renderer2D renderer,
        IReadOnlyList<UIElement> elements,
        Vector2 screenLogicalSize,
        float dpiScale)
    {
        for (var index = 0; index < elements.Count; index++)
        {
            var element = elements[index];

            if (!element.Visible)
            {
                continue;
            }

            var rect = element.ResolvedRect;

            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                DrawElements(renderer, element.Children, screenLogicalSize, dpiScale);
                continue;
            }

            switch (element)
            {
                case UIPanel panel:
                    DrawQuad(renderer, rect, panel.Texture, panel.Region, panel.Color, screenLogicalSize.Y);
                    _drawnElementCount++;
                    break;

                case UIImage image:
                    DrawQuad(
                        renderer,
                        rect,
                        image.Texture,
                        image.Region,
                        image.Color,
                        screenLogicalSize.Y,
                        image.FlipX,
                        image.FlipY);
                    _drawnElementCount++;
                    break;

                case UINineSliceImage nineSlice:
                    DrawNineSlice(renderer, rect, nineSlice, screenLogicalSize.Y);
                    _drawnElementCount++;
                    break;

                case UIButton button:
                {
                    var background = ResolveButtonBackground(button);
                    DrawQuad(renderer, rect, background.Texture, background.Region, background.Color, screenLogicalSize.Y);
                    DrawText(
                        renderer,
                        rect,
                        button.TextCache,
                        button.Font,
                        button.Text,
                        button.FontSize,
                        button.TextColor,
                        TextHorizontalAlignment.Center,
                        TextVerticalAlignment.Middle,
                        wordWrap: false,
                        lineSpacing: 1f,
                        dpiScale,
                        screenLogicalSize.Y);
                    _drawnElementCount++;
                    break;
                }

                case UILabel label:
                    DrawText(
                        renderer,
                        rect,
                        label.TextCache,
                        label.Font,
                        label.Text,
                        label.FontSize,
                        label.Color,
                        label.HorizontalAlignment,
                        label.VerticalAlignment,
                        label.WordWrap,
                        label.LineSpacing,
                        dpiScale,
                        screenLogicalSize.Y);
                    _drawnElementCount++;
                    break;
            }

            DrawElements(renderer, element.Children, screenLogicalSize, dpiScale);
        }
    }

    private void DrawNineSlice(
        Renderer2D renderer,
        UIRect rect,
        UINineSliceImage slice,
        float screenHeight)
    {
        var texture = slice.Texture;
        if (texture is null)
        {
            DrawQuad(renderer, rect, null, null, slice.Color, screenHeight);
            _nineSliceQuadCount++;
            return;
        }

        int sourceX = 0, sourceY = 0, sourceWidth = texture.Width, sourceHeight = texture.Height;

        if (slice.Region is { } region)
        {
            if ((long)region.X + region.Width > texture.Width ||
                (long)region.Y + region.Height > texture.Height)
            {
                throw new ArgumentException(
                    $"UI nine-slice region ({region.X},{region.Y} {region.Width}x{region.Height}) " +
                    $"exceeds texture bounds {texture.Width}x{texture.Height}.",
                    nameof(slice));
            }

            sourceX = region.X;
            sourceY = region.Y;
            sourceWidth = region.Width;
            sourceHeight = region.Height;
        }

        var left = slice.BorderLeft;
        var top = slice.BorderTop;
        var right = slice.BorderRight;
        var bottom = slice.BorderBottom;

        if ((long)left + right > sourceWidth)
        {
            throw new InvalidOperationException(
                $"UI nine-slice '{slice.Name}' horizontal borders ({left}+{right}) exceed source width {sourceWidth}.");
        }

        if ((long)top + bottom > sourceHeight)
        {
            throw new InvalidOperationException(
                $"UI nine-slice '{slice.Name}' vertical borders ({top}+{bottom}) exceed source height {sourceHeight}.");
        }

        float destLeft = left;
        float destRight = right;
        float destTop = top;
        float destBottom = bottom;

        if (destLeft + destRight > rect.Width && destLeft + destRight > 0f)
        {
            var scale = rect.Width / (destLeft + destRight);
            destLeft *= scale;
            destRight *= scale;
        }

        if (destTop + destBottom > rect.Height && destTop + destBottom > 0f)
        {
            var scale = rect.Height / (destTop + destBottom);
            destTop *= scale;
            destBottom *= scale;
        }

        Span<(float Position, float Size)> destColumns = stackalloc (float, float)[3];
        destColumns[0] = (rect.X, destLeft);
        destColumns[1] = (rect.X + destLeft, rect.Width - destLeft - destRight);
        destColumns[2] = (rect.Right - destRight, destRight);

        Span<(float Position, float Size)> destRows = stackalloc (float, float)[3];
        destRows[0] = (rect.Y, destTop);
        destRows[1] = (rect.Y + destTop, rect.Height - destTop - destBottom);
        destRows[2] = (rect.Bottom - destBottom, destBottom);

        Span<(int Position, int Size)> sourceColumns = stackalloc (int, int)[3];
        sourceColumns[0] = (sourceX, left);
        sourceColumns[1] = (sourceX + left, sourceWidth - left - right);
        sourceColumns[2] = (sourceX + sourceWidth - right, right);

        Span<(int Position, int Size)> sourceRows = stackalloc (int, int)[3];
        sourceRows[0] = (sourceY, top);
        sourceRows[1] = (sourceY + top, sourceHeight - top - bottom);
        sourceRows[2] = (sourceY + sourceHeight - bottom, bottom);

        for (var row = 0; row < 3; row++)
        {
            if (sourceRows[row].Size <= 0 || destRows[row].Size <= 0f)
            {
                continue;
            }

            for (var column = 0; column < 3; column++)
            {
                if (sourceColumns[column].Size <= 0 || destColumns[column].Size <= 0f)
                {
                    continue;
                }

                var pieceRect = new UIRect(
                    destColumns[column].Position,
                    destRows[row].Position,
                    destColumns[column].Size,
                    destRows[row].Size);
                var pieceRegion = new TextureRegion(
                    sourceColumns[column].Position,
                    sourceRows[row].Position,
                    sourceColumns[column].Size,
                    sourceRows[row].Size);
                DrawQuad(renderer, pieceRect, texture, pieceRegion, slice.Color, screenHeight);
                _nineSliceQuadCount++;
            }
        }
    }

    private static (ITexture? Texture, TextureRegion? Region, Color Color) ResolveButtonBackground(UIButton button)
    {
        if (button.IsPressed)
        {
            var texture = button.PressedTexture ?? button.HoverTexture ?? button.NormalTexture;
            var region = button.PressedTexture is not null
                ? button.PressedRegion
                : button.HoverTexture is not null ? button.HoverRegion : button.NormalRegion;
            return (texture, region, button.PressedColor);
        }

        if (button.IsHovered)
        {
            return (
                button.HoverTexture ?? button.NormalTexture,
                button.HoverTexture is not null ? button.HoverRegion : button.NormalRegion,
                button.HoverColor);
        }

        return (button.NormalTexture, button.NormalRegion, button.NormalColor);
    }

    private static void DrawQuad(
        Renderer2D renderer,
        UIRect rect,
        ITexture? texture,
        TextureRegion? region,
        Color color,
        float screenHeight,
        bool flipX = false,
        bool flipY = false)
    {
        // Convert top-left +Y-down logical UI rect to the screen pass's +Y-up pixel space.
        var center = new Vector2(
            rect.X + (rect.Width * 0.5f),
            screenHeight - (rect.Y + (rect.Height * 0.5f)));

        renderer.DrawSprite(
            Matrix4x4.CreateTranslation(center.X, center.Y, 0f),
            rect.Size,
            texture,
            color,
            region,
            flipX,
            flipY);
    }

    private void DrawText(
        Renderer2D renderer,
        UIRect rect,
        TextLayoutCache cache,
        FontFace? font,
        string text,
        float fontSize,
        Color color,
        TextHorizontalAlignment horizontalAlignment,
        TextVerticalAlignment verticalAlignment,
        bool wordWrap,
        float lineSpacing,
        float dpiScale,
        float screenHeight)
    {
        if (font is null || string.IsNullOrEmpty(text) || (wordWrap && rect.Width <= 0f))
        {
            return;
        }

        var layout = cache.GetLayout(
            font,
            text,
            fontSize,
            dpiScale,
            horizontalAlignment,
            verticalAlignment,
            wordWrap,
            lineSpacing,
            rect.Size,
            out var cacheHit);

        if (cacheHit)
        {
            _textLayoutCacheHitCount++;
        }
        else
        {
            _textLayoutBuildCount++;
        }

        _textRenderer.DrawScreenLayout(renderer, font, layout, rect.Position, color, screenHeight);
    }
}
