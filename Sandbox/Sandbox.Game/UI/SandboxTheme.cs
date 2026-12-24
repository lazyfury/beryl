using System.Numerics;
using Engine.Assets;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Text;
using Engine.UI;

namespace Sandbox.Game.UI;

/// <summary>
/// Visual tokens for the Sandbox "Field Instrument" style: machined-grey field, paper cards with
/// thick ink outlines and hard offset shadows, rationed signal colors and dark neutral text.
/// See <c>docs/visual-design-guide.md</c>.
/// </summary>
internal static class SandboxTheme
{
    // Base palette (Teenage Engineering OP-1 Field machined grey + neo-brutalist ink).
    public static readonly Color Canvas = Color.FromBytes(229, 229, 226);       // #E5E5E2
    public static readonly Color Surface = Color.FromBytes(250, 250, 247);      // #FAFAF7
    public static readonly Color SurfaceAlt = Color.FromBytes(239, 238, 233);   // #EFEEE9
    public static readonly Color Ink = Color.FromBytes(17, 19, 21);             // #111315
    public static readonly Color Border = Ink;                                  // structural outlines
    public static readonly Color TextPrimary = Ink;
    public static readonly Color TextSecondary = Color.FromBytes(110, 115, 121); // #6E7379
    public static readonly Color Disabled = Color.FromBytes(165, 168, 171);     // #A5A8AB

    public static readonly Color Primary = Color.FromBytes(240, 90, 36);        // #F05A24 Signal Orange
    public static readonly Color PrimaryHover = Color.FromBytes(255, 122, 77);  // #FF7A4D
    public static readonly Color PrimaryPressed = Color.FromBytes(217, 78, 28); // #D94E1C
    public static readonly Color PrimarySoft = Color.FromBytes(253, 230, 218);  // #FDE6DA
    public static readonly Color PrimaryText = Color.FromBytes(179, 61, 16);    // #B33D10

    public static readonly Color Success = Color.FromBytes(0, 104, 55);         // #006837 Encoder Green
    public static readonly Color SuccessSoft = Color.FromBytes(221, 242, 231);  // #DDF2E7
    public static readonly Color SuccessText = Color.FromBytes(0, 85, 45);      // #00552D

    public static readonly Color Warning = Color.FromBytes(250, 180, 19);       // #FAB413 Tape Yellow
    public static readonly Color WarningSoft = Color.FromBytes(255, 241, 204);  // #FFF1CC
    public static readonly Color WarningText = Color.FromBytes(122, 82, 0);     // #7A5200

    public static readonly Color Danger = Color.FromBytes(215, 38, 30);         // #D7261E Recorder Red
    public static readonly Color DangerSoft = Color.FromBytes(252, 225, 223);   // #FCE1DF
    public static readonly Color DangerText = Color.FromBytes(161, 26, 20);     // #A11A14

    public static readonly Color Info = Color.FromBytes(0, 113, 187);           // #0071BB Display Blue
    public static readonly Color InfoSoft = Color.FromBytes(223, 240, 251);     // #DFF0FB
    public static readonly Color InfoText = Color.FromBytes(0, 90, 150);        // #005A96

    // Typography (Lato Regular is the bundled face; hierarchy comes from size/color, not fake bold).
    public const float FontDisplay = 22f;
    public const float FontTitle = 15f;
    public const float FontButton = 11.5f;
    public const float FontBody = 11.5f;
    public const float FontCaption = 10f;
    public const float FontMicro = 9f;

    // Spacing (4px base grid).
    public const float SpaceXs = 4f;
    public const float SpaceSm = 8f;
    public const float SpaceMd = 12f;
    public const float SpaceLg = 16f;
    public const float SpaceXl = 24f;

    // Structure tokens.
    public const float Radius = 4f;
    public const float BorderWidth = 2f;
    public const float ShadowOffset = 4f;

    /// <summary>Returns the same color with a replaced alpha byte.</summary>
    public static Color WithAlpha(Color color, byte alpha) => new(color.R, color.G, color.B, alpha / 255f);

    /// <summary>Returns solid fill, ink border and accessible text colors for a status tag tone.</summary>
    public static (Color Fill, Color Border, Color Text) GetTagColors(SandboxTagTone tone) => tone switch
    {
        SandboxTagTone.Primary => (Primary, Ink, Ink),
        SandboxTagTone.Success => (Success, Ink, Surface),
        SandboxTagTone.Warning => (Warning, Ink, Ink),
        SandboxTagTone.Danger => (Danger, Ink, Surface),
        SandboxTagTone.Info => (Info, Ink, Surface),
        _ => (SurfaceAlt, Ink, TextPrimary),
    };
}

