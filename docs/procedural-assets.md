# Procedural Prototype & Graybox Assets

`Engine.Procedural` provides deterministic runtime generators for prototype/graybox content. No
files or third-party packages are needed; callers own generated `TextureAsset`/`Mesh` objects and must
dispose them on the graphics-context thread before device disposal.

## Textures (`Engine.Procedural.Textures`)

```csharp
using Engine.Procedural.Textures;

var image = ProceduralTextures.CreateImage(ProceduralTextureKind.Checker, new ProceduralTextureOptions
{
    Width = 256, Height = 256, CellSize = 32, Seed = 1,
});
using var texture = ProceduralTextures.CreateTexture(device, ProceduralTextureKind.UvGrid,
    new ProceduralTextureOptions { Width = 256, Height = 256, CellSize = 32 });
```

| Kind | Description |
| --- | --- |
| `SolidColor` | Uniform fill in `PrimaryColor` (whitebox/solid placeholder). |
| `Checker` | Alternating `PrimaryColor`/`SecondaryColor` cells of `CellSize` pixels. |
| `Grid` | `PrimaryColor` background with `SecondaryColor` grid lines every `CellSize` pixels. |
| `UvGrid` | Grid plus center axis lines in `AccentColor` (`DrawAxisLines`). |
| `Noise` | Deterministic value noise blended between primary/secondary using integer `Seed` and `CellSize`. |
| `Gradient` | Linear gradient between primary/secondary at `GradientAngleDegrees` (0 = left→right, 90 = top→bottom). |
| `MarkerCrosshair` | Transparent background with center crosshair/accent center (pivot marker). |
| `MarkerArrow` | Transparent background with upward arrow. |
| `MarkerCircle` | Transparent background with filled circle/ring (player/goal marker). |
| `MarkerBox` | Transparent background with outlined box (blocker/region marker). |

Options: `Width`/`Height` (1–4096), `CellSize`, `LineWidth`, `PrimaryColor`, `SecondaryColor`,
`AccentColor`, `Seed`, `GradientAngleDegrees`, `DrawAxisLines`, `Filter`, `Wrap`. Same inputs always
produce identical RGBA8 pixels. All `Marker*` textures are rasterized with a 4×4 subpixel coverage
grid, producing smooth fractional-alpha edges instead of binary stair-steps; use 256×256 for markers
shown at large screen sizes (the graybox demo does this).

## 3D Prototype Meshes (`Engine.Procedural.Meshes`)

```csharp
using Engine.Procedural.Meshes;

var mesh = PrototypeMeshes.Create(device, PrototypeMeshKind.Stairs, new PrototypeMeshOptions
{
    Width = 2f, Height = 1.5f, Depth = 3f, Steps = 4, Color = PrototypePalette.Ramp,
});
```

| Kind | Geometry (base at Y=0 unless noted) |
| --- | --- |
| `Cube` | Centered box `Width × Height × Depth`. |
| `Plane` | Horizontal XZ plane at Y=0, `Width × Depth`. |
| `Ramp` | Wedge rising toward +Z from Y=0. |
| `Stairs` | Staircase rising toward +Z with `Steps` steps (1–32). |
| `Pillar` | Vertical box `Width × Depth`, height `Height`, base at Y=0. |
| `Wall` | Wall box `Width × Height × Depth`, base at Y=0. |
| `Doorway` | Two posts + lintel (`WallThickness`); validates opening dimensions. |
| `Sphere` | UV sphere centered at origin, `Radius`, `Segments` (3–64), `Rings` (2–64). |
| `Cylinder` | Capped vertical cylinder, `Radius`, `Height`, base at Y=0, `Segments` (3–64). |

All meshes use 16-bit indices (≤65535 vertices), outward normals, UVs and vertex color (`Color`).
Existing `Mesh.CreateCube`/`CreatePlane`/`CreateDice` in `Engine.Rendering` remain available.

## Palette & 2D Quad Helpers (`Engine.Procedural.Prototypes`)

- `PrototypePalette`: `LightGray`, `MidGray`, `DarkGray`, `Floor`, `Wall`, `Ramp`, `Spawn`, `Goal`,
  `Placeholder`, `DefaultTextureSize = 256`, `DefaultCellSize = 32`.
- `Prototype2D.CreateQuad(scene, name, position, size, textureAsset, region?, color?)` creates a scene
  entity with a `SpriteRenderer` using a generated texture/region.
- `Prototype2D.CreateGeneratedQuad(device, scene, ...)` generates a texture and quad together,
  returning `(Entity, TextureAsset)` so the caller can dispose the texture.

## Demo

```bash
dotnet run --project Sandbox/Sandbox.Game -- --demo=graybox
```

Shows a 2D prototype strip (grid/checker/solid/circle/arrow quads) in the lower-left, a 3D graybox
level (UvGrid ground, ramp, stairs, pillars, wall, doorway, checker sphere, cylinder) and a UI HUD.
