using System.Collections.ObjectModel;
using System.Numerics;

namespace Engine.UI;

/// <summary>
/// Base retained UI element laid out with normalized anchors relative to its parent rectangle and
/// logical-pixel offsets (<c>min = parent.Min + parent.Size * AnchorMin + OffsetMin</c>, same for
/// max). All layout coordinates are logical screen pixels with top-left origin and +Y down.
/// </summary>
public class UIElement
{
    private Vector2 _anchorMin = Vector2.Zero;
    private Vector2 _anchorMax = Vector2.Zero;
    private Vector2 _offsetMin = Vector2.Zero;
    private Vector2 _offsetMax = Vector2.Zero;
    private readonly List<UIElement> _children = [];
    private readonly ReadOnlyCollection<UIElement> _childrenView;

    /// <summary>Creates a visible, pointer-blocking UI element with an empty child list.</summary>
    public UIElement()
    {
        _childrenView = _children.AsReadOnly();
    }

    /// <summary>Gets or sets an optional diagnostic name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets normalized anchor min (both components in [0, 1], finite). Defaults to (0,0).</summary>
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
            InvalidateLayout();
        }
    }

    /// <summary>Gets or sets normalized anchor max (both components in [0, 1], finite). Defaults to (0,0).</summary>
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
            InvalidateLayout();
        }
    }

    /// <summary>Gets or sets the offset of the anchored min corner in logical pixels.</summary>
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
            InvalidateLayout();
        }
    }

    /// <summary>Gets or sets the offset of the anchored max corner in logical pixels.</summary>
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
            InvalidateLayout();
        }
    }

    /// <summary>Gets or sets whether this element and its subtree are drawn and hit-tested. Defaults to true.</summary>
    public bool Visible { get; set; } = true;

    /// <summary>Gets or sets whether this element participates in input when enabled/hovered. Defaults to true.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets whether this element blocks pointer input/prevents clicks reaching elements or the
    /// world beneath it. Panels/buttons default to true; labels set false.
    /// </summary>
    public bool BlocksPointer { get; set; } = true;

    /// <summary>Gets the parent element, or <see langword="null"/> when attached directly to a viewport.</summary>
    public UIElement? Parent { get; private set; }

    /// <summary>Gets the child elements in draw/hit-test order.</summary>
    public IReadOnlyList<UIElement> Children => _childrenView;

    /// <summary>Gets the resolved screen-space rectangle after layout (valid after a layout resolve).</summary>
    public UIRect ResolvedRect { get; internal set; }

    /// <summary>Gets the owning viewport when this element is attached directly to one.</summary>
    internal UIViewport? OwnerViewport { get; private set; }

    internal void AttachViewport(UIViewport viewport)
    {
        OwnerViewport = viewport;
    }

    internal void DetachViewport(UIViewport viewport)
    {
        if (ReferenceEquals(OwnerViewport, viewport))
        {
            OwnerViewport = null;
        }
    }

    private void InvalidateLayout()
    {
        var root = this;

        while (root.Parent is not null)
        {
            root = root.Parent;
        }

        root.OwnerViewport?.InvalidateLayout();
    }

    /// <summary>Adds a child element.</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="child">Element to add; must not already have a parent.</param>
    /// <returns>The added child.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="child"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the child already has a parent or is this element.</exception>
    public T AddChild<T>(T child)
        where T : UIElement
    {
        ArgumentNullException.ThrowIfNull(child);

        if (ReferenceEquals(child, this))
        {
            throw new InvalidOperationException("A UI element cannot be its own child.");
        }

        for (var ancestor = this; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ReferenceEquals(ancestor, child))
            {
                throw new InvalidOperationException("Adding this child would create a cycle in the UI element tree.");
            }
        }

        if (child.Parent is not null)
        {
            throw new InvalidOperationException("The UI element is already attached to a parent.");
        }

        if (child.OwnerViewport is not null)
        {
            throw new InvalidOperationException("The UI element is already attached to a viewport.");
        }

        child.Parent = this;
        _children.Add(child);
        InvalidateLayout();
        return child;
    }

    /// <summary>Removes a direct child element.</summary>
    /// <param name="child">Child to remove.</param>
    /// <returns><see langword="true"/> when removed.</returns>
    public bool RemoveChild(UIElement child)
    {
        ArgumentNullException.ThrowIfNull(child);

        if (_children.Remove(child))
        {
            child.Parent = null;
            InvalidateLayout();
            return true;
        }

        return false;
    }

    /// <summary>Configures a fixed rect relative to the parent's top-left (anchors at (0,0)).</summary>
    /// <param name="position">Top-left position relative to the parent content rect.</param>
    /// <param name="size">Element size (both components non-negative and finite).</param>
    public void SetFixedRect(Vector2 position, Vector2 size)
    {
        UILayoutValidation.Finite(position, nameof(position));
        UILayoutValidation.Size(size, nameof(size));
        SetAnchoredRect(Vector2.Zero, Vector2.Zero, position, position + size);
    }

    /// <summary>Configures an anchored rect relative to the parent content rect.</summary>
    /// <param name="anchorMin">Normalized min anchor.</param>
    /// <param name="anchorMax">Normalized max anchor.</param>
    /// <param name="offsetMin">Pixel offset of the min corner.</param>
    /// <param name="offsetMax">Pixel offset of the max corner.</param>
    public void SetAnchoredRect(Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        AnchorMin = anchorMin;
        AnchorMax = anchorMax;
        OffsetMin = offsetMin;
        OffsetMax = offsetMax;
    }

    internal void ResolveLayout(in UIRect parentRect)
    {
        var xMin = parentRect.X + (parentRect.Width * AnchorMin.X) + OffsetMin.X;
        var yMin = parentRect.Y + (parentRect.Height * AnchorMin.Y) + OffsetMin.Y;
        var xMax = parentRect.X + (parentRect.Width * AnchorMax.X) + OffsetMax.X;
        var yMax = parentRect.Y + (parentRect.Height * AnchorMax.Y) + OffsetMax.Y;

        if (xMax < xMin || yMax < yMin)
        {
            throw new InvalidOperationException(
                $"UIElement '{Name}' resolved to a negative size ({xMax - xMin}x{yMax - yMin}).");
        }

        ResolvedRect = new UIRect(xMin, yMin, xMax - xMin, yMax - yMin);

        foreach (var child in _children)
        {
            child.ResolveLayout(ResolvedRect);
        }
    }
}

internal static class UILayoutValidation
{
    public static void Finite(Vector2 value, string paramName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Vector components must be finite.");
        }
    }

    public static void Anchor(Vector2 value, string paramName)
    {
        Finite(value, paramName);

        if (value.X is < 0f or > 1f || value.Y is < 0f or > 1f)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                value,
                "Anchors must be finite and within [0, 1].");
        }
    }

    public static void Size(Vector2 value, string paramName)
    {
        Finite(value, paramName);

        if (value.X < 0f || value.Y < 0f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Size components must be non-negative.");
        }
    }

    public static void ScreenSize(Vector2 value, string paramName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.X <= 0f || value.Y <= 0f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Screen size must be finite and positive.");
        }
    }
}