/// <summary>Status tag color tones from the Field Instrument palette.</summary>
internal enum SandboxTagTone
{
    Neutral,
    Primary,
    Success,
    Warning,
    Danger,
    Info,
}

/// <summary>
/// Owns the GPU textures generated from the Sandbox theme (rounded 9-slice cards, accent/stage
/// frames, tag backgrounds and exact-size button state sets). Dispose while the context is current.
/// </summary>
internal sealed class SandboxThemeAssets : IDisposable
{
    public const int PanelInset = 8;
    public const int AccentInset = 8;
    public const int StageInset = 8;
    public const int TagInset = 6;
    public const int ButtonShadow = 4;

    private readonly IGraphicsDevice _device;
    private readonly List<TextureAsset> _textures = [];
    private readonly Dictionary<ButtonKey, ButtonTextureSet> _buttonSets = [];
    private readonly Dictionary<SandboxTagTone, TextureAsset> _tagTextures = [];
    private bool _disposed;

    public SandboxThemeAssets(IGraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        _device = device;

        ShadowTexture = Track(CreateRoundedTexture(
            24, 24, SandboxTheme.Radius, 0f,
            SandboxTheme.Ink,
            SandboxTheme.Ink));

        PanelTexture = Track(CreateRoundedTexture(
            48, 48, SandboxTheme.Radius, SandboxTheme.BorderWidth,
            SandboxTheme.Surface,
            SandboxTheme.Ink));

        InsetPanelTexture = Track(CreateRoundedTexture(
            48, 48, SandboxTheme.Radius, SandboxTheme.BorderWidth,
            SandboxTheme.SurfaceAlt,
            SandboxTheme.Ink));

        AccentFrameTexture = Track(CreateRoundedTexture(
            32, 32, SandboxTheme.Radius, SandboxTheme.BorderWidth,
            SandboxTheme.Warning,
            SandboxTheme.Ink));

        StageFrameTexture = Track(CreateRoundedTexture(
            48, 48, SandboxTheme.Radius, SandboxTheme.BorderWidth,
            SandboxTheme.WithAlpha(SandboxTheme.Surface, 0),
            SandboxTheme.Ink));
    }

    public TextureAsset ShadowTexture { get; }
    public TextureAsset PanelTexture { get; }
    public TextureAsset InsetPanelTexture { get; }
    public TextureAsset AccentFrameTexture { get; }
    public TextureAsset StageFrameTexture { get; }

