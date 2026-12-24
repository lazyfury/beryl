using System.Numerics;
using Engine.Scene;

namespace Engine.Rendering;

/// <summary>Hit information from a <see cref="Visibility2D.TryRaycast"/> occlusion query.</summary>
/// <param name="Distance">Distance from the ray origin to the nearest occluder edge.</param>
/// <param name="Point">World-space intersection point.</param>
/// <param name="Occluder">Entity owning the hit box or polygon occluder.</param>
public readonly record struct VisibilityHit2D(float Distance, Vector2 Point, Entity Occluder);

/// <summary>Geometry kind used by a <see cref="VisibilityTarget2D"/>.</summary>
public enum VisibilityShapeKind
{
    /// <summary>Circle centered on the entity transform origin with radius <see cref="VisibilityTarget2D.CircleRadius"/>.</summary>
    Circle,

    /// <summary>Rectangle of <see cref="VisibilityTarget2D.BoxSize"/> in local space, transformed by the entity.</summary>
    Box,

    /// <summary>Polygon from <see cref="VisibilityTarget2D.Polygon"/> in local space, transformed by the entity.</summary>
    Polygon,
}

/// <summary>
/// One target seen by a <see cref="VisibilitySensor2D"/> during the most recent
/// <see cref="VisibilitySensorSystem.Step"/>.
/// </summary>
/// <param name="Entity">Detected target entity.</param>
/// <param name="Target">Target component on <paramref name="Entity"/>.</param>
/// <param name="Distance">Distance from the sensor origin to the target transform origin.</param>
/// <param name="VisibleFraction">Fraction of target sample points that passed range, cone and line-of-sight tests (0–1).</param>
public readonly record struct VisibilityDetection(
    Entity Entity,
    VisibilityTarget2D Target,
    float Distance,
    float VisibleFraction);
