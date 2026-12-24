# Visual Design Guide — Colorful Mission Control

**Style name:** Colorful Mission Control
**Version:** 1.0 (adapted for Beryl Sandbox)
**Source:** adapted from `Agent-Game-Style-Guide.md` v1.0 for Beryl's code-drawn desktop demos.
**Implementation:** Sandbox-only tokens/texture helpers in `Sandbox/Sandbox.Game/UI/SandboxTheme.cs`.
No engine APIs, packages or project reference edges are changed by this guide.

## 01. Design Goals and Scope

### 1.1 Goals

Give Beryl's Sandbox demos a light, modular, lightly game-inspired visual language where a viewer
can quickly understand:

- what the current demo or engine capability is;
- what is currently running or simulated;
- what the key controls and interactive actions are;
- which panels are diagnostics, world previews or controls;
- what changed after an interaction.

### 1.2 Scope

Applies to code-drawn desktop demos, HUDs and prototype interfaces rendered by Beryl
(`Renderer2D`, `TextRenderer`, `Engine.UI`). It is a visual/interaction specification; it does not
require a particular framework, image pipeline or external asset set.

### 1.3 Keywords

- **Colorful:** controlled pure-color accents with stable semantics.
- **Modular:** cards and groups with clear boundaries.
- **Legible:** readable hierarchy and contrast first.
- **Responsive:** immediate visual feedback for interactions.
- **Game-inspired:** light mission/status/progress framing without decorative noise.

### 1.4 Non-goals

- No complex 3D scenes or heavy game HUDs.
- No AI-generated art, character illustrations or external background images.
- No decorative animation replacing real state feedback.
- No coupling to a specific UI framework, web stack or image source.

## 02. Visual Language

**Colorful Mission Control:** bright neutral canvas, white content cards, dark neutral typography
and pure functional accent colors with high recognition.

Visual principles:

1. **Information first:** titles, status, progress and actions must read before decoration.
2. **Semantic color:** each color has a stable meaning (purple = primary/core, green = success,
   amber = warning/waiting, coral = danger/error, blue = info/assist).
3. **Bounded cards:** tasks, agents, data and logs are separated by cards/groups. No unbounded
   wall of mixed content.
4. **Restrained decoration:** simple geometry, text, numbers and thin lines only.
5. **Status is not color-only:** pair color with text, icons/shapes or a status label.

Prohibited:

- Gradients (linear, radial, gradient buttons, gradient text, glow backdrops).
- Large complex textures, glassmorphism, blur or strong glow effects.
- Color-only success/failure/warning indicators.
- Decorative charts/numbers/animations with no semantic data.
- Mixing different corner radii, shadows or spacing systems per module.
- External images / AI-generated illustrations; icons and shapes must be drawable by code or come
  from existing project assets.

## 03. Color System

### 3.1 Base Palette

| Role | Hex | Usage |
| --- | --- | --- |
| Primary Purple | `#6657E8` | Core actions, primary selection, main branding accent |
| Success Green | `#19B98A` | Success, completed, healthy/live state |
| Warning Amber | `#FFB547` | Waiting, attention, pending confirmation |
| Danger Coral | `#FF6B78` | Failure, error, destructive/irreversible actions |
| Info Blue | `#36A9E8` | Information, exploration, secondary status |
| Neutral Dark | `#25283A` | Titles, primary text, dark structure |
| Neutral Mid | `#77798B` | Secondary text, captions, supporting copy |
| Neutral Border | `#E8EAF1` | Card borders, dividers |
| Neutral Surface | `#FFFFFF` | Cards, popovers, content surfaces |
| Neutral Canvas | `#F6F7FB` | Page/window background |
| Neutral Disabled | `#B8BBC8` | Disabled state |

### 3.2 Derived State and Tag Colors

These are controlled derivations of the palette for interactive states and the required
"light-tint fill + dark readable text" status tag pattern. Do not introduce other one-off colors;
add a documented token if a real new semantic state appears.

| Token | Hex | Purpose |
| --- | --- | --- |
| `SurfaceAlt` | `#F0F1F6` | Soft neutral inset/thumbnail background |
| `PrimaryHover` / `PrimaryPressed` | `#7A6DF0` / `#5546C8` | Primary button hover/pressed |
| `PrimarySoft` / `PrimaryText` | `#EEECFE` / `#4A3AC7` | Primary tag fill / readable dark label |
| `SuccessSoft` / `SuccessText` | `#E6F8F1` / `#0E7A5C` | Success tag fill / dark label |
| `WarningSoft` / `WarningText` | `#FFF4DF` / `#8A5A00` | Warning tag fill / dark label |
| `DangerSoft` / `DangerText` | `#FFECEE` / `#B23340` | Danger tag fill / dark label |
| `InfoSoft` / `InfoText` | `#E6F4FD` / `#1B6D9C` | Info tag fill / dark label |

