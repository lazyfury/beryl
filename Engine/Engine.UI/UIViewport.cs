using System.Collections.ObjectModel;
using System.Numerics;

namespace Engine.UI;

/// <summary>
/// Screen-relative UI viewport. Its screen rectangle is resolved from normalized anchors relative to
/// the screen plus logical-pixel offsets:
/// <c>min = AnchorMin * screenSize + OffsetMin</c>, <c>max = AnchorMax * screenSize + OffsetMax</c>.
/// Defaults to a full-screen viewport. Contains a retained element tree laid out relative to the
/// resolved viewport rectangle.
/// </summary>
public sealed class UIViewport
{
    private Vector2 _anchorMin = new(0f, 0f);
    private Vector2 _anchorMax = new(1f, 1f);
    private Vector2 _offsetMin = Vector2.Zero;
    private Vector2 _offsetMax = Vector2.Zero;
    private readonly List<UIElement> _elements = [];
    private readonly ReadOnlyCollection<UIElement> _elementsView;
    private Vector2 _resolvedScreenSize;
    private bool _layoutDirty = true;

    /// <summary>Creates a visible full-screen viewport with an empty element list.</summary>
    public UIViewport()
    {
        _elementsView = _elements.AsReadOnly();
    }

    /// <summary>Gets or sets an optional diagnostic name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets normalized min anchor relative to the screen size. Defaults to (0,0).</summary>
    public Vector2 AnchorMin
    {
        get => _anchorMin;
        set
        {
            UILayoutValidation.Anchor(value, nameof(value));

            if (_anchorMin == value)
            {
                return;
            }

            _anchorMin = value;
            _layoutDirty = true;
        }
    }

    /// <summary>Gets or sets normalized max anchor relative to the screen size. Defaults to (1,1).</summary>
    public Vector2 AnchorMax
    {
        get => _anchorMax;
        set
        {
            UILayoutValidation.Anchor(value, nameof(value));

            if (_anchorMax == value)
            {
                return;
            }

            _anchorMax = value;
            _layoutDirty = true;
        }
    }

    /// <summary>Gets or sets the min-corner offset in logical pixels.</summary>
    public Vector2 OffsetMin
    {
        get => _offsetMin;
        set
        {
            UILayoutValidation.Finite(value, nameof(value));

            if (_offsetMin == value)
            {
                return;
            }

            _offsetMin = value;
            _layoutDirty = true;
        }
    }

    /// <summary>Gets or sets the max-corner offset in logical pixels.</summary>
    public Vector2 OffsetMax
    {
        get => _offsetMax;
        set
        {
            UILayoutValidation.Finite(value, nameof(value));

            if (_offsetMax == value)
            {
                return;
            }

            _offsetMax = value;
            _layoutDirty = true;
        }
    }

    /// <summary>Gets or sets render/input ordering; higher values are drawn later and hit-tested first.</summary>
    public int SortOrder { get; set; }

    /// <summary>Gets or sets whether content is clipped (scissored) to the resolved viewport rect.</summary>
    public bool ClipContent { get; set; }

    /// <summary>Gets or sets whether this viewport is visible/drawn/hit-tested. Defaults to true.</summary>
    public bool Visible { get; set; } = true;

    /// <summary>Gets the root elements in draw/hit-test order.</summary>
    public IReadOnlyList<UIElement> Elements => _elementsView;

    /// <summary>Gets the last resolved screen rectangle (valid after layout resolve).</summary>
    public UIRect Rect { get; private set; }

    /// <summary>Adds a root element to this viewport.</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="element">Element to add; must not already have a parent.</param>
    /// <returns>The added element.</returns>
    public T Add<T>(T element)
        where T : UIElement
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.Parent is not null)
        {
            throw new InvalidOperationException("The UI element already has a parent.");
        }

        if (element.OwnerViewport is not null)
        {
            throw new InvalidOperationException("The UI element is already attached to a viewport.");
        }

        element.AttachViewport(this);
        _elements.Add(element);
        _layoutDirty = true;
        return element;
    }

    /// <summary>Removes a root element from this viewport.</summary>
    public bool Remove(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (_elements.Remove(element))
        {
            element.DetachViewport(this);
            _layoutDirty = true;
            return true;
        }

        return false;
    }

    /// <summary>Resolves the viewport screen rectangle for <paramref name="screenLogicalSize"/>.</summary>
    /// <param name="screenLogicalSize">Logical client size in pixels (positive, finite).</param>
    /// <returns>The resolved screen-space rectangle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the screen size is invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown when anchors/offsets resolve to a negative size.</exception>
    public UIRect ResolveRect(Vector2 screenLogicalSize)
    {
        UILayoutValidation.ScreenSize(screenLogicalSize, nameof(screenLogicalSize));

        var xMin = (screenLogicalSize.X * AnchorMin.X) + OffsetMin.X;
        var yMin = (screenLogicalSize.Y * AnchorMin.Y) + OffsetMin.Y;
        var xMax = (screenLogicalSize.X * AnchorMax.X) + OffsetMax.X;
        var yMax = (screenLogicalSize.Y * AnchorMax.Y) + OffsetMax.Y;

        if (xMax < xMin || yMax < yMin)
        {
            throw new InvalidOperationException(
                $"UIViewport '{Name}' resolved to a negative size ({xMax - xMin}x{yMax - yMin}).");
        }

        return new UIRect(xMin, yMin, xMax - xMin, yMax - yMin);
    }

    /// <summary>
    /// Resolves the viewport rectangle and recursively resolves all element rectangles for
    /// <paramref name="screenLogicalSize"/>. Skips work when the layout is clean and the screen size
    /// is unchanged; layout changes mark the viewport dirty through anchors, offsets, element
    /// add/remove, or child add/remove on attached elements.
    /// </summary>
    /// <param name="screenLogicalSize">Logical client size in pixels (positive, finite).</param>
    public void ResolveLayout(Vector2 screenLogicalSize)
    {
        ResolveLayoutIfNeeded(screenLogicalSize);
    }

    internal void InvalidateLayout()
    {
        _layoutDirty = true;
    }

    internal bool ResolveLayoutIfNeeded(Vector2 screenLogicalSize)
    {
        UILayoutValidation.ScreenSize(screenLogicalSize, nameof(screenLogicalSize));

        if (!_layoutDirty && _resolvedScreenSize == screenLogicalSize)
        {
            return false;
        }

        Rect = ResolveRect(screenLogicalSize);

        foreach (var element in _elements)
        {
            element.ResolveLayout(Rect);
        }

        _resolvedScreenSize = screenLogicalSize;
        _layoutDirty = false;
        return true;
    }
}