    /// <summary>Gets (and caches) a solid status-tag 9-slice texture for the requested tone.</summary>
    public TextureAsset GetTagTexture(SandboxTagTone tone)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_tagTextures.TryGetValue(tone, out var existing))
        {
            return existing;
        }

        var (fill, border, _) = SandboxTheme.GetTagColors(tone);
        var texture = Track(CreateRoundedTexture(32, 32, 3f, SandboxTheme.BorderWidth, fill, border));
        _tagTextures.Add(tone, texture);
        return texture;
    }

    /// <summary>Gets (and caches) hard-shadowed button textures for the given logical size and style.</summary>
    public ButtonTextureSet GetButtonSet(int width, int height, bool primary)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var key = new ButtonKey(width, height, primary);
        if (_buttonSets.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var faceWidth = Math.Max(1, width - ButtonShadow);
        var faceHeight = Math.Max(1, height - ButtonShadow);
        var radius = MathF.Min(SandboxTheme.Radius, MathF.Min(faceWidth, faceHeight) * 0.5f);
        var shadowOffset = new Vector2(ButtonShadow, ButtonShadow);
        var normalFace = primary ? SandboxTheme.Primary : SandboxTheme.Surface;
        var hoverFace = primary ? SandboxTheme.PrimaryHover : SandboxTheme.WarningSoft;
        var pressedFace = primary ? SandboxTheme.PrimaryPressed : SandboxTheme.Warning;

        var set = new ButtonTextureSet(
            Track(CreateButtonTexture(width, height, faceWidth, faceHeight, radius, normalFace, SandboxTheme.Ink, new Vector2(0f, 0f), shadowOffset)),
            Track(CreateButtonTexture(width, height, faceWidth, faceHeight, radius, hoverFace, SandboxTheme.Ink, new Vector2(1f, 1f), shadowOffset)),
            Track(CreateButtonTexture(width, height, faceWidth, faceHeight, radius, pressedFace, SandboxTheme.Ink, new Vector2(3f, 3f), shadowOffset)));

        _buttonSets.Add(key, set);
        return set;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        List<Exception>? errors = null;
        foreach (var texture in _textures)
        {
            try
            {
                texture.Dispose();
            }
            catch (Exception exception)
            {
                errors ??= [];
                errors.Add(exception);
            }
        }

        _textures.Clear();
        _buttonSets.Clear();
        _tagTextures.Clear();

        if (errors is { Count: 1 })
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(errors[0]).Throw();
        }

        if (errors is { Count: > 1 })
        {
            throw new AggregateException("One or more generated theme textures failed to dispose.", errors);
        }
    }

    private TextureAsset Track(TextureAsset texture)
    {
        _textures.Add(texture);
        return texture;
    }

    private TextureAsset CreateButtonTexture(
        int width,
        int height,
        int faceWidth,
        int faceHeight,
        float radius,
        Color fill,
        Color border,
        Vector2 faceOffset,
        Vector2 shadowOffset)
    {
        var pixels = new byte[checked(width * height * 4)];
        DrawRoundedRect(
            pixels, width, height,
            (int)shadowOffset.X, (int)shadowOffset.Y, faceWidth, faceHeight,
            radius, 0f, SandboxTheme.Ink, SandboxTheme.Ink);
        DrawRoundedRect(
            pixels, width, height,
            (int)faceOffset.X, (int)faceOffset.Y, faceWidth, faceHeight,
            radius, SandboxTheme.BorderWidth, fill, border);

        var texture = _device.CreateTexture(new TextureDescription
        {
            Width = width,
            Height = height,
            Pixels = pixels,
            Filter = TextureFilter.Linear,
            Wrap = TextureWrap.ClampToEdge,
        });
        return new TextureAsset(texture);
    }

    private static void DrawRoundedRect(
        byte[] pixels,
        int canvasWidth,
        int canvasHeight,
        int left,
        int top,
        int width,
        int height,
        float radius,
        float borderWidth,
        Color fill,
        Color border)
    {
        var halfWidth = width * 0.5f;
        var halfHeight = height * 0.5f;

        for (var y = top; y < top + height; y++)
        {
            if (y < 0 || y >= canvasHeight)
            {
                continue;
            }

            for (var x = left; x < left + width; x++)
            {
                if (x < 0 || x >= canvasWidth)
                {
                    continue;
                }

                var px = x - left + 0.5f - halfWidth;
                var py = y - top + 0.5f - halfHeight;
                var qx = MathF.Abs(px) - (halfWidth - radius);
                var qy = MathF.Abs(py) - (halfHeight - radius);
                var outside = MathF.Sqrt(
                    MathF.Max(qx, 0f) * MathF.Max(qx, 0f) +
                    MathF.Max(qy, 0f) * MathF.Max(qy, 0f));
                var inside = MathF.Min(MathF.Max(qx, qy), 0f);
                var sdf = inside + outside - radius;

                var outer = Math.Clamp(0.5f - sdf, 0f, 1f);
                var inner = Math.Clamp(0.5f - (sdf + borderWidth), 0f, 1f);
                var borderMix = outer > 0f ? Math.Clamp((outer - inner) / outer, 0f, 1f) : 0f;
                var sourceAlpha = outer * Lerp(fill.A, border.A, borderMix);
                if (sourceAlpha <= 0f)
                {
                    continue;
                }

                var sourceR = Lerp(fill.R, border.R, borderMix);
                var sourceG = Lerp(fill.G, border.G, borderMix);
                var sourceB = Lerp(fill.B, border.B, borderMix);

                var index = ((y * canvasWidth) + x) * 4;
                var destinationAlpha = pixels[index + 3] / 255f;
                var outAlpha = sourceAlpha + (destinationAlpha * (1f - sourceAlpha));
                if (outAlpha <= 0f)
                {
                    continue;
                }

                var back = destinationAlpha * (1f - sourceAlpha);
                pixels[index] = ToByte(((sourceR * sourceAlpha) + ((pixels[index] / 255f) * back)) / outAlpha);
                pixels[index + 1] = ToByte(((sourceG * sourceAlpha) + ((pixels[index + 1] / 255f) * back)) / outAlpha);
                pixels[index + 2] = ToByte(((sourceB * sourceAlpha) + ((pixels[index + 2] / 255f) * back)) / outAlpha);
                pixels[index + 3] = ToByte(outAlpha);
            }
        }
    }

    private TextureAsset CreateRoundedTexture(
        int width,
        int height,
        float radius,
        float borderWidth,
        Color fill,
        Color border)
    {
        var pixels = new byte[checked(width * height * 4)];
        var halfWidth = width * 0.5f;
        var halfHeight = height * 0.5f;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var px = x + 0.5f - halfWidth;
                var py = y + 0.5f - halfHeight;
                var qx = MathF.Abs(px) - (halfWidth - radius);
                var qy = MathF.Abs(py) - (halfHeight - radius);
                var outside = MathF.Sqrt(
                    MathF.Max(qx, 0f) * MathF.Max(qx, 0f) +
                    MathF.Max(qy, 0f) * MathF.Max(qy, 0f));
                var inside = MathF.Min(MathF.Max(qx, qy), 0f);
                var sdf = inside + outside - radius;

                var outer = Math.Clamp(0.5f - sdf, 0f, 1f);
                var inner = Math.Clamp(0.5f - (sdf + borderWidth), 0f, 1f);
                var borderMix = outer > 0f ? Math.Clamp((outer - inner) / outer, 0f, 1f) : 0f;

                var red = Lerp(fill.R, border.R, borderMix);
                var green = Lerp(fill.G, border.G, borderMix);
                var blue = Lerp(fill.B, border.B, borderMix);
                var alpha = outer * Lerp(fill.A, border.A, borderMix);

                var index = ((y * width) + x) * 4;
                pixels[index] = ToByte(red);
                pixels[index + 1] = ToByte(green);
                pixels[index + 2] = ToByte(blue);
                pixels[index + 3] = ToByte(alpha);
            }
        }

        var texture = _device.CreateTexture(new TextureDescription
        {
            Width = width,
            Height = height,
            Pixels = pixels,
            Filter = TextureFilter.Linear,
            Wrap = TextureWrap.ClampToEdge,
        });
        return new TextureAsset(texture);
    }

    private static float Lerp(float from, float to, float t) => from + ((to - from) * t);

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);

    private readonly record struct ButtonKey(int Width, int Height, bool Primary);
}

