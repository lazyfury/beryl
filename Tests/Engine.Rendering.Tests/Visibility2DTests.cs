using System.Numerics;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering.Tests;

public class Visibility2DTests
{
    [Fact]
    public void VisibilityQuery_RequiresRebuild_AndCachesOccluderSnapshot()
    {
        var scene = new SceneType("visibility-query");
        var box = scene.CreateEntity("Box");
        box.Transform.LocalPosition = new Vector3(2f, 0f, 0f);
        box.AddComponent<BoxOccluder2D>().Size = Vector2.One;

        var query = new VisibilityQuery();
        Assert.False(query.HasSnapshot);
        Assert.Throws<InvalidOperationException>(() => query.TryRaycast(Vector2.Zero, Vector2.UnitX, 10f, out _));
        Assert.Throws<InvalidOperationException>(() => query.HasLineOfSight(Vector2.Zero, new Vector2(4f, 0f), 10f));
        Assert.Throws<ArgumentNullException>(() => query.Rebuild(null!));

        query.Rebuild(scene);
        Assert.True(query.HasSnapshot);
        Assert.True(query.TryRaycast(Vector2.Zero, Vector2.UnitX, 10f, out var hit));
        Assert.Equal(1.5f, hit.Distance, 3);
        Assert.Same(box, hit.Occluder);
        Assert.False(query.HasLineOfSight(Vector2.Zero, new Vector2(4f, 0f), 10f));
        Assert.True(query.HasLineOfSight(Vector2.Zero, new Vector2(4f, 0f), 10f, ignoreEntity: box));
        Assert.False(query.HasLineOfSight(Vector2.Zero, new Vector2(4f, 0f), 2f));

        box.Transform.LocalPosition = new Vector3(5f, 0f, 0f);
        Assert.True(query.TryRaycast(Vector2.Zero, Vector2.UnitX, 10f, out hit));
        Assert.Equal(1.5f, hit.Distance, 3);

        query.Rebuild(scene);
        Assert.True(query.TryRaycast(Vector2.Zero, Vector2.UnitX, 10f, out hit));
        Assert.Equal(4.5f, hit.Distance, 3);
        Assert.False(query.TryRaycast(Vector2.Zero, Vector2.UnitX, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => query.TryRaycast(Vector2.Zero, Vector2.Zero, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => query.HasLineOfSight(Vector2.Zero, new Vector2(float.NaN, 0f), 1f));
    }

    [Fact]
    public void VisibilityPolygon_ShapesConeAndFullCircle_WithOccluderShadows()
    {
        var scene = new SceneType("visibility-polygon");
        var wall = scene.CreateEntity("Wall");
        wall.Transform.LocalPosition = new Vector3(2f, 0f, 0f);
        wall.AddComponent<BoxOccluder2D>().Size = new Vector2(0.4f, 3f);

        var query = new VisibilityQuery();
        query.Rebuild(scene);
        var polygon = new List<Vector2>();

        query.ComputeVisibilityPolygon(Vector2.Zero, Vector2.UnitX, 5f, 90f, polygon);

        Assert.True(polygon.Count >= 8);
        Assert.Contains(polygon, point => MathF.Abs(point.X - 1.8f) < 0.05f && MathF.Abs(point.Y) < 0.5f);
        Assert.Contains(polygon, point => MathF.Abs(point.Length() - 5f) < 0.05f);

        var previousAngle = float.NegativeInfinity;

        foreach (var point in polygon)
        {
            var angle = MathF.Atan2(point.Y, point.X);
            Assert.True(angle >= previousAngle - 0.001f);
            Assert.True(MathF.Abs(angle) <= (MathF.PI * 0.25f) + 0.01f);
            previousAngle = angle;
        }

        var fullCircle = new List<Vector2>();
        query.ComputeVisibilityPolygon(Vector2.Zero, Vector2.UnitX, 5f, 360f, fullCircle);
        Assert.True(fullCircle.Count >= 90);
        Assert.Contains(fullCircle, point => point.X < -4.5f);
        Assert.Contains(fullCircle, point => point.X > 1.7f && point.X < 1.9f && MathF.Abs(point.Y) < 0.1f);

        var staticPolygon = new List<Vector2>();
        Visibility2D.ComputeVisibilityPolygon(scene, Vector2.Zero, Vector2.UnitX, 5f, 90f, staticPolygon, wall);
        Assert.NotEmpty(staticPolygon);
        Assert.All(staticPolygon, point => Assert.True(MathF.Abs(point.Length() - 5f) < 0.05f));

        Assert.Throws<ArgumentNullException>(() => query.ComputeVisibilityPolygon(Vector2.Zero, Vector2.UnitX, 5f, 90f, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => query.ComputeVisibilityPolygon(Vector2.Zero, Vector2.Zero, 5f, 90f, polygon));
        Assert.Throws<ArgumentOutOfRangeException>(() => query.ComputeVisibilityPolygon(Vector2.Zero, Vector2.UnitX, 0f, 90f, polygon));
        Assert.Throws<ArgumentOutOfRangeException>(() => query.ComputeVisibilityPolygon(Vector2.Zero, Vector2.UnitX, 5f, 361f, polygon));
        Assert.Throws<InvalidOperationException>(() => new VisibilityQuery().ComputeVisibilityPolygon(Vector2.Zero, Vector2.UnitX, 5f, 90f, polygon));
        Assert.Throws<ArgumentNullException>(() => Visibility2D.ComputeVisibilityPolygon(null!, Vector2.Zero, Vector2.UnitX, 5f, 90f, polygon));
    }

    [Fact]
    public void Raycast_HitsNearestBoxAndPolygonOccluder_AndHonorsIgnoreEntity()
    {
        var scene = new SceneType("visibility-raycast");

        var box = scene.CreateEntity("Box");
        box.Transform.LocalPosition = new Vector3(2f, 0f, 0f);
        box.AddComponent<BoxOccluder2D>().Size = new Vector2(1f, 2f);

        Assert.True(Visibility2D.TryRaycast(scene, Vector2.Zero, Vector2.UnitX, 10f, out var hit));
        Assert.Equal(1.5f, hit.Distance, 3);
        Assert.Equal(new Vector2(1.5f, 0f), hit.Point);
        Assert.Same(box, hit.Occluder);

        Assert.False(Visibility2D.TryRaycast(scene, Vector2.Zero, -Vector2.UnitX, 10f, out _));
        Assert.False(Visibility2D.TryRaycast(scene, Vector2.Zero, Vector2.UnitX, 1f, out _));
        Assert.False(Visibility2D.TryRaycast(scene, Vector2.Zero, Vector2.UnitX, 10f, out _, ignoreEntity: box));

        var polygon = scene.CreateEntity("Polygon");
        polygon.Transform.LocalPosition = new Vector3(0f, 3f, 0f);
        polygon.AddComponent<PolygonOccluder2D>().SetPoints(
        [
            new Vector2(-1f, -1f),
            new Vector2(1f, -1f),
            new Vector2(0f, 1f),
        ]);

        Assert.True(Visibility2D.TryRaycast(scene, Vector2.Zero, Vector2.UnitY, 10f, out var polygonHit));
        Assert.Equal(2f, polygonHit.Distance, 3);
        Assert.Equal(new Vector2(0f, 2f), polygonHit.Point);
        Assert.Same(polygon, polygonHit.Occluder);
    }

    [Fact]
    public void Raycast_RespondsToOccluderRotation_AndValidatesArguments()
    {
        var scene = new SceneType("visibility-rotation");
        var rotatedBox = scene.CreateEntity("RotatedBox");
        rotatedBox.Transform.LocalPosition = new Vector3(3f, 0f, 0f);
        rotatedBox.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.25f);
        rotatedBox.AddComponent<BoxOccluder2D>().Size = new Vector2(2f, 2f);

        Assert.True(Visibility2D.TryRaycast(scene, Vector2.Zero, Vector2.UnitX, 10f, out var hit));
        Assert.Equal(3f - MathF.Sqrt(2f), hit.Distance, 3);
        Assert.Same(rotatedBox, hit.Occluder);

        Assert.Throws<ArgumentNullException>(() => Visibility2D.TryRaycast(null!, Vector2.Zero, Vector2.UnitX, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Visibility2D.TryRaycast(scene, new Vector2(float.NaN, 0f), Vector2.UnitX, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Visibility2D.TryRaycast(scene, Vector2.Zero, Vector2.Zero, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Visibility2D.TryRaycast(scene, Vector2.Zero, new Vector2(float.PositiveInfinity, 0f), 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Visibility2D.TryRaycast(scene, Vector2.Zero, Vector2.UnitX, 0f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Visibility2D.TryRaycast(scene, Vector2.Zero, Vector2.UnitX, float.NaN, out _));
    }

    [Fact]
    public void HasLineOfSight_RespectsDistanceOccludersAndIgnoredEntities()
    {
        var scene = new SceneType("visibility-line-of-sight");
        var wall = scene.CreateEntity("Wall");
        wall.AddComponent<BoxOccluder2D>().Size = new Vector2(0.4f, 2f);

        Assert.False(Visibility2D.HasLineOfSight(scene, new Vector2(-2f, 0f), new Vector2(2f, 0f), 10f));
        Assert.True(Visibility2D.HasLineOfSight(scene, new Vector2(-2f, 0f), new Vector2(2f, 0f), 10f, ignoreEntity: wall));
        Assert.True(Visibility2D.HasLineOfSight(scene, new Vector2(-2f, 2f), new Vector2(2f, 2f), 10f));
        Assert.False(Visibility2D.HasLineOfSight(scene, new Vector2(-2f, 2f), new Vector2(2f, 2f), 3f));
        Assert.True(Visibility2D.HasLineOfSight(scene, new Vector2(1f, 1f), new Vector2(1f, 1f), 1f));

        Assert.Throws<ArgumentNullException>(() => Visibility2D.HasLineOfSight(null!, Vector2.Zero, Vector2.One, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Visibility2D.HasLineOfSight(scene, Vector2.Zero, new Vector2(float.NaN, 0f), 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Visibility2D.HasLineOfSight(scene, Vector2.Zero, Vector2.One, -1f));
    }

    [Fact]
    public void Components_ValidateInputsAndDefaults()
    {
        var sensor = new VisibilitySensor2D();
        Assert.True(sensor.Enabled);
        Assert.True(sensor.RequireLineOfSight);
        Assert.Equal(6f, sensor.Radius);
        Assert.Equal(360f, sensor.FieldOfViewDegrees);
        Assert.Equal(Vector2.UnitX, sensor.Direction);
        Assert.Empty(sensor.VisibleTargets);

        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.Radius = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.Radius = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.FieldOfViewDegrees = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.FieldOfViewDegrees = 360.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.FieldOfViewDegrees = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.Direction = Vector2.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.Direction = new Vector2(float.NaN, 1f));

        sensor.Direction = new Vector2(3f, 4f);
        Assert.Equal(new Vector2(0.6f, 0.8f), sensor.Direction);

        var target = new VisibilityTarget2D();
        Assert.True(target.Enabled);
        Assert.Equal(VisibilityShapeKind.Circle, target.Shape);
        Assert.Equal(0.5f, target.CircleRadius);
        Assert.Equal(Vector2.One, target.BoxSize);
        Assert.NotNull(target.Polygon);

        Assert.Throws<ArgumentOutOfRangeException>(() => target.Shape = (VisibilityShapeKind)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => target.CircleRadius = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => target.CircleRadius = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => target.BoxSize = new Vector2(1f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => target.BoxSize = new Vector2(1f, float.NaN));
        Assert.Throws<ArgumentNullException>(() => target.Polygon = null!);
    }

    [Fact]
    public void SensorSystem_DetectsTargetsInConeAndRange_AndRaisesEnterExitOnce()
    {
        var scene = new SceneType("sensor-cone");
        var sensorEntity = scene.CreateEntity("Guard");
        var sensor = sensorEntity.AddComponent<VisibilitySensor2D>();
        sensor.Radius = 5f;
        sensor.FieldOfViewDegrees = 90f;
        sensor.Direction = new Vector2(1f, 0f);

        var visible = CreateTarget(scene, "Visible", new Vector3(3f, 0f, 0f), 0.4f);
        var corner = CreateTarget(scene, "Corner", new Vector3(3f, 2f, 0f), 0.4f);
        CreateTarget(scene, "Behind", new Vector3(-3f, 0f, 0f), 0.4f);
        CreateTarget(scene, "OutsideCone", new Vector3(1f, 3f, 0f), 0.4f);
        CreateTarget(scene, "Far", new Vector3(8f, 0f, 0f), 0.4f);

        var system = new VisibilitySensorSystem();
        var entered = new List<string>();
        var exited = new List<string>();
        system.TargetEntered += (_, detection) => entered.Add(detection.Entity.Name);
        system.TargetExited += (_, detection) => exited.Add(detection.Entity.Name);

        system.Step(scene);

        Assert.Equal(2, sensor.VisibleTargets.Count);
        var names = sensor.VisibleTargets.Select(detection => detection.Entity.Name).Order().ToArray();
        Assert.Equal(["Corner", "Visible"], names);
        Assert.Equal(["Corner", "Visible"], entered.Order());
        Assert.Empty(exited);

        var visibleDetection = sensor.VisibleTargets.Single(detection => ReferenceEquals(detection.Entity, visible));
        Assert.Equal(3f, visibleDetection.Distance, 3);
        Assert.Equal(1f, visibleDetection.VisibleFraction, 3);
        Assert.Same(GetVisibleTargetComponent(scene), visibleDetection.Target);

        system.Step(scene);
        Assert.Equal(2, entered.Count);
        Assert.Empty(exited);

        var wall = scene.CreateEntity("Wall");
        wall.Transform.LocalPosition = new Vector3(1.5f, 0f, 0f);
        wall.AddComponent<BoxOccluder2D>().Size = new Vector2(0.3f, 1f);

        system.Step(scene);
        Assert.Single(sensor.VisibleTargets);
        Assert.Same(corner, sensor.VisibleTargets[0].Entity);
        Assert.Equal(["Visible"], exited);

        sensor.Enabled = false;
        system.Step(scene);
        Assert.Empty(sensor.VisibleTargets);
        Assert.Equal(["Corner", "Visible"], exited.Order());

        sensor.Enabled = true;
        system.Step(scene);
        Assert.Single(sensor.VisibleTargets);
        Assert.Same(corner, sensor.VisibleTargets[0].Entity);
        Assert.Equal(3, entered.Count);
        Assert.Equal(2, entered.Count(name => name == "Corner"));
    }

    [Fact]
    public void SensorSystem_SamplesTargetShapes_AndIgnoresOwnOccluders()
    {
        var scene = new SceneType("sensor-shapes");
        var sensorEntity = scene.CreateEntity("Sensor");
        sensorEntity.AddComponent<BoxOccluder2D>().Size = new Vector2(0.5f, 0.5f);
        var sensor = sensorEntity.AddComponent<VisibilitySensor2D>();
        sensor.Radius = 10f;

        var boxEntity = scene.CreateEntity("BoxTarget");
        boxEntity.Transform.LocalPosition = new Vector3(3f, 0f, 0f);
        boxEntity.AddComponent<BoxOccluder2D>().Size = new Vector2(1f, 1f);
        var boxTarget = boxEntity.AddComponent<VisibilityTarget2D>();
        boxTarget.Shape = VisibilityShapeKind.Box;
        boxTarget.BoxSize = new Vector2(1f, 1f);

        var wall = scene.CreateEntity("PartialWall");
        wall.Transform.LocalPosition = new Vector3(1.5f, 0f, 0f);
        wall.AddComponent<BoxOccluder2D>().Size = new Vector2(0.3f, 0.4f);

        var system = new VisibilitySensorSystem();
        system.Step(scene);

        Assert.Single(sensor.VisibleTargets);
        var partial = sensor.VisibleTargets[0];
        Assert.Same(boxEntity, partial.Entity);
        Assert.Same(boxTarget, partial.Target);
        Assert.InRange(partial.VisibleFraction, 0.1f, 0.999f);

        wall.GetComponent<BoxOccluder2D>()!.Size = new Vector2(0.3f, 1.4f);
        system.Step(scene);
        Assert.Empty(sensor.VisibleTargets);

        var polygonEntity = scene.CreateEntity("PolygonTarget");
        polygonEntity.Transform.LocalPosition = new Vector3(0f, 3f, 0f);
        var polygonTarget = polygonEntity.AddComponent<VisibilityTarget2D>();
        polygonTarget.Shape = VisibilityShapeKind.Polygon;
        polygonTarget.Polygon = new Polygon2D(
        [
            new Vector2(-0.5f, -0.5f),
            new Vector2(0.5f, -0.5f),
            new Vector2(0f, 0.5f),
        ]);
        scene.DestroyEntity(wall);

        system.Step(scene);
        Assert.Equal(2, sensor.VisibleTargets.Count);
        Assert.Contains(sensor.VisibleTargets, detection => ReferenceEquals(detection.Entity, polygonEntity));
        Assert.Contains(sensor.VisibleTargets, detection => detection.VisibleFraction > 0f);
    }

    [Fact]
    public void SensorSystem_FullCircleTrigger_CanIgnoreOrRequireOccluders()
    {
        var scene = new SceneType("sensor-light-trigger");
        var sensorEntity = scene.CreateEntity("Lamp");
        var sensor = sensorEntity.AddComponent<VisibilitySensor2D>();
        sensor.Radius = 4f;
        sensor.FieldOfViewDegrees = 360f;

        var targetEntity = scene.CreateEntity("Player");
        targetEntity.Transform.LocalPosition = new Vector3(-3f, 0f, 0f);
        targetEntity.AddComponent<VisibilityTarget2D>().CircleRadius = 0.4f;

        var system = new VisibilitySensorSystem();
        var transitions = new List<string>();
        system.TargetEntered += (_, detection) => transitions.Add("enter:" + detection.Entity.Name);
        system.TargetExited += (_, detection) => transitions.Add("exit:" + detection.Entity.Name);

        system.Step(scene);
        Assert.Single(sensor.VisibleTargets);
        Assert.Equal(["enter:Player"], transitions);

        var wall = scene.CreateEntity("Wall");
        wall.Transform.LocalPosition = new Vector3(-1.5f, 0f, 0f);
        wall.AddComponent<BoxOccluder2D>().Size = new Vector2(0.3f, 1.2f);

        system.Step(scene);
        Assert.Empty(sensor.VisibleTargets);
        Assert.Equal(["enter:Player", "exit:Player"], transitions);

        sensor.RequireLineOfSight = false;
        system.Step(scene);
        Assert.Single(sensor.VisibleTargets);
        Assert.Equal(["enter:Player", "exit:Player", "enter:Player"], transitions);
    }

    [Fact]
    public void SensorSystem_CleansUpDestroyedOrDisabledEntitiesAndValidatesScene()
    {
        var scene = new SceneType("sensor-cleanup");
        var sensorEntity = scene.CreateEntity("Sensor");
        var sensor = sensorEntity.AddComponent<VisibilitySensor2D>();
        sensor.Radius = 6f;

        var targetEntity = scene.CreateEntity("Target");
        targetEntity.Transform.LocalPosition = new Vector3(2f, 0f, 0f);
        var target = targetEntity.AddComponent<VisibilityTarget2D>();

        var system = new VisibilitySensorSystem();
        var transitions = new List<string>();
        system.TargetEntered += (_, detection) => transitions.Add("enter:" + detection.Entity.Name);
        system.TargetExited += (_, detection) => transitions.Add("exit:" + detection.Entity.Name);

        Assert.Throws<ArgumentNullException>(() => system.Step(null!));

        system.Step(scene);
        Assert.Single(sensor.VisibleTargets);

        target.Enabled = false;
        system.Step(scene);
        Assert.Empty(sensor.VisibleTargets);
        Assert.Equal(["enter:Target", "exit:Target"], transitions);

        target.Enabled = true;
        system.Step(scene);
        Assert.Single(sensor.VisibleTargets);

        scene.DestroyEntity(targetEntity);
        system.Step(scene);
        Assert.Empty(sensor.VisibleTargets);
        Assert.Equal(["enter:Target", "exit:Target", "enter:Target", "exit:Target"], transitions);

        targetEntity = scene.CreateEntity("Target2");
        targetEntity.Transform.LocalPosition = new Vector3(1f, 0f, 0f);
        targetEntity.AddComponent<VisibilityTarget2D>();
        system.Step(scene);
        Assert.Single(sensor.VisibleTargets);

        scene.DestroyEntity(sensorEntity);
        system.Step(scene);
        Assert.Empty(sensor.VisibleTargets);
        Assert.Equal(6, transitions.Count);
        Assert.Equal("exit:Target2", transitions[^1]);
    }

    private static Entity CreateTarget(SceneType scene, string name, Vector3 position, float radius)
    {
        var entity = scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var target = entity.AddComponent<VisibilityTarget2D>();
        target.CircleRadius = radius;
        return entity;
    }

    private static VisibilityTarget2D GetVisibleTargetComponent(SceneType scene) =>
        scene.Entities.Single(entity => entity.Name == "Visible").GetComponent<VisibilityTarget2D>()!;
}
