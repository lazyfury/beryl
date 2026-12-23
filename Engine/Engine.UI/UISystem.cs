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
    private UIButton? _pressedButton;
    private bool _disposed;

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

        ResolveLayout(screenLogicalSize);

        var ordered = GetOrderedViewports();
        var pointer = input.MousePosition;
        var topElement = FindTopElement(ordered, pointer);
        var topButton = topElement as UIButton;

        PointerOverUI = topElement is not null;

        UpdateButtons(ordered, topButton);

        if (input.WasMouseButtonPressed(MouseButton.Left))
        {
            _pressedButton = topButton;
        }

        var leftDown = input.IsMouseButtonDown(MouseButton.Left);

        foreach (var button in EnumerateButtons(ordered))
        {
            button.IsHovered = ReferenceEquals(button, topButton);
            button.IsPressed = ReferenceEquals(button, _pressedButton) && leftDown && ReferenceEquals(button, topButton);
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

        ResolveLayout(screenLogicalSize);

        if (_device.FramebufferWidth <= 0 || _device.FramebufferHeight <= 0)
        {
            return;
        }

        var scaleX = _device.FramebufferWidth / screenLogicalSize.X;
        var scaleY = _device.FramebufferHeight / screenLogicalSize.Y;
        var dpiScale = MathF.Max(scaleY, 0.0001f);

        try
        {
            foreach (var viewport in GetOrderedViewports())
            {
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
                }
                else
                {
                    _device.ResetScissor();
                }

                renderer.BeginScreen(screenLogicalSize.X, screenLogicalSize.Y);

                try
                {
                    DrawElements(renderer, viewport.Elements, screenLogicalSize, dpiScale);
                }
                finally
                {
                    renderer.End();
                }

                if (viewport.ClipContent)
                {
                    _device.ResetScissor();
                }
            }
        }
        finally
        {
            _device.ResetScissor();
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

    private void ResolveLayout(Vector2 screenLogicalSize)
    {
        foreach (var viewport in _viewports)
        {
            viewport.ResolveLayout(screenLogicalSize);
        }
    }

    private List<UIViewport> GetOrderedViewports()
    {
        return _viewports.OrderBy(viewport => viewport.SortOrder).ToList();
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

    private static void UpdateButtons(IReadOnlyList<UIViewport> ordered, UIButton? topButton)
    {
        foreach (var button in EnumerateButtons(ordered))
        {
            button.IsHovered = ReferenceEquals(button, topButton);
        }
    }

    private static IEnumerable<UIButton> EnumerateButtons(IReadOnlyList<UIViewport> ordered)
    {
        foreach (var viewport in ordered)
        {
            foreach (var element in viewport.Elements)
            {
                foreach (var button in EnumerateButtons(element))
                {
                    yield return button;
                }
            }
        }
    }

    private static IEnumerable<UIButton> EnumerateButtons(UIElement element)
    {
        if (!element.Visible)
        {
            yield break;
        }

        if (element is UIButton button)
        {
            yield return button;
        }

        foreach (var child in element.Children)
        {
            foreach (var nested in EnumerateButtons(child))
            {
                yield return nested;
            }
        }
    }

    private void DrawElements(
        Renderer2D renderer,
        IReadOnlyList<UIElement> elements,
        Vector2 screenLogicalSize,
        float dpiScale)
    {
        foreach (var element in elements)
        {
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
                    break;

                case UINineSliceImage nineSlice:
                    DrawNineSlice(renderer, rect, nineSlice, screenLogicalSize.Y);
                    break;

                case UIButton button:
                {
                    var background = ResolveButtonBackground(button);
                    DrawQuad(renderer, rect, background.Texture, background.Region, background.Color, screenLogicalSize.Y);
                    DrawText(
                        renderer,
                        rect,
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
                    break;
                }

                case UILabel label:
                    DrawText(
                        renderer,
                        rect,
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
                    break;
            }

            DrawElements(renderer, element.Children, screenLogicalSize, dpiScale);
        }
    }

    private static void DrawNineSlice(
        Renderer2D renderer,
        UIRect rect,
        UINineSliceImage slice,
        float screenHeight)
    {
        var texture = slice.Texture;
        if (texture is null)
        {
            DrawQuad(renderer, rect, null, null, slice.Color, screenHeight);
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

        if (left + right > sourceWidth)
        {
            throw new InvalidOperationException(
                $"UI nine-slice '{slice.Name}' horizontal borders ({left}+{right}) exceed source width {sourceWidth}.");
        }

        if (top + bottom > sourceHeight)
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

        var destColumns = new[]
        {
            (X: rect.X, Width: destLeft),
            (X: rect.X + destLeft, Width: rect.Width - destLeft - destRight),
            (X: rect.Right - destRight, Width: destRight),
        };
        var destRows = new[]
        {
            (Y: rect.Y, Height: destTop),
            (Y: rect.Y + destTop, Height: rect.Height - destTop - destBottom),
            (Y: rect.Bottom - destBottom, Height: destBottom),
        };
        var sourceColumns = new[]
        {
            (X: sourceX, Width: left),
            (X: sourceX + left, Width: sourceWidth - left - right),
            (X: sourceX + sourceWidth - right, Width: right),
        };
        var sourceRows = new[]
        {
            (Y: sourceY, Height: top),
            (Y: sourceY + top, Height: sourceHeight - top - bottom),
            (Y: sourceY + sourceHeight - bottom, Height: bottom),
        };

        for (var row = 0; row < 3; row++)
        {
            if (sourceRows[row].Height <= 0 || destRows[row].Height <= 0f)
            {
                continue;
            }

            for (var column = 0; column < 3; column++)
            {
                if (sourceColumns[column].Width <= 0 || destColumns[column].Width <= 0f)
                {
                    continue;
                }

                var pieceRect = new UIRect(
                    destColumns[column].X,
                    destRows[row].Y,
                    destColumns[column].Width,
                    destRows[row].Height);
                var pieceRegion = new TextureRegion(
                    sourceColumns[column].X,
                    sourceRows[row].Y,
                    sourceColumns[column].Width,
                    sourceRows[row].Height);
                DrawQuad(renderer, pieceRect, texture, pieceRegion, slice.Color, screenHeight);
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

        var options = new TextLayoutOptions
        {
            FontSize = fontSize,
            RasterScale = dpiScale,
            HorizontalAlignment = horizontalAlignment,
            VerticalAlignment = verticalAlignment,
            WordWrap = wordWrap,
            WrapWidth = wordWrap ? rect.Width : 0f,
            LineSpacing = lineSpacing,
        };

        var layout = TextLayoutEngine.Layout(font, text, options, rect.Size);
        _textRenderer.DrawScreenLayout(renderer, font, layout, rect.Position, color, screenHeight);
    }
}
