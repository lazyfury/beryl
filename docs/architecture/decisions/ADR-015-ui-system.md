# ADR-015: UI System — Retained Tree, Screen-Relative Viewports, Input and Clipping

- **Status:** Accepted (implemented in Phase 10)
- **Date:** 2026-12-23
- **Owner approval:** Approved

## Context

The engine needs screen-space UI (HUD/panels/labels/buttons) that is positioned relative to the
screen and stays anchored on window resize, drawn over the 2D world and receiving mouse input. Text is
provided by `Engine.Text` (ADR-014). Existing infrastructure: `Renderer2D` (batching, alpha blending,
textured quads, region support), `IInputState` logical-pixel mouse coordinates/buttons/scroll,
`Camera2D.ScreenToWorld` for world picking, `IGraphicsDevice` graphics contracts, `AssetManager`
assets. The engine is component-based with Scene entities/Transforms, but UI layout is 2D rect-based
(anchors/offsets) rather than 3D world transforms.

## Problem

What should the UI object model be (Scene entities vs independent retained tree), how should
screen-relative viewports and element layout work, how should UI be rendered/clipped and batched, and
how should pointer input be routed to UI without leaking backend types or breaking existing layers?

## Considered alternatives

**A. Scene entities/components for UI (UIRectTransform/UILabel components on Entities).** Reuses Scene
and serialization direction, but every Entity requires a 3D Transform; UI anchor/rect layout and
screen-space rendering conflict with world transforms/camera, and UI input/clipping still needs a
separate system. Mixes two coordinate models. Rejected for now.

**B. Immediate-mode UI (IMGUI) API (`if (ui.Button("Play"))`).** Very small implementation, but
layout/state/lifetime are tied to per-frame code, harder to test/layout statically, no retained tree
for future inspector/editor/hit-testing and no per-element events. Rejected.

**C. Retained UI tree in `Engine.UI`, independent of Scene (chosen).** `UIViewport`s contain
`UIElement` trees (panels/labels/buttons) with anchor/offset rects; a `UISystem` resolves layout,
renders via `Renderer2D` screen pass, and routes mouse input. World-space text remains a Scene
component (`TextLabel` in `Engine.Text`). Clean separation of screen-space UI from world space and
backend-free, deterministic layout/hit-testing tests.

**D. Third-party UI framework (ImGui.NET etc.).** Fast widgets/debug UI, but adds native/backend
dependencies, bypasses our Renderer2D/text pipeline and ownership rules, and is not a foundation for
custom game UI. Rejected for this milestone.

## Decision

1. **New `Engine.UI` module.** References `Engine.Core` (logging), `Engine.Graphics` (scissor/
   framebuffer info via IGraphicsDevice), `Engine.Input` (IInputState), `Engine.Mathematics` (Color),
   `Engine.Rendering` (Renderer2D), `Engine.Text` (FontFace/text layout/atlas rendering). Must not
   reference `Engine.Scene`, OpenGL/Silk/Platform, or `Engine.Runtime`; public APIs expose only engine/
   System.Numerics types.
2. **Coordinate systems.** Screen/UI layout and hit-testing use **logical client pixels, top-left
   origin, +X right, +Y down** (same as `IInputState.MousePosition`). UI viewport/local coordinates
   also use top-left logical pixels. Rendering uses a logical-pixel screen projection; HiDPI scaling
   maps logical→framebuffer pixels for scissor and rasterizes text at `logical size × framebuffer/
   logical scale`.
3. **Screen-relative `UIViewport`.** Layout rect resolved against screen size:
   `min = AnchorMin * screenSize + OffsetMin`, `max = AnchorMax * screenSize + OffsetMax`, where
   `AnchorMin/AnchorMax` are normalized `[0,1]` screen coordinates and `OffsetMin/OffsetMax` are
   logical pixels. Supports fixed-size anchored panels (top-left HUD, bottom-right minimap, centered
   dialog) and stretched/full-screen viewports; anchors re-resolve automatically on window resize.
   Properties: `SortOrder` (render/input priority, higher on top), `ClipContent`, `Visible`, element
   tree. Invalid/negative resolved sizes are handled deterministically (documented) or rejected.