### 3.3 Usage Ratio

- Page background and neutral colors: ~65–75%.
- White cards and content surfaces: ~15–25%.
- Functional accents: ~8–12%.
- Warning/error colors only when the corresponding state exists; never as decoration.

Ratios are guidance, not an exact quota.

### 3.4 Color Semantics

- Purple: primary operation / core identity; not success.
- Green: success or healthy/live state; not ordinary decoration.
- Amber: attention/waiting; not failure.
- Coral: error/risk/destructive; not celebration.
- Blue: info/exploration/secondary status.
- Gray: neutral/secondary/disabled content.

### 3.5 Contrast

Body and caption text on cards use `Neutral Dark` or `Neutral Mid`; status tags use a soft fill with
a dark `*Text` label (never white text on a light pastel tag). Primary purple buttons use white text.
Do not use white text on amber/green/blue light fills.

## 04. Layout and Grouping

### 4.1 Information Architecture

Demos can be organized into functional groups (keep consistent naming/layout within each demo):

1. **Overview / Brand:** demo name, one-line summary, `DEMO` tag.
2. **Live Stage:** the world/3D/lighting/graph preview, framed as a group.
3. **Controls / Actions:** primary and secondary actions near their object.
4. **Diagnostics / Stats:** metrics, counts, UI/render stats, logs.
5. **Mission / Activity / Rewards:** only when the demo models tasks, steps or progression; never
   fabricate progress or rewards for decoration.

### 4.2 Grouping Rules

- Every group has a clear title (uppercase overline or card title).
- Related content lives inside one card; unrelated demos/agents/tasks do not share one borderless
  blob.
- Primary actions sit near their target; destructive actions are separated visually and spatially.
- Important status is visible near the top of its card.
- Mobile/resizable layouts: anchor cards to screen corners/edges using `UIViewport` normalized
  anchors.

### 4.3 Spacing System

Base grid: **4 px**.

| Name | Value | Typical use |
| --- | --- | --- |
| XS | 4 px | Icon/text micro gap |
| S | 8 px | Tight control gaps |
| M | 12 px | Inner card rhythm |
| L | 16 px | Card padding, normal module gap |
| XL | 24 px | Between groups |
| XXL | 32 px | Major page sections |

### 4.4 Card Specification

- Background: white `#FFFFFF`.
- Border: `#E8EAF1`, 1 px.
- Radius: normal card 12–16 px; small tags 6–8 px.
- Padding: 16 px (use 20–24 px for dense info).
- Shadow: none by default; use border/structure for hierarchy. Avoid heavy shadows.
- Title, status and main content must have a clear hierarchy.
- Never rely only on card color to separate groups; use title/border/spacing.

## 05. Components

### 5.1 Feature / Agent Card

Suggested content: name, role/summary, current status, current activity, optional capability tags,
and actions related to this item.

Status pattern: colored dot/icon + text label (e.g. `Idle`, `Ready`, `Running`, `Waiting`,
`Success`, `Error`, `Paused`). Running may use a low-frequency pulse but never fast flashing and
never animation-only state.

### 5.2 Mission / Task Card

When applicable: task name, type/priority, short goal, status label, progress bar or step count,
owner/agent, primary action. Use stable status words: Not started, In progress, Waiting for
confirmation, Done, Failed, Cancelled.

### 5.3 Buttons

Hierarchy:

- **Primary:** most important action in the region; one primary per action group. Purple fill,
  white text.
- **Secondary:** common secondary actions. White fill, neutral border, dark text.
- **Tertiary:** low-emphasis actions; text/icon style.
- **Destructive:** irreversible/high-risk actions; coral accent, separated, with confirmation.

Required states: Default, Hover (slight fill/border change), Pressed (darker fill), Focus (clear
outline), Disabled (reduced contrast, no action), Loading (busy indicator, prevent duplicate
submission). Button text uses verbs ("Start Agent", "Pause Task", "Retry Run"), not vague "OK".

### 5.4 Status Tags

- Short (1–3 words), same color/name for the same state across the product.
- Use light tint fill + dark text + 1 px tinted border (see `SandboxUi.AddTag`).
- Tags do not replace detailed errors/explanations and stay smaller than card titles.
- Always include text; color is never the only signal.

