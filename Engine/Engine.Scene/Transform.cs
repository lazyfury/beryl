using System.Collections.ObjectModel;
using System.Numerics;

namespace Engine.Scene;

/// <summary>
/// Position, rotation, scale and parent-child hierarchy of an entity, using 3D mathematics
/// from the start (right-handed, +Y up, -Z forward; row-vector <see cref="Matrix4x4"/> convention).
/// Every <see cref="Entity"/> owns exactly one transform.
/// </summary>
public sealed class Transform : Component
{
    private readonly List<Transform> _children = [];
    private readonly ReadOnlyCollection<Transform> _childrenView;
    private Transform? _parent;
    private Vector3 _localPosition = Vector3.Zero;
    private Quaternion _localRotation = Quaternion.Identity;
    private Vector3 _localScale = Vector3.One;
    private Matrix4x4 _localMatrix;
    private Matrix4x4 _worldMatrix;
    private bool _localMatrixDirty = true;
    private bool _worldMatrixDirty = true;

    /// <summary>Creates a root transform with identity local transform and no children.</summary>
    public Transform()
    {
        _childrenView = _children.AsReadOnly();
    }

    /// <summary>Gets the parent transform, or <see langword="null"/> for a root transform.</summary>
    public Transform? Parent => _parent;

    /// <summary>Gets the child transforms of this transform.</summary>
    public IReadOnlyList<Transform> Children => _childrenView;

    /// <summary>Gets whether this transform has no parent.</summary>
    public bool IsRoot => _parent is null;

    /// <summary>Gets the number of child transforms.</summary>
    public int ChildCount => _children.Count;

    /// <summary>Gets or sets the position relative to the parent.</summary>
    public Vector3 LocalPosition
    {
        get => _localPosition;
        set
        {
            if (_localPosition == value)
            {
                return;
            }

            _localPosition = value;
            InvalidateLocalMatrix();
        }
    }

    /// <summary>Gets or sets the rotation relative to the parent.</summary>
    public Quaternion LocalRotation
    {
        get => _localRotation;
        set
        {
            if (_localRotation == value)
            {
                return;
            }

            _localRotation = value;
            InvalidateLocalMatrix();
        }
    }

    /// <summary>Gets or sets the scale relative to the parent.</summary>
    public Vector3 LocalScale
    {
        get => _localScale;
        set
        {
            if (_localScale == value)
            {
                return;
            }

            _localScale = value;
            InvalidateLocalMatrix();
        }
    }

    /// <summary>
    /// Gets the local matrix composed as scale * rotation * translation for row vectors
    /// (<c>Vector3.Transform(v, matrix)</c>). Cached until local transform values change.
    /// </summary>
    public Matrix4x4 LocalMatrix
    {
        get
        {
            if (_localMatrixDirty)
            {
                _localMatrix =
                    Matrix4x4.CreateScale(_localScale) *
                    Matrix4x4.CreateFromQuaternion(_localRotation) *
                    Matrix4x4.CreateTranslation(_localPosition);
                _localMatrixDirty = false;
            }

            return _localMatrix;
        }
    }

    /// <summary>
    /// Gets the world matrix: <c>LocalMatrix * Parent.WorldMatrix</c> for row vectors. Cached until
    /// this transform or an ancestor changes local values or hierarchy links.
    /// </summary>
    public Matrix4x4 WorldMatrix
    {
        get
        {
            if (_worldMatrixDirty)
            {
                _worldMatrix = _parent is null ? LocalMatrix : LocalMatrix * _parent.WorldMatrix;
                _worldMatrixDirty = false;
            }

            return _worldMatrix;
        }
    }

    /// <summary>
    /// Parents this transform under <paramref name="parent"/>, or detaches it when
    /// <paramref name="parent"/> is <see langword="null"/>. Local transform values are preserved.
    /// </summary>
    /// <param name="parent">The new parent, or <see langword="null"/> to become a root.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the transform or its entity is destroyed, when the parent belongs to a different
    /// scene, or when the operation would create a cycle in the hierarchy.
    /// </exception>
    public void SetParent(Transform? parent)
    {
        if (ReferenceEquals(_parent, parent))
        {
            return;
        }

        if (Entity?.IsDestroyed == true)
        {
            throw new InvalidOperationException("Cannot reparent a transform whose entity has been destroyed.");
        }

        if (parent is not null)
        {
            if (ReferenceEquals(parent, this))
            {
                throw new InvalidOperationException("A transform cannot be its own parent.");
            }

            if (parent.Entity?.IsDestroyed == true)
            {
                throw new InvalidOperationException("Cannot parent to a transform whose entity has been destroyed.");
            }

            if (!ReferenceEquals(parent.Entity?.Scene, Entity?.Scene))
            {
                throw new InvalidOperationException("Transforms from different scenes cannot be parented.");
            }

            if (parent.IsDescendantOf(this))
            {
                throw new InvalidOperationException("The operation would create a cycle in the transform hierarchy.");
            }

            parent._children.Add(this);
        }

        _parent?._children.Remove(this);
        _parent = parent;
        InvalidateWorldMatrixSubtree();
    }

    private void InvalidateLocalMatrix()
    {
        _localMatrixDirty = true;
        InvalidateWorldMatrixSubtree();
    }

    private void InvalidateWorldMatrixSubtree()
    {
        _worldMatrixDirty = true;

        for (var index = 0; index < _children.Count; index++)
        {
            _children[index].InvalidateWorldMatrixSubtree();
        }
    }

    private bool IsDescendantOf(Transform ancestor)
    {
        for (var current = _parent; current is not null; current = current._parent)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }
}