/// <summary>Button background textures for one logical size and style.</summary>
internal sealed class ButtonTextureSet(TextureAsset normal, TextureAsset hover, TextureAsset pressed)
{
    public TextureAsset Normal { get; } = normal;
    public TextureAsset Hover { get; } = hover;
    public TextureAsset Pressed { get; } = pressed;
}

/// <summary>UI construction helpers that apply the Sandbox theme consistently.</summary>
internal static class SandboxUi
{
    public const float DefaultPanelInset = SandboxThemeAssets.PanelInset;

    public static UIViewport AddViewport(
        UISystem ui,
        string name,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax,
        int sortOrder = 0,
        bool clipContent = false)
    {
        ArgumentNullException.ThrowIfNull(ui);
        var viewport = new UIViewport
        {
            Name = name,
            AnchorMin = anchorMin,
            AnchorMax = anchorMax,
            OffsetMin = offsetMin,
            OffsetMax = offsetMax,
            SortOrder = sortOrder,
            ClipContent = clipContent,
        };
        ui.Viewports.Add(viewport);
        return viewport;
    }

    public static UINineSliceImage AddPanel(
        UIViewport viewport,
        SandboxThemeAssets theme,
        bool inset = false)
    {
        ArgumentNullException.ThrowIfNull(viewport);
        ArgumentNullException.ThrowIfNull(theme);

        var shadow = viewport.Add(new UINineSliceImage
        {
            Name = viewport.Name + "Shadow",
            Texture = theme.ShadowTexture.Texture,
            BorderLeft = SandboxThemeAssets.PanelInset,
            BorderTop = SandboxThemeAssets.PanelInset,
            BorderRight = SandboxThemeAssets.PanelInset,
            BorderBottom = SandboxThemeAssets.PanelInset,
            Color = Color.White,
            BlocksPointer = false,
        });
        var shadowOffset = new Vector2(SandboxTheme.ShadowOffset, SandboxTheme.ShadowOffset);
        shadow.SetAnchoredRect(Vector2.Zero, Vector2.One, shadowOffset, shadowOffset);

        var texture = inset ? theme.InsetPanelTexture : theme.PanelTexture;
        var border = SandboxThemeAssets.PanelInset;
        var panel = viewport.Add(new UINineSliceImage
        {
            Name = viewport.Name + "Panel",
            Texture = texture.Texture,
            BorderLeft = border,
            BorderTop = border,
            BorderRight = border,
            BorderBottom = border,
            Color = Color.White,
        });
        panel.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        return panel;
    }