### 5.5 Progress Bars

- Solid fill, no gradients.
- Always show percentage or step count as text.
- Unknown progress uses an indeterminate indicator, never a fake percentage.
- Completed state shows an explicit completion label; multi-step tasks may use step indicators.

### 5.6 Metric Cards

Include metric name, current value, unit and an optional explanation/scope. Numbers may be
prominent, but units and meaning must not be hidden.

### 5.7 Activity Log

Entries include time, source (agent/module/system), event name, result status and optional details.
Keep logs scannable; collapse repetitive low-value internal events so they do not crowd controls
or stage areas.

### 5.8 Rewards and Achievements

Level/XP/badge unlock visuals may be more playful but must be tied to real task completion rules or
explicitly labeled simulation. Never award XP for failures or meaningless clicks.

## 06. Interaction and Feedback

Every interactive element must communicate: whether it is operable, selected/triggered, executing,
succeeded, or failed with a next step.

| Interaction | Required feedback |
| --- | --- |
| Hover | Subtle fill/border/position change |
| Click | Immediate pressed feedback |
| Selected | Clear border, fill or marker |
| Loading | Busy indicator + duplicate-submit prevention |
| Success | Success icon/text/result update |
| Error | Error state + understandable reason |
| Disabled | Clearly non-interactive, ignores clicks |
| Focus | Visible keyboard focus outline |

Result feedback:

- Success updates state near the affected object; optional short confirmation.
- Failure keeps context and explains cause/next step.
- Waiting confirmation names exactly what needs confirmation.
- Long-running work shows persistent progress, not only a transient toast.
- Cancel clearly states cancelled/cancelling/not cancellable.

Prevent mistakes: separate destructive actions, require confirmation for high-risk operations,
prevent double submission, keep important state changes traceable.

## 07. Game-like Elements

Game elements organize tasks and feedback; they are not decoration.

- **Level:** long-term progress; define the level-up condition; never show an unexplained number.
- **XP:** tied to explicit events (task completion, validation, milestone); no XP for failure or
  repeated clicks.
- **Mission / Quest:** goal, status, completion condition and outcome; complex tasks can split
  into steps.
- **Achievement:** explicit unlock condition; locked state may be visually subdued but readable.
- **Reward feedback:** brief number change, badge emphasis or light motion; no full-screen flash,
  continuous bouncing or workflow-blocking animation.

## 08. Typography and Icons

Bundled font: **Lato Regular** (`Assets/Fonts/Lato-Regular.ttf`, OFL). Use size/color hierarchy;
do not synthesize fake bold.

| Role | Size (750x450 logical demo scale) | Color | Notes |
| --- | --- | --- | --- |
| Page / demo title | 20–22 px | `TextPrimary` | One per main card |
| Section title / overline | 9–15 px uppercase or title | `PrimaryText` / semantic `*Text` | Overline small caps label |
| Card title | 14–16 px | `TextPrimary` | Short noun phrase |
| Body / stat | 11–12 px | `TextPrimary` | Values and primary copy |
| Caption / subtitle | 10–11 px | `TextSecondary` | Supporting description |
| Micro hint | 8.5–9 px | `TextSecondary` | Non-critical controls note |

Rules:

- Prefer clear sans-serif; avoid many font families/weights.
- Keep key actions/status text legible; do not hide critical info in micro text.
- Keep numbers, percentages and times aligned for comparison.
- Icons must have clear meaning; use simple code-drawn geometry, character symbols or existing
  project assets. Do not rely on external image/icon packs.
- Icon-only actions need text labels, especially for destructive/uncommon actions.

## 09. Animation Rules

Animation communicates state change, feedback, hierarchy or progress; it never fills empty space.

| Animation | Suggested duration |
| --- | --- |
| Button press | 80–140 ms |
| Hover change | 120–180 ms |
| Card state change | 150–220 ms |
| Panel expand/collapse | 180–260 ms |
| Success hint | 180–300 ms |
| Task completion emphasis | 250–450 ms |

Limits:

- No continuous high-frequency flashing.
- Do not block user operation while animating.
- Avoid many simultaneous high-intensity animations.
- Long tasks use steady progress rather than looping celebration.
- Reduce-motion alternatives should be possible where the environment supports them.

## 10. Code Generation Constraints

### 10.1 Resources

- No AI-generated images, character art, background illustrations or external images required.
- Prefer basic geometry, vector-like shapes, text, icons and data visualizations.
- Icons must be drawable by code or come from existing project assets.

