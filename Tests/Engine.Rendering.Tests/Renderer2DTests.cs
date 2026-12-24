using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Rendering.Tests;

public class Renderer2DTests
{
    private static readonly Camera2D DefaultCamera = new();

    [Fact]
    public void BeginEnd_WithoutSprites_ProducesNoDrawCalls()
    {
        var (renderer, device) = CreateRenderer();

        renderer.Begin(DefaultCamera);
        Assert.True(renderer.IsDrawing);
        renderer.End();

        Assert.False(renderer.IsDrawing);
        Assert.Empty(device.DrawIndexCounts);
    }

    [Fact]
    public void SingleSprite_DrawsSixIndicesOnEnd_AndUploadsOneQuad()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());
        var fakeTexture = device.Textures[^1];

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);

        Assert.Empty(device.DrawIndexCounts);

        renderer.End();

        Assert.Equal(new[] { 6 }, device.DrawIndexCounts);
        Assert.Equal(1, fakeTexture.BindCount);
        Assert.Equal(0, fakeTexture.LastBoundSlot);

        var vertexBuffer = device.Buffers[0];
        Assert.NotEmpty(vertexBuffer.Updates);
        Assert.Equal(4 * 36, vertexBuffer.Updates[^1].Length);

        var shader = device.Shaders[0];
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uViewProjection");
        Assert.Contains(shader.Uniforms, uniform => uniform.Name == "uTexture" && Assert.IsType<int>(uniform.Value) == 0);
    }

    [Fact]
    public void DrawTriangle_DrawsFourVertexSlot_BatchesWithSpritesAndValidates()
    {
        var (renderer, device) = CreateRenderer();

        renderer.Begin(DefaultCamera);
        renderer.DrawTriangle(
            new Vector2(-0.5f, -0.5f),
            new Vector2(0.5f, -0.5f),
            new Vector2(0f, 0.5f),
            Color.White);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, null, Color.White);

        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.DrawTriangle(
            Vector2.Zero,
            Vector2.One,
            new Vector2(float.NaN, 0f),
            Color.White));

        renderer.End();

        Assert.Equal(new[] { 12 }, device.DrawIndexCounts);
        Assert.Equal(8 * 36, device.Buffers[0].Updates[^1].Length);
        Assert.Equal(2, renderer.Stats.QuadCount);
        Assert.Throws<InvalidOperationException>(() => renderer.DrawTriangle(Vector2.Zero, Vector2.One, Vector2.One, Color.White));
        renderer.Dispose();
        Assert.Throws<ObjectDisposedException>(() => renderer.DrawTriangle(Vector2.Zero, Vector2.One, Vector2.One, Color.White));
    }

    [Fact]
    public void SpritesWithSameTexture_AreBatchedIntoOneDrawCall()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(2f, 0f, 0f), Vector2.One, texture, Color.White);
        renderer.End();

        Assert.Equal(new[] { 12 }, device.DrawIndexCounts);
    }

    [Fact]
    public void TextureChange_FlushesTheCurrentBatch()
    {
        var (renderer, device) = CreateRenderer();
        var first = device.CreateTexture(CreateTextureDescription());
        var second = device.CreateTexture(CreateTextureDescription());

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, first, Color.White);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, second, Color.White);
        renderer.End();

        Assert.Equal(new[] { 6, 6 }, device.DrawIndexCounts);
    }

    [Fact]
    public void NullTextures_UseSharedWhiteTexture_AndBatchTogether()
    {
        var (renderer, device) = CreateRenderer();

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, null, Color.White);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, null, Color.White);
        renderer.End();

        Assert.Equal(new[] { 12 }, device.DrawIndexCounts);
        Assert.Single(device.Textures);
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, device.Textures[0].Description.Pixels.ToArray());
    }

    [Fact]
    public void BatchCapacityLimit_FlushesWhenFull()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());

        renderer.Begin(DefaultCamera);
        for (var index = 0; index < Renderer2D.MaxQuadsPerBatch + 1; index++)
        {
            renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);
        }

        renderer.End();

        Assert.Equal(
            new[] { Renderer2D.MaxQuadsPerBatch * 6, 6 },
            device.DrawIndexCounts);
        Assert.Equal(
            new Renderer2DStats(Renderer2D.MaxQuadsPerBatch + 1, 2, Renderer2D.MaxQuadsPerBatch),
            renderer.Stats);
    }

    [Fact]
    public void SpriteTransform_ProducesExpectedQuadCornersAndUvs()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(2f, 3f, 0f), new Vector2(2f, 2f), texture, Color.White);
        renderer.End();

        var vertexData = device.Buffers[0].Updates[^1];
        var floats = MemoryMarshal.Cast<byte, float>(vertexData);
        Assert.Equal(4 * 9, floats.Length);

        // Vertex 0: top-left corner at world (1, 4, 0), UV (0, 0).
        Assert.Equal(1f, floats[0], 5);
        Assert.Equal(4f, floats[1], 5);
        Assert.Equal(0f, floats[2], 5);
        Assert.Equal(0f, floats[7], 5);
        Assert.Equal(0f, floats[8], 5);

        // Vertex 1: top-right corner at world (3, 4, 0), UV (1, 0).
        Assert.Equal(3f, floats[9], 5);
        Assert.Equal(4f, floats[10], 5);
        Assert.Equal(1f, floats[16], 5);
        Assert.Equal(0f, floats[17], 5);

        // Vertex 2: bottom-right corner at world (3, 2, 0), UV (1, 1).
        Assert.Equal(3f, floats[18], 5);
        Assert.Equal(2f, floats[19], 5);
        Assert.Equal(1f, floats[25], 5);
        Assert.Equal(1f, floats[26], 5);

        // Vertex 3: bottom-left corner at world (1, 2, 0), UV (0, 1).
        Assert.Equal(1f, floats[27], 5);
        Assert.Equal(2f, floats[28], 5);
        Assert.Equal(0f, floats[34], 5);
        Assert.Equal(1f, floats[35], 5);
    }

    [Fact]
    public void BeginScreen_MapsPixelCoordinatesToClipSpace_AndIsExclusiveWithWorldPass()
    {
        var (renderer, device) = CreateRenderer();

        renderer.BeginScreen(800f, 600f);
        Assert.Throws<InvalidOperationException>(() => renderer.Begin(DefaultCamera));
        renderer.End();

        var shader = Assert.Single(device.Shaders);
        var (Name, Value) = Assert.Single(shader.Uniforms, entry => entry.Name == "uViewProjection");
        var matrix = Assert.IsType<Matrix4x4>(Value);

        var bottomLeft = Vector4.Transform(new Vector4(0f, 0f, 0f, 1f), matrix);
        var topRight = Vector4.Transform(new Vector4(800f, 600f, 0f, 1f), matrix);
        Assert.Equal(-1f, bottomLeft.X / bottomLeft.W, 4);
        Assert.Equal(-1f, bottomLeft.Y / bottomLeft.W, 4);
        Assert.Equal(1f, topRight.X / topRight.W, 4);
        Assert.Equal(1f, topRight.Y / topRight.W, 4);
    }

    [Fact]
    public void BeginScreen_ValidatesViewportAndHandlesZeroFramebuffer()
    {
        var (renderer, device) = CreateRenderer();

        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginScreen(0f, 600f));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginScreen(800f, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginScreen(float.NaN, 600f));

        device.FramebufferWidth = 0;
        device.FramebufferHeight = 0;
        renderer.BeginScreen(800f, 600f);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, null, Color.White);
        renderer.End();

        Assert.Empty(device.DrawIndexCounts);
        Assert.Equal(default, renderer.Stats);
    }

    [Fact]
    public void DrawState_EnforcesBeginEndPairing()
    {
        var (renderer, _) = CreateRenderer();

        Assert.Throws<InvalidOperationException>(() => renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, null, Color.White));
        Assert.Throws<InvalidOperationException>(() => renderer.End());

        renderer.Begin(DefaultCamera);
        Assert.Throws<InvalidOperationException>(() => renderer.Begin(DefaultCamera));
        renderer.End();
    }

    [Fact]
    public void ZeroSizedFramebuffer_SkipsDrawingWithoutThrowing()
    {
        var (renderer, device) = CreateRenderer();
        device.FramebufferWidth = 0;
        device.FramebufferHeight = 0;

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, null, Color.White);
        renderer.End();

        Assert.Empty(device.DrawIndexCounts);
        Assert.Equal(default, renderer.Stats);
    }

    [Fact]
    public void Stats_ReportsQuadsDrawCallsAndLargestBatch()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());
        var second = device.CreateTexture(CreateTextureDescription());

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, second, Color.White);
        renderer.End();

        Assert.Equal(new Renderer2DStats(3, 2, 2, 0, 1), renderer.Stats);
        Assert.Equal(new[] { 12, 6 }, device.DrawIndexCounts);
    }

    [Fact]
    public void Stats_ZeroQuads_ReportsZero()
    {
        var (renderer, device) = CreateRenderer();
        _ = device;

        renderer.Begin(DefaultCamera);
        renderer.End();

        Assert.Equal(default, renderer.Stats);
    }

    [Fact]
    public void Dispose_ReleasesOwnedResources_AndIsIdempotent()
    {
        var (renderer, device) = CreateRenderer();

        renderer.Dispose();
        renderer.Dispose();

        Assert.All(device.Shaders, shader => Assert.True(shader.IsDisposed));
        Assert.All(device.Buffers, buffer => Assert.True(buffer.IsDisposed));
        Assert.All(device.VertexArrays, vertexArray => Assert.True(vertexArray.IsDisposed));
        Assert.All(device.Textures, texture => Assert.True(texture.IsDisposed));
        Assert.Throws<ObjectDisposedException>(() => renderer.Begin(DefaultCamera));
    }

    [Fact]
    public void SpriteRenderer_HasExpectedDefaults()
    {
        var sprite = new SpriteRenderer();

        Assert.Null(sprite.Texture);
        Assert.Equal(Color.White, sprite.Color);
        Assert.Equal(Vector2.One, sprite.Size);
        Assert.Null(sprite.SourceRegion);
    }

    [Fact]
    public void TextureRegion_RejectsInvalidBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureRegion(-1, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureRegion(0, -1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureRegion(0, 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureRegion(0, 0, 1, -1));

        var region = new TextureRegion(2, 3, 4, 5);
        Assert.Equal(2, region.X);
        Assert.Equal(3, region.Y);
        Assert.Equal(4, region.Width);
        Assert.Equal(5, region.Height);
    }

    [Fact]
    public void DrawSprite_WithRegion_ProducesExpectedUvs()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(new TextureDescription
        {
            Width = 4,
            Height = 4,
            Pixels = new byte[4 * 4 * 4],
        });

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, new Vector2(2f, 2f), texture, Color.White, new TextureRegion(2, 1, 1, 2));
        renderer.End();

        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1]);

        // Vertex 0 TL: (0.5, 0.25); Vertex 1 TR: (0.75, 0.25);
        Assert.Equal(0.5f, floats[7], 5);
        Assert.Equal(0.25f, floats[8], 5);
        Assert.Equal(0.75f, floats[16], 5);
        Assert.Equal(0.25f, floats[17], 5);

        // Vertex 2 BR: (0.75, 0.75); Vertex 3 BL: (0.5, 0.75).
        Assert.Equal(0.75f, floats[25], 5);
        Assert.Equal(0.75f, floats[26], 5);
        Assert.Equal(0.5f, floats[34], 5);
        Assert.Equal(0.75f, floats[35], 5);
    }

    [Fact]
    public void DrawSprite_DifferentRegionsSameTexture_AreBatchedTogether()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(new TextureDescription
        {
            Width = 8,
            Height = 4,
            Pixels = new byte[8 * 4 * 4],
        });

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White, new TextureRegion(0, 0, 4, 4));
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White, new TextureRegion(4, 0, 4, 4));
        renderer.End();

        Assert.Equal(new[] { 12 }, device.DrawIndexCounts);
        Assert.Equal(8 * 36, device.Buffers[0].Updates[^1].Length);
    }

    [Fact]
    public void DrawSprite_RegionOutOfBounds_ThrowsWithoutCorruptingBatch()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(new TextureDescription
        {
            Width = 4,
            Height = 4,
            Pixels = new byte[4 * 4 * 4],
        });

        renderer.Begin(DefaultCamera);
        Assert.Throws<ArgumentException>(() =>
            renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White, new TextureRegion(3, 0, 2, 1)));
        Assert.Throws<ArgumentException>(() =>
            renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White, new TextureRegion(0, 0, 5, 1)));

        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White, new TextureRegion(0, 0, 4, 4));
        renderer.End();

        Assert.Equal(new[] { 6 }, device.DrawIndexCounts);
        Assert.Equal(4 * 36, device.Buffers[0].Updates[^1].Length);
    }

    [Fact]
    public void DrawSprite_NullTexture_IgnoresRegion()
    {
        var (renderer, device) = CreateRenderer();

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, null, Color.White, new TextureRegion(10, 10, 5, 5));
        renderer.End();

        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1]);
        Assert.Equal(0f, floats[7], 5);
        Assert.Equal(0f, floats[8], 5);
        Assert.Equal(1f, floats[16], 5);
        Assert.Equal(0f, floats[17], 5);
        Assert.Equal(1f, floats[25], 5);
        Assert.Equal(1f, floats[26], 5);
        Assert.Equal(0f, floats[34], 5);
        Assert.Equal(1f, floats[35], 5);
    }

    [Fact]
    public void Culling_SkipsOffscreenSprites_AndCountsThemInStats()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());

        renderer.Begin(DefaultCamera); // visible world x in +-17.78, y in +-10
        renderer.DrawSprite(Matrix4x4.Identity, new Vector2(2f, 2f), texture, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(100f, 0f, 0f), new Vector2(2f, 2f), texture, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(0f, 50f, 0f), new Vector2(2f, 2f), texture, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(16.5f, 0f, 0f), new Vector2(2f, 2f), texture, Color.White);
        renderer.End();

        Assert.Equal(new[] { 12 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer2DStats(2, 1, 2, 2), renderer.Stats);
    }

    [Fact]
    public void Culling_AllOffscreen_ProducesNoDrawCallsOrVertexUploads()
    {
        var (renderer, device) = CreateRenderer();

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(100f, 100f, 0f), Vector2.One, null, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(-100f, -100f, 0f), Vector2.One, null, Color.White);
        renderer.End();

        Assert.Empty(device.DrawIndexCounts);
        Assert.Equal(new Renderer2DStats(0, 0, 0, 2), renderer.Stats);
        Assert.Empty(device.Buffers[0].Updates);
    }

    [Fact]
    public void Culling_Disabled_DrawsOffscreenSprites()
    {
        var (renderer, device) = CreateRenderer();

        renderer.Begin(DefaultCamera, enableCulling: false);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(100f, 100f, 0f), Vector2.One, null, Color.White);
        renderer.End();

        Assert.Equal(new[] { 6 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer2DStats(1, 1, 1, 0), renderer.Stats);
    }

    [Fact]
    public void Culling_UsesTransformedWorldAabbForRotatedSprites()
    {
        var (renderer, device) = CreateRenderer();
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * 0.25f);

        renderer.Begin(DefaultCamera); // half width ~17.7778
        // Center 19 with size 2: unrotated minX = 18 (culled); rotated 45deg AABB minX ~= 17.586 (visible).
        renderer.DrawSprite(Matrix4x4.CreateTranslation(19f, 0f, 0f), new Vector2(2f, 2f), null, Color.White);
        renderer.DrawSprite(
            Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(19f, 0f, 0f),
            new Vector2(2f, 2f),
            null,
            Color.White);
        renderer.End();

        Assert.Equal(new[] { 6 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer2DStats(1, 1, 1, 1), renderer.Stats);
    }

    [Fact]
    public void BeginScreen_DoesNotCullInScreenSpace()
    {
        var (renderer, device) = CreateRenderer();

        renderer.BeginScreen(1280f, 720f);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(-500f, 500f, 0f), Vector2.One, null, Color.White);
        renderer.End();

        Assert.Equal(new[] { 6 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer2DStats(1, 1, 1, 0), renderer.Stats);
    }

    [Fact]
    public void DrawSprites_SortsBySortingOrder_WithStableInsertionTies()
    {
        var (renderer, device) = CreateRenderer();
        var scene = new SceneType("sorting");

        Entity MakeSprite(string name, int order, float x)
        {
            var entity = scene.CreateEntity(name);
            entity.Transform.LocalPosition = new Vector3(x, 0f, 0f);
            var sprite = entity.AddComponent<SpriteRenderer>();
            sprite.Size = new Vector2(2f, 2f);
            sprite.SortingOrder = order;
            return entity;
        }

        MakeSprite("A_Order2", 2, 10f);
        MakeSprite("B_Order0", 0, -6f);
        scene.CreateEntity("NoSprite");
        MakeSprite("C_Order1", 1, 2f);
        MakeSprite("D_Order0", 0, 6f);

        renderer.Begin(DefaultCamera);
        renderer.DrawSprites(scene);
        renderer.End();

        // All sprites use the null/white texture -> one batch; vertex order is the sorted draw order.
        Assert.Equal(new[] { 24 }, device.DrawIndexCounts);
        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        var topLeftXs = new[] { floats[0], floats[36], floats[72], floats[108] };
        Assert.Equal([-7f, 5f, 1f, 9f], topLeftXs);
        Assert.Equal(new Renderer2DStats(4, 1, 4, 0), renderer.Stats);
    }

    [Fact]
    public void DrawSprites_ValidatesPassAndScene()
    {
        var (renderer, _) = CreateRenderer();
        var scene = new SceneType("empty");

        Assert.Throws<ArgumentNullException>(() => renderer.DrawSprites(null!));
        Assert.Throws<InvalidOperationException>(() => renderer.DrawSprites(scene));

        renderer.Begin(DefaultCamera);
        Assert.Throws<ArgumentNullException>(() => renderer.DrawSprites(null!));
        renderer.DrawSprites(scene);
        renderer.End();

        Assert.Equal(new Renderer2DStats(0, 0, 0, 0), renderer.Stats);
    }

    [Fact]
    public void DrawSprite_FlipX_MirrorsTextureCoordinatesHorizontally()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());
        var region = new TextureRegion(0, 0, 1, 1);

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White, region, flipX: true, flipY: false);
        renderer.End();

        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(1f, floats[7], 5);
        Assert.Equal(0f, floats[8], 5);
        Assert.Equal(0f, floats[16], 5);
        Assert.Equal(0f, floats[17], 5);
        Assert.Equal(0f, floats[25], 5);
        Assert.Equal(1f, floats[26], 5);
        Assert.Equal(1f, floats[34], 5);
        Assert.Equal(1f, floats[35], 5);
    }

    [Fact]
    public void DrawSprite_FlipY_MirrorsTextureCoordinatesVertically()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());
        var region = new TextureRegion(0, 0, 1, 1);

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White, region, flipX: false, flipY: true);
        renderer.End();

        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(0f, floats[7], 5);
        Assert.Equal(1f, floats[8], 5);
        Assert.Equal(1f, floats[16], 5);
        Assert.Equal(1f, floats[17], 5);
        Assert.Equal(1f, floats[25], 5);
        Assert.Equal(0f, floats[26], 5);
        Assert.Equal(0f, floats[34], 5);
        Assert.Equal(0f, floats[35], 5);
    }

    [Fact]
    public void DrawSprites_ForwardsFlipFlagsFromSpriteRenderer()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());
        var scene = new SceneType("flip");
        var entity = scene.CreateEntity("Flipped");
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Texture = texture;
        sprite.SourceRegion = new TextureRegion(0, 0, 1, 1);
        sprite.FlipX = true;
        sprite.FlipY = true;

        renderer.Begin(DefaultCamera);
        renderer.DrawSprites(scene);
        renderer.End();

        var floats = MemoryMarshal.Cast<byte, float>(device.Buffers[0].Updates[^1].ToArray());
        Assert.Equal(1f, floats[7], 5);
        Assert.Equal(1f, floats[8], 5);
        Assert.Equal(0f, floats[16], 5);
        Assert.Equal(1f, floats[17], 5);
        Assert.Equal(0f, floats[25], 5);
        Assert.Equal(0f, floats[26], 5);
        Assert.Equal(1f, floats[34], 5);
        Assert.Equal(0f, floats[35], 5);
    }

    [Fact]
    public void Stats_TextureSwitchCount_TracksNonEmptyBatchTextureChanges()
    {
        var (renderer, device) = CreateRenderer();
        var first = device.CreateTexture(CreateTextureDescription());
        var second = device.CreateTexture(CreateTextureDescription());
        var third = device.CreateTexture(CreateTextureDescription());

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, first, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(1f, 0f, 0f), Vector2.One, first, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(2f, 0f, 0f), Vector2.One, second, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(3f, 0f, 0f), Vector2.One, second, Color.White);
        renderer.DrawSprite(Matrix4x4.CreateTranslation(4f, 0f, 0f), Vector2.One, third, Color.White);
        renderer.End();

        Assert.Equal(new[] { 12, 12, 6 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer2DStats(5, 3, 2, 0, 2), renderer.Stats);
    }

    [Fact]
    public void CreateRenderer_RequiresInitializedDevice()
    {
        var device = new FakeGraphicsDevice { IsInitialized = false };

        Assert.Throws<InvalidOperationException>(() => new Renderer2D(device, new FakeLogger()));
    }

    private static (Renderer2D Renderer, FakeGraphicsDevice Device) CreateRenderer()
    {
        var device = new FakeGraphicsDevice();
        var renderer = new Renderer2D(device, new FakeLogger());
        device.DrawIndexCounts.Clear();
        return (renderer, device);
    }

    private static TextureDescription CreateTextureDescription() => new()
    {
        Width = 1,
        Height = 1,
        Pixels = new byte[] { 255, 255, 255, 255 },
    };

    [Fact]
    public void SetBlendMode_FlushesCurrentBatch_AndResetsAfterEnd()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);
        renderer.SetBlendMode(BlendMode.Additive);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);
        renderer.SetBlendMode(BlendMode.Alpha);
        renderer.End();

        Assert.Equal(new[] { BlendMode.Alpha, BlendMode.Additive, BlendMode.Alpha }, device.BlendModes);
        Assert.Equal(new[] { 6, 6 }, device.DrawIndexCounts);
        Assert.Equal(new Renderer2DStats(2, 2, 1, 0), renderer.Stats);
    }

    [Fact]
    public void End_WhenFlushThrows_ResetsDrawingState()
    {
        var (renderer, device) = CreateRenderer();
        var texture = device.CreateTexture(CreateTextureDescription());
        device.ThrowOnDrawIndexed = true;

        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);

        Assert.Throws<InvalidOperationException>(() => renderer.End());
        Assert.False(renderer.IsDrawing);

        device.ThrowOnDrawIndexed = false;
        renderer.Begin(DefaultCamera);
        renderer.DrawSprite(Matrix4x4.Identity, Vector2.One, texture, Color.White);
        renderer.End();

        Assert.Equal(new Renderer2DStats(1, 1, 1, 0), renderer.Stats);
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

        public List<BlendMode> BlendModes { get; } = [];

        public List<FakeShader> Shaders { get; } = [];

        public List<FakeBuffer> Buffers { get; } = [];

        public List<FakeTexture> Textures { get; } = [];

        public List<FakeVertexArray> VertexArrays { get; } = [];

        public void Initialize() => IsInitialized = true;

        public void SetBlendMode(BlendMode mode) => BlendModes.Add(mode);

        public void Clear(Color color)
        {
        }

        public void Present()
        {
        }

        public void SetScissor(int x, int y, int width, int height)
        {
        }

        public void ResetScissor()
        {
        }

        public void EnableDepthTest(bool enabled)
        {
        }

        public void EnableCulling(bool enabled)
        {
        }

        public void SetCullFace(Engine.Graphics.CullFaceMode mode)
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

        public bool ThrowOnDrawIndexed { get; set; }

        public void DrawIndexed(int indexCount)
        {
            if (ThrowOnDrawIndexed)
            {
                throw new InvalidOperationException("draw failed");
            }

            DrawIndexCounts.Add(indexCount);
        }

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

        public void SetUniform(string name, System.Numerics.Vector2 value) => Uniforms.Add((name, value));

        public void SetUniform(string name, System.Numerics.Vector3 value) => Uniforms.Add((name, value));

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

        public int RegionUpdateCount { get; private set; }

        public void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels)
        {
            RegionUpdateCount++;
        }

        public int LastBoundSlot { get; private set; } = -1;

        public bool IsDisposed { get; private set; }

        public void Bind(int slot)
        {
            BindCount++;
            LastBoundSlot = slot;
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