    public static UINineSliceImage AddAccentFrame(
        UIElement parent,
        SandboxThemeAssets theme,
        Vector2 position,
        Vector2 size)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(theme);

        var frame = parent.AddChild(new UINineSliceImage
        {
            Name = "AccentFrame",
            Texture = theme.AccentFrameTexture.Texture,
            BorderLeft = SandboxThemeAssets.AccentInset,
            BorderTop = SandboxThemeAssets.AccentInset,
            BorderRight = SandboxThemeAssets.AccentInset,
            BorderBottom = SandboxThemeAssets.AccentInset,
            Color = Color.White,
        });
        frame.SetFixedRect(position, size);
        return frame;
    }

    public static UINineSliceImage AddStageFrame(
        UIViewport viewport,
        SandboxThemeAssets theme)
    {
        ArgumentNullException.ThrowIfNull(viewport);
        ArgumentNullException.ThrowIfNull(theme);

        var frame = viewport.Add(new UINineSliceImage
        {
            Name = viewport.Name + "Frame",
            Texture = theme.StageFrameTexture.Texture,
            BorderLeft = SandboxThemeAssets.StageInset,
            BorderTop = SandboxThemeAssets.StageInset,
            BorderRight = SandboxThemeAssets.StageInset,
            BorderBottom = SandboxThemeAssets.StageInset,
            Color = Color.White,
            BlocksPointer = false,
        });
        frame.SetAnchoredRect(Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        return frame;
    }

    public static UINineSliceImage AddTag(
        UIElement parent,
        FontFace font,
        SandboxThemeAssets theme,
        string text,
        Vector2 position,
        Vector2 size,
        SandboxTagTone tone = SandboxTagTone.Neutral)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(theme);

        var (_, _, textColor) = SandboxTheme.GetTagColors(tone);
        var tag = parent.AddChild(new UINineSliceImage
        {
            Name = "Tag",
            Texture = theme.GetTagTexture(tone).Texture,
            BorderLeft = SandboxThemeAssets.TagInset,
            BorderTop = SandboxThemeAssets.TagInset,
            BorderRight = SandboxThemeAssets.TagInset,
            BorderBottom = SandboxThemeAssets.TagInset,
            Color = Color.White,
            BlocksPointer = false,
        });
        tag.SetFixedRect(position, size);
        AddLabel(
            tag, font, text, new Vector2(4f, 0f), new Vector2(size.X - 8f, size.Y),
            8.5f, textColor, TextHorizontalAlignment.Center, TextVerticalAlignment.Middle);
        return tag;
    }

    public static UILabel AddLabel(
        UIElement parent,
        FontFace font,
        string text,
        Vector2 position,
        Vector2 size,
        float fontSize,
        Color color,
        TextHorizontalAlignment horizontalAlignment = TextHorizontalAlignment.Left,
        TextVerticalAlignment verticalAlignment = TextVerticalAlignment.Top)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(font);

        var label = parent.AddChild(new UILabel
        {
            Name = "Label",
            Font = font,
            Text = text,
            FontSize = fontSize,
            Color = color,
            HorizontalAlignment = horizontalAlignment,
            VerticalAlignment = verticalAlignment,
        });
        label.SetFixedRect(position, size);
        return label;
    }

    public static UILabel AddOverline(
        UIElement parent,
        FontFace font,
        string text,
        Vector2 position,
        Vector2 size,
        Color? color = null)
    {
        return AddLabel(parent, font, text, position, size, SandboxTheme.FontMicro, color ?? SandboxTheme.PrimaryText);
    }

    public static UIButton AddButton(
        UIElement parent,
        FontFace font,
        SandboxThemeAssets theme,
        string text,
        Vector2 position,
        Vector2 size,
        bool primary,
        Action onClick)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(onClick);

        var width = Math.Max(1, (int)MathF.Round(size.X));
        var height = Math.Max(1, (int)MathF.Round(size.Y));
        var set = theme.GetButtonSet(width, height, primary);
        var button = parent.AddChild(new UIButton
        {
            Name = "Button",
            Text = text,
            Font = font,
            FontSize = SandboxTheme.FontButton,
            TextColor = SandboxTheme.Ink,
            NormalTexture = set.Normal.Texture,
            HoverTexture = set.Hover.Texture,
            PressedTexture = set.Pressed.Texture,
            NormalColor = Color.White,
            HoverColor = Color.White,
            PressedColor = Color.White,
        });
        button.SetFixedRect(position, size);
        button.Clicked += _ => onClick();
        return button;
    }
}
