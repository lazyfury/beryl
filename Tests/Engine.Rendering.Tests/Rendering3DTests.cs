using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering.Tests;

public class Rendering3DTests
{
    [Fact]
    public void Camera3D_DefaultsAndValidation()
    {
        var camera = new Camera3D();
        Assert.Equal(new Vector3(0f, 0f, 5f), camera.Position);
        Assert.Equal(Vector3.Zero, camera.Target);
        Assert.Equal(Vector3.UnitY, camera.Up);
        Assert.Equal(60f, camera.FieldOfView);
        Assert.Equal(0.1f, camera.NearPlane);
        Assert.Equal(100f, camera.FarPlane);

        Assert.Throws<ArgumentOutOfRangeException>(() => camera.FieldOfView = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.FieldOfView = 180f);
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.NearPlane = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.FarPlane = camera.NearPlane);
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.Up = Vector3.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.GetProjectionMatrix(0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.GetProjectionMatrix(float.NaN));
    }

    [Fact]
    public void Camera3D_MatricesMapTargetToCenterAndRespectHandedness()
    {
        var camera = new Camera3D
        {
            Position = new Vector3(0f, 0f, 5f),
            Target = Vector3.Zero,
            FieldOfView = 60f,
        };
        var viewProjection = camera.GetViewProjectionMatrix(16f / 9f);

        var target = Vector4.Transform(new Vector4(Vector3.Zero, 1f), viewProjection);
        Assert.Equal(0f, target.X / target.W, 4);
        Assert.Equal(0f, target.Y / target.W, 4);
        Assert.InRange(target.Z / target.W, 0f, 1f);

        // In right-handed coordinates with +Y up, +X world maps to +X clip and +Y world to +Y clip.
        var right = Vector4.Transform(new Vector4(1f, 0f, 0f, 1f), viewProjection);
        var up = Vector4.Transform(new Vector4(0f, 1f, 0f, 1f), viewProjection);
        Assert.True(right.X / right.W > 0f);
        Assert.True(up.Y / up.W > 0f);
    }

    [Fact]
    public void Camera3D_PerspectiveAspectAndNearFarClip()
    {
        var camera = new Camera3D { Position = new Vector3(0f, 0f, 5f), NearPlane = 1f, FarPlane = 10f };
        var wide = camera.GetProjectionMatrix(2f);
        var narrow = camera.GetProjectionMatrix(1f);

        var edge = Vector4.Transform(new Vector4(1f, 0f, 0f, 1f), wide);
        var narrowEdge = Vector4.Transform(new Vector4(1f, 0f, 0f, 1f), narrow);
        Assert.True(MathF.Abs(narrowEdge.X) > MathF.Abs(edge.X));

        // Camera at z=5 looking down -Z: world z=4 is at near distance 1, world z=-5 at far distance 10.
        var viewProjection = camera.GetViewProjectionMatrix(1f);
        var nearClip = Vector4.Transform(new Vector4(0f, 0f, 4f, 1f), viewProjection);
        var farClip = Vector4.Transform(new Vector4(0f, 0f, -5f, 1f), viewProjection);
        Assert.InRange(nearClip.Z / nearClip.W, -0.01f, 0.01f);
        Assert.InRange(farClip.Z / farClip.W, 0.99f, 1.01f);
    }

    [Fact]
    public void Camera3D_DegenerateViewThrows()
    {
        var camera = new Camera3D { Position = new Vector3(1f, 1f, 1f), Target = new Vector3(1f, 1f, 1f) };
        Assert.Throws<InvalidOperationException>(() => camera.GetViewMatrix());

        var collinear = new Camera3D { Position = new Vector3(0f, 5f, 0f), Target = Vector3.Zero, Up = Vector3.UnitY };
        Assert.Throws<InvalidOperationException>(() => collinear.GetViewMatrix());
    }

    [Fact]
    public void Mesh_CreateUploadsBuffersAndDisposes()
    {
        var device = new FakeGraphicsDevice();
        var vertices = new[]
        {
            new MeshVertex(new Vector3(0f, 0f, 0f), Vector3.UnitZ, Color.White, Vector2.Zero),
            new MeshVertex(new Vector3(1f, 0f, 0f), Vector3.UnitZ, Color.White, Vector2.UnitX),
            new MeshVertex(new Vector3(0f, 1f, 0f), Vector3.UnitZ, Color.White, Vector2.UnitY),
        };
        var indices = new ushort[] { 0, 1, 2 };

        var mesh = Mesh.Create(device, vertices, indices);

        Assert.Equal(3, mesh.VertexCount);
        Assert.Equal(3, mesh.IndexCount);
        Assert.Equal(2, device.Buffers.Count);
        Assert.Single(device.VertexArrays);
        Assert.Equal(3 * MeshVertex.SizeInBytes, device.Buffers[0].Updates[0].Length);
        Assert.Equal(6, device.Buffers[1].Updates[0].Length);

        mesh.Dispose();
        mesh.Dispose();
        Assert.All(device.Buffers, buffer => Assert.True(buffer.IsDisposed));
        Assert.True(device.VertexArrays[0].IsDisposed);
    }

    [Fact]
    public void Mesh_ValidationRejectsInvalidInput()
    {
        var device = new FakeGraphicsDevice();
        var vertex = new[] { new MeshVertex(Vector3.Zero, Vector3.UnitY, Color.White, Vector2.Zero) };

        Assert.Throws<ArgumentNullException>(() => Mesh.Create(null!, vertex, [0, 0, 0]));
        Assert.Throws<ArgumentException>(() => Mesh.Create(device, [], [0, 0, 0]));
        Assert.Throws<ArgumentException>(() => Mesh.Create(device, vertex, []));
        Assert.Throws<ArgumentException>(() => Mesh.Create(device, vertex, [0, 0]));
        Assert.Throws<ArgumentException>(() => Mesh.Create(device, vertex, [1, 0, 0]));
        Assert.Throws<InvalidOperationException>(() => Mesh.Create(new FakeGraphicsDevice { IsInitialized = false }, vertex, [0, 0, 0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreateCube(device, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreatePlane(device, 0f, 1f));
    }

    [Fact]
    public void MeshPrimitives_HaveExpectedGeometryAndNormals()
    {
        var device = new FakeGraphicsDevice();
        using var cube = Mesh.CreateCube(device, 2f);
        using var plane = Mesh.CreatePlane(device, 4f, 6f);

        Assert.Equal(24, cube.VertexCount);
        Assert.Equal(36, cube.IndexCount);
        Assert.Equal(4, plane.VertexCount);
        Assert.Equal(6, plane.IndexCount);

        var cubeVertexBytes = device.Buffers[0].Updates[^1];
        var cubeVertices = MemoryMarshal.Cast<byte, MeshVertex>(cubeVertexBytes);
        Assert.Equal(24, cubeVertices.Length);
        Assert.All(cubeVertices.ToArray(), vertex =>
        {
            Assert.InRange(MathF.Abs(vertex.Position.X), 1f, 1f);
            Assert.InRange(MathF.Abs(vertex.Position.Y), 1f, 1f);
            Assert.InRange(MathF.Abs(vertex.Position.Z), 1f, 1f);
            Assert.InRange(vertex.Normal.Length(), 0.99f, 1.01f);
        });

        var planeVertexBytes = device.Buffers[2].Updates[^1];
        var planeVertices = MemoryMarshal.Cast<byte, MeshVertex>(planeVertexBytes);
        Assert.Equal(4, planeVertices.Length);
        Assert.All(planeVertices.ToArray(), vertex =>
        {
            Assert.Equal(0f, vertex.Position.Y, 4);
            Assert.Equal(Vector3.UnitY, vertex.Normal);
        });
    }

    [Fact]
    public void Mesh_Dice_GeneratesRoundedCubeWithMathematicalPips()
    {
        var device = new FakeGraphicsDevice();
        var body = Color.FromBytes(250, 240, 220);
        var ink = Color.FromBytes(20, 30, 40);
        using var dice = Mesh.CreateDice(device, 2f, body, ink, pipSegments: 8, edgeBevel: 0.08f, bevelSegments: 4);

        // Rounded cube faces: 6 faces x 10x10 non-uniform grid vertices (4 segments per rounded band); pips: 21 x (1 center + 8 ring).
        var faceVertices = 6 * 10 * 10;
        var faceIndices = 6 * 9 * 9 * 6;
        Assert.Equal(faceVertices + (21 * 9), dice.VertexCount);
        Assert.Equal(faceIndices + (21 * 8 * 3), dice.IndexCount);

        var vertices = MemoryMarshal.Cast<byte, MeshVertex>(device.Buffers[0].Updates[^1]).ToArray();
        Assert.Equal(dice.VertexCount, vertices.Length);

        var bodyCount = vertices.Count(vertex => vertex.Color == body);
        var inkCount = vertices.Count(vertex => vertex.Color == ink);
        Assert.Equal(faceVertices, bodyCount);
        Assert.Equal(21 * 9, inkCount);

        // Pips per face: +Z=1, -Z=6, +X=2, -X=5, +Y=3, -Y=4; each pip contributes 9 vertices.
        Assert.Equal(1 * 9, vertices.Count(v => v.Color == ink && v.Normal == Vector3.UnitZ));
        Assert.Equal(6 * 9, vertices.Count(v => v.Color == ink && v.Normal == -Vector3.UnitZ));
        Assert.Equal(2 * 9, vertices.Count(v => v.Color == ink && v.Normal == Vector3.UnitX));
        Assert.Equal(5 * 9, vertices.Count(v => v.Color == ink && v.Normal == -Vector3.UnitX));
        Assert.Equal(3 * 9, vertices.Count(v => v.Color == ink && v.Normal == Vector3.UnitY));
        Assert.Equal(4 * 9, vertices.Count(v => v.Color == ink && v.Normal == -Vector3.UnitY));

        // Rounded edges/corners produce smooth non-axis normals on body vertices.
        Assert.Contains(vertices, vertex =>
            vertex.Color == body &&
            MathF.Abs(vertex.Normal.X) > 0.01f &&
            MathF.Abs(vertex.Normal.Y) > 0.01f &&
            MathF.Abs(vertex.Normal.Z) > 0.01f);
        Assert.Contains(vertices, vertex =>
            vertex.Color == body &&
            MathF.Abs(vertex.Normal.X) > 0.01f &&
            MathF.Abs(vertex.Normal.Z) > 0.01f &&
            MathF.Abs(vertex.Normal.Y) < 1e-4f);

        // Body/pips stay within the rounded bounds (flat face plane at +-half, pips lifted slightly).
        Assert.All(vertices, vertex =>
        {
            Assert.InRange(MathF.Abs(vertex.Position.X), 0f, 1.01f);
            Assert.InRange(MathF.Abs(vertex.Position.Y), 0f, 1.01f);
            Assert.InRange(MathF.Abs(vertex.Position.Z), 0f, 1.01f);
            Assert.InRange(vertex.Normal.Length(), 0.999f, 1.001f);
        });

        // Sharp cube configuration (bevel 0, 1 segment) still produces the plain 24-vertex cube surface.
        using var sharp = Mesh.CreateDice(device, 1f, pipSegments: 3, edgeBevel: 0f, bevelSegments: 1);
        var sharpBodyVertices = 6 * 2 * 2;
        Assert.Equal(sharpBodyVertices + (21 * 4), sharp.VertexCount);
        Assert.Equal(36 + (21 * 3 * 3), sharp.IndexCount);

        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreateDice(device, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreateDice(device, 1f, pipSegments: 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreateDice(device, 1f, pipSegments: 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreateDice(device, 1f, edgeBevel: -0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreateDice(device, 1f, edgeBevel: 0.3f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreateDice(device, 1f, bevelSegments: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mesh.CreateDice(device, 1f, bevelSegments: 17));
    }

    [Fact]
    public void Renderer3D_BeginDrawEnd_SetsStateUniformsAndStats()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer3D(device, new FakeLogger());
        using var mesh = Mesh.CreateCube(device, 1f);
        var camera = new Camera3D();

        renderer.Begin(camera);
        renderer.DrawMesh(Matrix4x4.CreateTranslation(1f, 2f, 3f), mesh, null, Color.White);
        renderer.End();

        Assert.Equal(new[] { true, false }, device.DepthTestStates);
        Assert.Equal(new[] { 36 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer3DStats(1, 12), renderer.Stats);

        var shader = Assert.Single(device.Shaders);
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uViewProjection");
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uModel");
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uNormalMatrix");
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uColor");
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uLightDirection");
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uLightColor");
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uAmbientColor");
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uTexture" && Assert.IsType<int>(uniform.Value) == 0);
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uAlphaCutoff" && Assert.IsType<float>(uniform.Value) == 0f);
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uTextureTiling" && Assert.IsType<Vector2>(uniform.Value) == Vector2.One);
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uTextureOffset" && Assert.IsType<Vector2>(uniform.Value) == Vector2.Zero);
        Assert.Equal(new[] { true, false }, device.CullingStates);
        Assert.Equal(new[] { CullFaceMode.Back }, device.CullFaceModes);
        Assert.Contains("discard", shader.Description.FragmentSource);
        Assert.Contains("uAlphaCutoff", shader.Description.FragmentSource);
        Assert.Contains("uNormalMatrix", shader.Description.VertexSource);
    }

    [Fact]
    public void Renderer3D_DrawMesh_AppliesMaterialOptionsAndCullModes()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer3D(device, new FakeLogger());
        using var mesh = Mesh.CreateCube(device, 1f);

        renderer.Begin(new Camera3D());
        renderer.DrawMesh(Matrix4x4.Identity, mesh, null, Color.White);
        renderer.DrawMesh(
            Matrix4x4.Identity,
            mesh,
            null,
            Color.White,
            alphaCutoff: 0.5f,
            textureTiling: new Vector2(2f, 3f),
            textureOffset: new Vector2(0.25f, 0.75f),
            cullMode: CullMode.None);
        renderer.DrawMesh(
            Matrix4x4.Identity,
            mesh,
            null,
            Color.White,
            alphaCutoff: 0f,
            textureTiling: Vector2.One,
            textureOffset: Vector2.Zero,
            cullMode: CullMode.Front);
        renderer.DrawMesh(
            Matrix4x4.Identity,
            mesh,
            null,
            Color.White,
            alphaCutoff: 0f,
            textureTiling: Vector2.One,
            textureOffset: Vector2.Zero,
            cullMode: CullMode.Back);
        renderer.End();

        Assert.Equal(new[] { true, false, true, true, false }, device.CullingStates);
        Assert.Equal(new[] { CullFaceMode.Back, CullFaceMode.Front, CullFaceMode.Back }, device.CullFaceModes);

        var shader = Assert.Single(device.Shaders);
        var alphaValues = shader.Uniforms.Where(u => u.Name == "uAlphaCutoff").Select(u => (float)u.Value).ToArray();
        Assert.Equal([0f, 0.5f, 0f], alphaValues);
        var tilingValues = shader.Uniforms.Where(u => u.Name == "uTextureTiling").Select(u => (Vector2)u.Value).ToArray();
        Assert.Equal([Vector2.One, new Vector2(2f, 3f), Vector2.One], tilingValues);
        var offsetValues = shader.Uniforms.Where(u => u.Name == "uTextureOffset").Select(u => (Vector2)u.Value).ToArray();
        Assert.Equal([Vector2.Zero, new Vector2(0.25f, 0.75f), Vector2.Zero], offsetValues);
        Assert.Equal(new Renderer3DStats(4, 48), renderer.Stats);
    }

    [Fact]
    public void Renderer3D_NormalMatrixIsInverseTranspose_AndMaterialUniformsAreCached()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer3D(device, new FakeLogger());
        using var mesh = Mesh.CreateCube(device, 1f);
        var model = Matrix4x4.CreateScale(2f, 1f, 1f) * Matrix4x4.CreateTranslation(5f, 6f, 7f);

        renderer.Begin(new Camera3D());
        renderer.DrawMesh(model, mesh, null, Color.White, 0.25f, new Vector2(2f, 2f), new Vector2(0.1f, 0.2f));
        renderer.DrawMesh(model, mesh, null, Color.White, 0.25f, new Vector2(2f, 2f), new Vector2(0.1f, 0.2f));
        renderer.DrawMesh(Matrix4x4.CreateScale(0f), mesh, null, Color.White, 0.25f, new Vector2(2f, 2f), new Vector2(0.1f, 0.2f));
        renderer.End();

        var shader = Assert.Single(device.Shaders);
        var normalMatrices = shader.Uniforms
            .Where(u => u.Name == "uNormalMatrix")
            .Select(u => Assert.IsType<Matrix4x4>(u.Value))
            .ToArray();
        Assert.Equal(3, normalMatrices.Length);
        Assert.Equal(0.5f, normalMatrices[0].M11, 4);
        Assert.Equal(1f, normalMatrices[0].M22, 4);
        Assert.Equal(1f, normalMatrices[0].M33, 4);
        Assert.Equal(0f, normalMatrices[0].M41, 4);
        Assert.Equal(0f, normalMatrices[0].M42, 4);
        Assert.Equal(0f, normalMatrices[0].M43, 4);
        Assert.Equal(Matrix4x4.Identity, normalMatrices[2]);

        Assert.Equal(3, shader.Uniforms.Count(u => u.Name == "uModel"));
        Assert.Single(shader.Uniforms, u => u.Name == "uColor");
        Assert.Single(shader.Uniforms, u => u.Name == "uAlphaCutoff");
        Assert.Single(shader.Uniforms, u => u.Name == "uTextureTiling");
        Assert.Single(shader.Uniforms, u => u.Name == "uTextureOffset");
    }

    [Fact]
    public void Renderer3D_MaterialValidationAndDrawSceneForwardsProperties()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer3D(device, new FakeLogger());
        using var cube = Mesh.CreateCube(device, 1f);
        var camera = new Camera3D();

        renderer.Begin(camera);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            renderer.DrawMesh(Matrix4x4.Identity, cube, null, Color.White, -0.1f, Vector2.One, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            renderer.DrawMesh(Matrix4x4.Identity, cube, null, Color.White, 1.1f, Vector2.One, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            renderer.DrawMesh(Matrix4x4.Identity, cube, null, Color.White, float.NaN, Vector2.One, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            renderer.DrawMesh(Matrix4x4.Identity, cube, null, Color.White, 0f, Vector2.Zero, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            renderer.DrawMesh(Matrix4x4.Identity, cube, null, Color.White, 0f, new Vector2(1f, float.NaN), Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            renderer.DrawMesh(Matrix4x4.Identity, cube, null, Color.White, 0f, Vector2.One, new Vector2(float.NaN, 0f)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            renderer.DrawMesh(Matrix4x4.Identity, cube, null, Color.White, 0f, Vector2.One, Vector2.Zero, (CullMode)99));
        renderer.End();

        var gameObject = new SceneType("material").CreateEntity("Crate");
        var meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.Mesh = cube;
        meshRenderer.AlphaCutoff = 0.4f;
        meshRenderer.TextureTiling = new Vector2(2f, 2f);
        meshRenderer.TextureOffset = new Vector2(0.1f, 0.2f);
        meshRenderer.CullMode = CullMode.None;

        Assert.Throws<ArgumentOutOfRangeException>(() => meshRenderer.AlphaCutoff = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => meshRenderer.AlphaCutoff = 1.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => meshRenderer.TextureTiling = Vector2.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => meshRenderer.TextureOffset = new Vector2(0f, float.PositiveInfinity));

        var sceneDevice = new FakeGraphicsDevice();
        using var sceneRenderer = new Renderer3D(sceneDevice, new FakeLogger());
        using var sceneMesh = Mesh.CreateCube(sceneDevice);
        meshRenderer.Mesh = sceneMesh;
        var scene = new SceneType("material");
        var entity = scene.CreateEntity("Crate");
        entity.AddComponent<MeshRenderer>();
        var rendererComponent = entity.GetComponent<MeshRenderer>()!;
        rendererComponent.Mesh = sceneMesh;
        rendererComponent.AlphaCutoff = 0.4f;
        rendererComponent.TextureTiling = new Vector2(2f, 2f);
        rendererComponent.TextureOffset = new Vector2(0.1f, 0.2f);
        rendererComponent.CullMode = CullMode.None;

        sceneRenderer.DrawScene(scene, camera);

        var shader = Assert.Single(sceneDevice.Shaders);
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uAlphaCutoff" && Assert.IsType<float>(uniform.Value) == 0.4f);
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uTextureTiling" && Assert.IsType<Vector2>(uniform.Value) == new Vector2(2f, 2f));
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uTextureOffset" && Assert.IsType<Vector2>(uniform.Value) == new Vector2(0.1f, 0.2f));
        Assert.Equal(new[] { true, false, false }, sceneDevice.CullingStates);
    }

    [Fact]
    public void Renderer3D_DrawScene_IteratesVisibleMeshRenderers()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer3D(device, new FakeLogger());
        using var cube = Mesh.CreateCube(device, 1f);
        using var plane = Mesh.CreatePlane(device, 4f, 4f);
        var scene = new SceneType("3d");

        var visible = scene.CreateEntity("Cube");
        visible.AddComponent<MeshRenderer>().Mesh = cube;

        var hidden = scene.CreateEntity("Hidden");
        var hiddenRenderer = hidden.AddComponent<MeshRenderer>();
        hiddenRenderer.Mesh = plane;
        hiddenRenderer.Visible = false;

        var noMesh = scene.CreateEntity("NoMesh");
        noMesh.AddComponent<MeshRenderer>();

        renderer.DrawScene(scene, new Camera3D());

        Assert.Equal(new[] { 36 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer3DStats(1, 12), renderer.Stats);
        Assert.Equal(new[] { true, false }, device.DepthTestStates);
    }

    [Fact]
    public void Renderer3D_InvalidStateAndZeroFramebuffer()
    {
        var device = new FakeGraphicsDevice();
        using var renderer = new Renderer3D(device, new FakeLogger());
        using var mesh = Mesh.CreateCube(device);
        var camera = new Camera3D();

        Assert.Throws<InvalidOperationException>(() => renderer.DrawMesh(Matrix4x4.Identity, mesh, null, Color.White));
        Assert.Throws<InvalidOperationException>(() => renderer.End());
        renderer.Begin(camera);
        Assert.Throws<InvalidOperationException>(() => renderer.Begin(camera));
        renderer.End();

        device.FramebufferWidth = 0;
        device.FramebufferHeight = 0;
        device.DepthTestStates.Clear();
        renderer.Begin(camera);
        renderer.DrawMesh(Matrix4x4.Identity, mesh, null, Color.White);
        renderer.End();
        Assert.Empty(device.DrawIndexCounts);
        Assert.Empty(device.DepthTestStates);
        Assert.Equal(default, renderer.Stats);

        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.DirectionalLightDirection = Vector3.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.AmbientColor = new Vector3(float.NaN, 0f, 0f));
    }

    [Fact]
    public void Renderer3D_RequiresInitializedDevice_AndDisposesResources()
    {
        Assert.Throws<InvalidOperationException>(() => new Renderer3D(new FakeGraphicsDevice { IsInitialized = false }, new FakeLogger()));
        Assert.Throws<ArgumentNullException>(() => new Renderer3D(new FakeGraphicsDevice(), null!));

        var device = new FakeGraphicsDevice();
        var renderer = new Renderer3D(device, new FakeLogger());
        renderer.Dispose();
        renderer.Dispose();

        Assert.True(device.Shaders[0].IsDisposed);
        Assert.True(device.Textures[0].IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => renderer.Begin(new Camera3D()));
    }

    private sealed class FakeLogger : ILogger
    {
        public bool IsEnabled(LogLevel level) => false;

        public void Log(LogLevel level, string message, Exception? exception = null)
        {
        }
    }

    private sealed class FakeGraphicsDevice : IGraphicsDevice
    {
        public bool IsInitialized { get; set; } = true;

        public GraphicsDeviceInfo Info { get; } = new()
        {
            Backend = "Fake",
            ApiVersion = new Version(3, 3),
            VersionString = "fake",
            Vendor = "fake",
            Renderer = "fake",
            ShadingLanguageVersion = "330",
        };

        public int FramebufferWidth { get; set; } = 1280;

        public int FramebufferHeight { get; set; } = 720;

        public List<int> DrawIndexCounts { get; } = [];

        public List<bool> DepthTestStates { get; } = [];

        public List<bool> CullingStates { get; } = [];

        public List<CullFaceMode> CullFaceModes { get; } = [];

        public List<FakeShader> Shaders { get; } = [];

        public List<FakeBuffer> Buffers { get; } = [];

        public List<FakeTexture> Textures { get; } = [];

        public List<FakeVertexArray> VertexArrays { get; } = [];

        public void Initialize() => IsInitialized = true;

        public void SetScissor(int x, int y, int width, int height)
        {
        }

        public void ResetScissor()
        {
        }

        public void EnableDepthTest(bool enabled) => DepthTestStates.Add(enabled);

        public void EnableCulling(bool enabled) => CullingStates.Add(enabled);

        public void SetCullFace(CullFaceMode mode) => CullFaceModes.Add(mode);

        public void Clear(Color color)
        {
        }

        public void Present()
        {
        }

        public IShader CreateShader(ShaderDescription description)
        {
            var shader = new FakeShader(description);
            Shaders.Add(shader);
            return shader;
        }

        public IBuffer CreateBuffer(BufferDescription description)
        {
            var buffer = new FakeBuffer(description);
            Buffers.Add(buffer);
            return buffer;
        }

        public ITexture CreateTexture(TextureDescription description)
        {
            var texture = new FakeTexture(description);
            Textures.Add(texture);
            return texture;
        }

        public IVertexArray CreateVertexArray(VertexArrayDescription description)
        {
            var vertexArray = new FakeVertexArray(description);
            VertexArrays.Add(vertexArray);
            return vertexArray;
        }

        public void DrawIndexed(int indexCount) => DrawIndexCounts.Add(indexCount);

        public void Dispose()
        {
        }
    }

    private sealed class FakeShader(ShaderDescription description) : IShader
    {
        public ShaderDescription Description { get; } = description;

        public List<(string Name, object Value)> Uniforms { get; } = [];

        public bool IsDisposed { get; private set; }

        public void Bind()
        {
        }

        public void SetUniform(string name, int value) => Uniforms.Add((name, value));

        public void SetUniform(string name, float value) => Uniforms.Add((name, value));
        public void SetUniform(string name, Vector2 value) => Uniforms.Add((name, value));

        public void SetUniform(string name, Vector3 value) => Uniforms.Add((name, value));

        public void SetUniform(string name, Matrix4x4 value) => Uniforms.Add((name, value));

        public void Dispose() => IsDisposed = true;
    }

    private sealed class FakeBuffer(BufferDescription description) : IBuffer
    {
        public BufferDescription Description { get; } = description;

        public int SizeInBytes => Description.SizeInBytes;

        public List<byte[]> Updates { get; } = [];

        public bool IsDisposed { get; private set; }

        public void UpdateData(ReadOnlySpan<byte> data)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            Updates.Add(data.ToArray());
        }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class FakeTexture(TextureDescription description) : ITexture
    {
        public TextureDescription Description { get; } = description;

        public int Width => Description.Width;

        public int Height => Description.Height;

        public int BindCount { get; private set; }

        public bool IsDisposed { get; private set; }

        public void Bind(int slot) => BindCount++;

        public void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels)
        {
        }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class FakeVertexArray(VertexArrayDescription description) : IVertexArray
    {
        public VertexArrayDescription Description { get; } = description;

        public bool IsDisposed { get; private set; }

        public void Bind()
        {
        }

        public void Dispose() => IsDisposed = true;
    }
}
