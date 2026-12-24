using System.Numerics;
using Engine.Assets;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Text;
using Engine.UI;

namespace Sandbox.Game.UI;

/// <summary>
/// Visual tokens for the Sandbox "Colorful Mission Control" style: light canvas, white cards,
/// controlled pure-color accents and dark neutral text. See <c>docs/visual-design-guide.md</c>.
/// </summary>
internal static class SandboxTheme
{
    // Base palette (Agent Game Style Guide base colors).
    public static readonly Color Canvas = Color.FromBytes(246, 247, 251);       // #F6F7FB
    public static readonly Color Surface = Color.FromBytes(255, 255, 255);      // #FFFFFF
    public static readonly Color SurfaceAlt = Color.FromBytes(240, 241, 246);   // soft neutral fill for inset content
    public static readonly Color Border = Color.FromBytes(232, 234, 241);       // #E8EAF1
    public static readonly Color TextPrimary = Color.FromBytes(37, 40, 58);     // #25283A
    public static readonly Color TextSecondary = Color.FromBytes(119, 121, 139); // #77798B
    public static readonly Color Disabled = Color.FromBytes(184, 187, 200);     // #B8BBC8

    public static readonly Color Primary = Color.FromBytes(102, 87, 232);       // #6657E8
    public static readonly Color PrimaryHover = Color.FromBytes(122, 109, 240);
    public static readonly Color PrimaryPressed = Color.FromBytes(85, 70, 200);
    public static readonly Color PrimarySoft = Color.FromBytes(238, 236, 254);
    public static readonly Color PrimaryText = Color.FromBytes(74, 58, 199);

    public static readonly Color Success = Color.FromBytes(25, 185, 138);       // #19B98A
    public static readonly Color SuccessSoft = Color.FromBytes(230, 248, 241);
    public static readonly Color SuccessText = Color.FromBytes(14, 122, 92);

    public static readonly Color Warning = Color.FromBytes(255, 181, 71);       // #FFB547
    public static readonly Color WarningSoft = Color.FromBytes(255, 244, 223);
    public static readonly Color WarningText = Color.FromBytes(138, 90, 0);

    public static readonly Color Danger = Color.FromBytes(255, 107, 120);       // #FF6B78
    public static readonly Color DangerSoft = Color.FromBytes(255, 236, 238);
    public static readonly Color DangerText = Color.FromBytes(178, 51, 64);

    public static readonly Color Info = Color.FromBytes(54, 169, 232);          // #36A9E8
    public static readonly Color InfoSoft = Color.FromBytes(230, 244, 253);
    public static readonly Color InfoText = Color.FromBytes(27, 109, 156);

    // Typography (Lato Regular is the bundled face; hierarchy comes from size/color, not fake bold).
    public const float FontDisplay = 21f;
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

    /// <summary>Returns the same color with a replaced alpha byte.</summary>
    public static Color WithAlpha(Color color, byte alpha) => new(color.R, color.G, color.B, alpha / 255f);

    /// <summary>Returns soft fill, border and text colors for a status tag tone.</summary>
    public static (Color Fill, Color Border, Color Text) GetTagColors(SandboxTagTone tone) => tone switch
    {
        SandboxTagTone.Primary => (PrimarySoft, Primary, PrimaryText),
        SandboxTagTone.Success => (SuccessSoft, Success, SuccessText),
        SandboxTagTone.Warning => (WarningSoft, Warning, WarningText),
        SandboxTagTone.Danger => (DangerSoft, Danger, DangerText),
        SandboxTagTone.Info => (InfoSoft, Info, InfoText),
        _ => (SurfaceAlt, Border, TextSecondary),
    };
}

/// <summary>Status tag color tones from the Colorful Mission Control palette.</summary>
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
    public const int PanelInset = 16;
    public const int AccentInset = 12;
    public const int StageInset = 18;
    public const int TagInset = 10;

    private readonly IGraphicsDevice _device;
    private readonly List<TextureAsset> _textures = [];
    private readonly Dictionary<ButtonKey, ButtonTextureSet> _buttonSets = [];
    private readonly Dictionary<SandboxTagTone, TextureAsset> _tagTextures = [];
    private bool _disposed;

    public SandboxThemeAssets(IGraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        _device = device;

        PanelTexture = Track(CreateRoundedTexture(
            48, 48, 12f, 1f,
            SandboxTheme.Surface,
            SandboxTheme.Border));

        InsetPanelTexture = Track(CreateRoundedTexture(
            48, 48, 10f, 1f,
            SandboxTheme.Canvas,
            SandboxTheme.Border));

        AccentFrameTexture = Track(CreateRoundedTexture(
            32, 32, 8f, 1.5f,
            SandboxTheme.Surface,
            SandboxTheme.Primary));

        StageFrameTexture = Track(CreateRoundedTexture(
            48, 48, 14f, 1.25f,
            SandboxTheme.WithAlpha(SandboxTheme.Surface, 0),
            SandboxTheme.WithAlpha(SandboxTheme.Info, 150)));
    }

    public TextureAsset PanelTexture { get; }
    public TextureAsset InsetPanelTexture { get; }
    public TextureAsset AccentFrameTexture { get; }
    public TextureAsset StageFrameTexture { get; }

    /// <summary>Gets (and caches) a rounded status-tag 9-slice texture for the requested tone.</summary>
    public TextureAsset GetTagTexture(SandboxTagTone tone)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_tagTextures.TryGetValue(tone, out var existing))
        {
            return existing;
        }

        var (fill, border, _) = SandboxTheme.GetTagColors(tone);
        var texture = Track(CreateRoundedTexture(40, 32, 8f, 1f, fill, border));
        _tagTextures.Add(tone, texture);
        return texture;
    }

    /// <summary>Gets (and caches) rounded button textures for the given logical size and style.</summary>
    public ButtonTextureSet GetButtonSet(int width, int height, bool primary)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var key = new ButtonKey(width, height, primary);
        if (_buttonSets.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var radius = MathF.Min(8f, MathF.Min(width, height) * 0.5f);
        ButtonTextureSet set;
        if (primary)
        {
            set = new ButtonTextureSet(
                Track(CreateRoundedTexture(width, height, radius, 1.25f, SandboxTheme.Primary, SandboxTheme.PrimaryPressed)),
                Track(CreateRoundedTexture(width, height, radius, 1.25f, SandboxTheme.PrimaryHover, SandboxTheme.Primary)),
                Track(CreateRoundedTexture(width, height, radius, 1.25f, SandboxTheme.PrimaryPressed, SandboxTheme.PrimaryPressed)));
        }
        else
        {
            set = new ButtonTextureSet(
                Track(CreateRoundedTexture(width, height, radius, 1.25f, SandboxTheme.Surface, SandboxTheme.Border)),
                Track(CreateRoundedTexture(width, height, radius, 1.25f, SandboxTheme.SurfaceAlt, SandboxTheme.Primary)),
                Track(CreateRoundedTexture(width, height, radius, 1.25f, SandboxTheme.PrimarySoft, SandboxTheme.PrimaryPressed)));
        }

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

        var texture = inset ? theme.InsetPanelTexture : theme.PanelTexture;
        var border = inset ? 14 : SandboxThemeAssets.PanelInset;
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
            TextColor = primary ? SandboxTheme.Surface : SandboxTheme.TextPrimary,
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