### 10.2 Visual Consistency

- Colors must come from this guide (base palette + documented derived state/tag tokens).
- Use one shared corner radius, spacing, border and font-size scale (`SandboxTheme`).
- No gradients.
- Do not give each module a separate visual language.
- Do not replace grouping with heavy shadows/strokes/decoration.

### 10.3 Interaction

- Every interactive element defines behavior and feedback state.
- Long operations define a running state.
- Async operations handle success, failure and cancellation.
- Don't change button appearance without executing the corresponding action.
- Simulated data must be clearly labeled (`DEMO` / `SIMULATED DEMO`), not presented as real
  execution results.

### 10.4 Information

- Never fabricate capabilities, tool results or completed tasks.
- Progress values come from real steps or explicit simulation rules.
- Key metrics show name, unit and scope.
- Error messages are understandable; do not show only internal exception codes.

### 10.5 Accessibility

- Color is not the only information carrier.
- Key text has sufficient contrast.
- Interactive controls have clear focus state (planned/required where engine UI focus is added).
- Pointer targets are large enough with spacing (buttons ≥ 32 px tall).
- Keyboard-navigable environments should support basic keyboard navigation.

## 11. Acceptance Checklist

### Visual

- [ ] Palette comes from this guide; accents are controlled pure colors.
- [ ] No gradients, glassmorphism, glow or large complex textures.
- [ ] Canvas/card/border/text hierarchy is clear.
- [ ] Cards of the same level share corner radius, spacing and padding.
- [ ] Information is complete without external images.

### Information Architecture

- [ ] Groups have clear titles and boundaries.
- [ ] World/stage, controls, logs and rewards are not mixed.
- [ ] Important status and primary actions are easy to find.
- [ ] Key numbers have units/explanations.

### Interaction

- [ ] Hover, Pressed, Selected, Loading, Success, Error, Disabled states defined where applicable.
- [ ] Every button executes a real action.
- [ ] Long operations have persistent feedback.
- [ ] Dangerous operations have confirmation.
- [ ] Failures give understandable feedback.

### Game-like Elements

- [ ] Level/XP/achievements have explicit rules if present.
- [ ] Rewards tie to real or clearly labeled simulated events.
- [ ] Game-like elements do not obscure task information.

### Implementation

- [ ] Not bound to a specific frontend framework.
- [ ] No AI image generation required.
- [ ] Icons/shapes are code-drawn or existing assets.
- [ ] Demo simulation vs real behavior is clearly distinguished.

## 12. Final Priority Order

1. **Understandability:** can the viewer quickly tell what is happening?
2. **Operability:** do they know what to do next?
3. **Traceability:** can they judge task/demo state?
4. **Consistency:** do all modules follow the same rules?
5. **Game feel:** does it add engagement without sacrificing the first four?

The goal is not to wrap a tool in a traditional video game, but to make tasks, execution,
results and feedback clear and engaging.

## 13. Sandbox Implementation Map

| Concern | Location |
| --- | --- |
| Base/derived tokens, typography scale, spacing, tag colors | `Sandbox/Sandbox.Game/UI/SandboxTheme.cs` (`SandboxTheme`) |
| Generated rounded 9-slice cards, accent/stage frames, tag backgrounds, exact-size button state sets | `SandboxThemeAssets` |
| UI helpers (`AddViewport`, `AddPanel`, `AddAccentFrame`, `AddStageFrame`, `AddTag`, `AddLabel`, `AddOverline`, `AddButton`) | `SandboxUi` |
| Themed reference demos | `Sandbox/Sandbox.Game/Demos/ShowcaseDemo.cs`, `UiDemo.cs` |
| Demo catalog/controls | `docs/demos.md` |

Implementation notes:

- `SandboxThemeAssets` owns generated GPU textures; create with the graphics device during demo
  initialization and dispose in demo `Dispose` while the context is current.
- World backdrops are flat `SandboxTheme.Canvas` color sprites (no gradient/glow textures); HUD
  cards are white with 1 px `Neutral Border` and no drop shadows.
- `UIButton` currently stretches a texture to its rect, so buttons use exact-size rounded textures
  from `theme.GetButtonSet`; do not stretch a 9-slice texture for buttons.
- Other demos (`architecture`, arcade, lighting, 3D, model, graybox, atlas, sensor, physics) are
  pending rollout to this guide; keep category/data-encoding colors within the base palette and
  convert HUD panels/typography as they are touched.