4. **Retained element tree.** `UIElement` base carries `AnchorMin/AnchorMax/OffsetMin/OffsetMax`
   relative to its parent content rect, `Visible`, `BlocksPointer`, children and resolved `UIRect`.
   Concrete elements: `UIPanel` (background color + optional texture/`TextureRegion`), `UILabel`
   (shared `FontFace`/text layout/atlas, logical-pixel `FontSize`, color, alignment, wrap, line
   spacing), `UIButton` (panel/label states Normal/Hover/Pressed and `Clicked` event). Layout resolves
   top-down in tree order; no auto-layout stacks/grids/scroll views in this milestone.
5. **Rendering.** Additive `Renderer2D.BeginScreen(float viewportWidth, float viewportHeight)`
   establishes an orthographic logical-pixel projection (1 unit = 1 logical pixel, bottom-left origin,
   +Y up); the UI renderer/text layer converts top-left/+Y-down layout rectangles into that space.
   UI panels/labels render as textured/colored quads and text quads through `Renderer2D` (same
   batch/shader/blending).
   Additive `IGraphicsDevice.SetScissor(int x, int y, int width, int height)` / `ResetScissor()` in
   framebuffer pixels (top-left origin contract; OpenGL converts to bottom-left and enables/disables
   `GL_SCISSOR_TEST`); OpenGL backend implements it; test fakes updated.
   `UISystem` draws viewports after the world pass in `SortOrder` (stable insertion order ties): per
   visible viewport, apply scissor when `ClipContent` (viewport logical rect → framebuffer pixels),
   `BeginScreen`, draw panels/labels/buttons in tree order, `End`, reset scissor. One screen pass per
   viewport isolates scissor transitions from batching.
6. **Input and events.** `UISystem.Update(IInputState input, Vector2 screenLogicalSize, float
   deltaSeconds)` resolves layout and routes pointer input: topmost viewport by sort order, topmost
   visible element under cursor respecting viewport clipping and `BlocksPointer`; tracks hover/pressed/
   clicked states; `UIButton.Clicked` fires on press+release over the same button (release outside
   cancels; hidden elements ignored). Exposes `PointerOverUI` so applications can suppress world
   interactions when UI captures pointer. Keyboard focus/navigation, text input/IME, drag, scrolling,
   touch and gamepad are out of scope in this milestone.
7. **Lifecycle/ownership.** `UISystem : IDisposable` owns viewports/element trees (managed) and text
   atlas textures via `TextRenderer` (GPU resources disposed while context current). UI elements
   reference `FontFace`/`ITexture` owned by callers/asset handles; owners keep them alive while drawn
   (mirrors `SpriteRenderer`). UI draws after world; app calls `UISystem.Update` in variable update and
   `UISystem.Draw` in render pass explicitly (no runtime edge).
8. **Dependencies.** New `Engine.UI → Core, Graphics, Input, Mathematics, Rendering, Text` edges;
   `Engine.Text → Assets, Core, Graphics, Mathematics, Rendering, Scene`; `Sandbox.Game → Text, UI`;
   new `Tests/Engine.Text.Tests`/`Tests/Engine.UI.Tests`. `Engine.Rendering` does not reference
   Text/UI; `IGraphicsDevice.SetScissor/ResetScissor` and `Renderer2D.BeginScreen` are additive.

## Consequences

- Screen-relative UI panels/HUD stay anchored across window sizes and DPI scales; world-space text
  labels remain normal scene components affected by the camera/transform hierarchy. One shared text
  pipeline handles both.
- UI layout/hit-testing is deterministic and unit-testable with fake input/graphics devices; rendering
  reuses Renderer2D batching/blending; clipping uses a small additive backend contract.
- Limitations: no auto-layout/stack panels/scroll views, animations, rich text/IME/keyboard navigation,
  UI serialization/editor, or nested clipping; per-viewport screen passes trade batching across
  viewports for correct scissor boundaries; `Renderer2D` interface/fakes must be updated for
  `BeginScreen`; `IGraphicsDevice` implementers/fakes must implement scissor methods (breaking change
  for external IGraphicsDevice implementations, acceptable at this stage).
