# Visual Design Guide — Field Instrument

**Style name:** Field Instrument
**Version:** 2.0 (refactors the Sandbox v1 "Colorful Mission Control" look)
**Implementation:** Sandbox-only tokens/texture helpers in `Sandbox/Sandbox.Game/UI/SandboxTheme.cs`.
No engine APIs, packages or project reference edges are changed by this guide.

## 00. Reference Directions

Field Instrument is a synthesis of three reference directions, filtered through Beryl's
code-drawn, no-external-assets constraints:

| Reference | What we borrow | What we leave out |
| --- | --- | --- |
| **Teenage Engineering OP-1 Field** ([hardware](https://teenage.engineering/products/op-1/field), [design notes](https://curated.design/styles/teenage-engineering)) | Machined cool-grey field, paper-white surfaces, near-black ink, four rationed encoder colors (orange, blue, green, yellow), small radii, uppercase technical labels, compact instrument-panel layout, channel chips as a four-dot strip | Product photography, brand logos, fake hardware textures |
| **Neo-brutalism** ([NN/g](https://www.nngroup.com/articles/neobrutalism/), [pattern notes](https://whata.design/wiki/neo-brutalism)) | Thick 2 px ink outlines, hard 4 px offset shadows with zero blur, flat saturated fills, small radius, buttons visibly sinking into their shadow on press, clear visible focus | Loud multi-color backgrounds, oversized poster type, deliberate misalignment that hurts scanning |
| **Playdate / Panic** ([designing for Playdate](https://help.play.date/developer/designing-for-playdate/), [the story of Playdate](https://panic.com/blog/the-story-of-playdate/)) | Playful restraint, two-tone ink-on-grey readability, chunky outlines, limited palette where one accent carries a clear meaning, no gradients or soft glow | 1-bit pixel fonts, dither-only imagery, handheld hardware framing |

References are inspiration only. Every shape, icon and chip in the Sandbox is drawn in code or
comes from existing project assets; no reference product art, icon packs or screenshots are bundled.

## 01. Design Goals and Scope

### 1.1 Goals

Give Beryl's Sandbox demos a precise, playful, instrument-panel visual language where a viewer can
quickly understand:

- what the current demo or engine capability is;
- what is currently running or simulated;
- what the key controls and interactive actions are;
- which panels are diagnostics, world previews or controls;
- what changed after an interaction.

### 1.2 Scope

Applies to code-drawn desktop demos, HUDs and prototype interfaces rendered by Beryl
(`Renderer2D`, `TextRenderer`, `Engine.UI`). `--demo=ui` is the reference implementation of this
guide; `--demo=showcase` shares the same tokens and generated textures. It is a visual/interaction
specification; it does not require a particular framework, image pipeline or external asset set.

### 1.3 Keywords

- **Precise:** one grid, one radius, one outline width, one shadow direction.
- **Playful:** rationed signal colors and small channel chips, not decoration everywhere.
- **Structural:** ink outlines and hard shadows define hierarchy instead of soft elevation.
- **Flat:** solid fills only; no gradients, blur, glass or glow.
- **Legible:** ink-on-paper contrast and readable hierarchy first.

### 1.4 Non-goals

- No complex 3D scenes or heavy game HUDs.
- No AI-generated art, character illustrations or external background images.
- No decorative animation replacing real state feedback.
- No coupling to a specific UI framework, web stack or image source.
- No soft SaaS cards, pastel borders, blurred shadows, glassmorphism or large pill radii.

## 02. Visual Language

**Field Instrument:** a machined-grey work surface holding paper cards outlined in ink, each lifted
by a hard offset shadow, with flat signal colors reserved for actions, states and tiny channel
indicators.

Visual principles:

1. **Information first:** titles, status, progress and actions must read before decoration.
2. **Ink draws structure:** every card, tag, frame and button gets a 2 px `Ink` outline. Borders are
   the design system, not a faint afterthought.
3. **Hard shadow means stacked:** elevation is a single solid `Ink` block offset 4 px right and 4 px
   down, never blurred. Pressed controls move toward their shadow.
4. **Color is a channel:** each signal color has one stable meaning (orange = primary action,
   green = success, yellow = attention, red = danger, blue = info). Large surfaces stay grey/paper.
5. **Small geometry:** 4 px corner radius on cards, 3 px on tags, 2 px ink strokes. No mixed radii
   per module.
6. **Technical labels:** overlines and micro hints use short uppercase labels with a numbered index
   (`01 / ...`). Titles and body copy stay in normal sentence case.
7. **Status is not color-only:** pair color with text, number, icon/shape or a status label.

Prohibited:

- Gradients (linear, radial, gradient buttons, gradient text, glow backdrops).
- Large complex textures, glassmorphism, blur, translucency or strong glow effects.
- Soft/blurred drop shadows or more than one shadow direction/offset.
- Color-only success/failure/warning indicators.
- Decorative charts/numbers/animations with no semantic data.
- Mixing corner radii, outline widths, shadow offsets or spacing systems per module.
- External images / AI-generated illustrations; icons and shapes must be drawable by code or come
  from existing project assets.
- Using saturated accent colors as large background washes; keep them to actions, tags, small
  chips and accents.

## 03. Color System

### 3.1 Base Palette

| Role | Token | Hex | Usage |
| --- | --- | --- | --- |
| Machined Canvas | `Canvas` | `#E5E5E2` | Page/window background and flat world backdrop |
| Paper Surface | `Surface` | `#FAFAF7` | Cards, popovers, secondary button faces |
| Paper Alt | `SurfaceAlt` | `#EFEEE9` | Inset surfaces, subtle fill, pressed secondary face |
| Ink | `Ink` / `Border` / `TextPrimary` | `#111315` | Outlines, hard shadows, titles, primary text, text on orange/yellow |
| Muted Text | `TextSecondary` | `#6E7379` | Captions, supporting copy, micro hints |
| Disabled | `Disabled` | `#A5A8AB` | Disabled content and unreachable controls |
| Signal Orange | `Primary` | `#F05A24` | Primary actions, selection, focus accent, channel 1 |
| Display Blue | `Info` | `#0071BB` | Information, live/stage labels, channel 2 |
| Encoder Green | `Success` | `#006837` | Success, healthy/completed state, channel 3 |
| Tape Yellow | `Warning` | `#FAB413` | Attention/waiting, 9-slice accent frame, channel 4 |
| Recorder Red | `Danger` | `#D7261E` | Failure, error, destructive/record state |

### 3.2 Derived State and Tag Colors

These are controlled derivations of the palette for hover/pressed states and soft companion fills.
Do not introduce other one-off colors; add a documented token if a real new semantic state appears.

| Token | Hex | Purpose |
| --- | --- | --- |
| `PrimaryHover` | `#FF7A4D` | Primary button hover face |
| `PrimaryPressed` | `#D94E1C` | Primary button pressed face |
| `PrimarySoft` | `#FDE6DA` | Soft orange companion fill |
| `PrimaryText` | `#B33D10` | Readable orange text/overline on paper/canvas |
| `SuccessSoft` | `#DDF2E7` | Soft green companion fill |
| `SuccessText` | `#00552D` | Readable green text/overline on paper |
| `WarningSoft` | `#FFF1CC` | Secondary button hover face; soft yellow fill |
| `WarningText` | `#7A5200` | Readable yellow/brown text on paper |
| `DangerSoft` | `#FCE1DF` | Soft red companion fill |
| `DangerText` | `#A11A14` | Readable red text on paper |
| `InfoSoft` | `#DFF0FB` | Soft blue companion fill |
| `InfoText` | `#005A96` | Readable blue text/overline on paper/canvas |

### 3.3 Usage Ratio

- Grey canvas + paper surfaces + ink structure: ~80–85%.
- Signal color fills (primary buttons, tags, accent frame, tiny channel chips): ~10–15%.
- One primary action per action group; yellow/red/blue fills only where their state exists.
- The four channel chips are 6×6 px orientation cues, never large decoration.

Ratios are guidance, not an exact quota.

### 3.4 Color Semantics

- Orange: primary operation / current selection / focus; not success.
- Green: success or healthy/live state; not ordinary decoration.
- Yellow: attention/waiting or 9-slice showcase accent; not failure.
- Red: error/risk/destructive/record; not celebration.
- Blue: information, live stage caption, secondary status.
- Ink/Grey: structure, neutral text, secondary and disabled content.

### 3.5 Contrast

- Body and caption text on paper/canvas use `Ink` or `TextSecondary`.
- Text on **orange** and **yellow** fills uses `Ink` (dark on bright).
- Text on **blue**, **green** and **red** fills uses `Surface` (near-white on dark).
- Never place white text on yellow/orange fills or ink text on green/blue/red fills.
- Status tags always pair their fill with readable text; color is never the only state carrier.

## 04. Layout and Grouping

### 4.1 Information Architecture

Demos can be organized into functional groups (keep consistent naming/layout within each demo):

1. **Overview / Brand:** numbered overline, demo title, one-line summary, optional four-chip channel strip.
2. **Live Stage / Screen:** the world/3D/lighting/graph preview, framed as a stage.
3. **Widget Gallery / Controls:** primary and secondary actions near their object.
4. **Diagnostics / Stats:** metrics, counts, UI/render stats, logs.
5. **Mission / Activity / Rewards:** only when the demo models tasks, steps or progression; never
   fabricate progress or rewards for decoration.

### 4.2 Grouping Rules

- Every group has a clear title: numbered uppercase overline (`01 / BERYL ENGINE — UI SYSTEM`,
  `02 / WIDGET GALLERY`, `03 / SESSION`) or a short card title.
- Related content lives inside one paper card; unrelated demos/agents/tasks do not share one
  borderless blob.
- Primary actions sit near their target; destructive actions are separated visually and spatially.
- Important status is visible near the top of its card.
- Leave at least 4 px outside the bottom/right edge of a card for its hard shadow; never let a card's
  shadow collide with another card's outline.
- Mobile/resizable layouts: anchor cards to screen corners/edges using `UIViewport` normalized
  anchors.

### 4.3 Spacing System

Base grid: **4 px**.

| Name | Value | Typical use |
| --- | --- | --- |
| XS | 4 px | Icon/text micro gap, shadow offset |
| S | 8 px | Tight control gaps, 9-slice insets |
| M | 12 px | Inner card rhythm |
| L | 16 px | Card padding, normal module gap |
| XL | 24 px | Between groups |
| XXL | 32 px | Major page sections |

### 4.4 Card Specification

- Background: paper `#FAFAF7`.
- Border: `Ink` `#111315`, **2 px** solid.
- Radius: normal card **4 px**; small tags **3 px**.
- Shadow: **hard offset shadow**, `Ink`, offset **+4 px right / +4 px down**, zero blur, no spread.
- Padding: 16 px (use 20–24 px for dense info).
- Title, status and main content must have a clear hierarchy.
- Never rely only on card fill to separate groups; the ink outline and paper/ink contrast carry it.

### 4.5 Stage / Screen Specification

- The flat world backdrop uses `Canvas` (`#E5E5E2`) — machined grey, no gradients.
- Stage overlay frame: `Ink` 2 px border, 4 px radius, transparent fill so the world pass stays visible.
- Stage caption: `InfoText` (display blue) uppercase micro label (`WORLD SPACE / LIVE SCENE`).
- World-space labels use `Ink`, `PrimaryText` (orange) or `InfoText` (blue) on the grey field.
- The stage feels like an inset instrument screen: quiet grey viewport, ink frame, one small blue label.

## 05. Components

### 5.1 Buttons

Hierarchy:

- **Primary:** most important action in the region; one primary per action group. Signal Orange
  `#F05A24` face, 2 px ink border, ink label, hard 4 px ink shadow.
- **Secondary:** common secondary actions. Paper `Surface` face, 2 px ink border, ink label, hard
  4 px ink shadow. Hover face `WarningSoft`, pressed face `Warning` (Tape Yellow).
- **Tertiary:** low-emphasis actions; text/icon style on paper/canvas.
- **Destructive:** irreversible/high-risk actions; Recorder Red accent, separated, with confirmation.

Required states: Default, Hover (face color changes), Pressed (face shifts 3 px toward its shadow
and darkens/highlights), Focus (clear 2 px orange outline outside the ink border), Disabled
(reduced contrast, no action), Loading (busy indicator, prevent duplicate submission). Button text
uses verbs ("Increment Counter", "Play Tone", "Toggle Label"), not vague "OK".

### 5.2 Status Tags

- Short (1–3 words), uppercase micro text (about 8.5 px), same color/name for the same state.
- Solid accent fill + 2 px ink border + 3 px radius + accessible text color (see 3.5).
- Use `SandboxUi.AddTag`; tags do not replace detailed errors/explanations and stay smaller than
  card titles.
- Always include text; color is never the only signal. Example: `SIMULATED DEMO` on Display Blue
  with paper text; `DEMO` on Display Blue; warning tags on Tape Yellow with ink text.

### 5.3 Nine-Slice Frames

- Generated paper cards and inset panels are 9-slice textures with 8 px insets (48×48 source at
  card scale) so 4 px corners and 2 px borders stay crisp at any size.
- Accent 9-slice frame uses Tape Yellow fill, 2 px ink border, 4 px radius; label sits centered in ink.
- Small scaled-border 9-slice demonstrates the same texture compressed below its border sum.
- Do not stretch button textures; buttons use exact-size baked shadow textures from
  `SandboxThemeAssets.GetButtonSet`.

### 5.4 Feature / Agent / Session Cards

Suggested content: numbered overline, title, short role/summary, current status, current activity,
optional capability tags, and actions related to this item.

Status pattern: colored square/dot or tag + text label (`IDLE`, `READY`, `RUNNING`, `WAITING`,
`SUCCESS`, `ERROR`, `PAUSED`). Running may use a low-frequency pulse but never fast flashing and
never animation-only state.

### 5.5 Metric Cards and Live Stats

Include metric name, current value, unit and an optional explanation/scope. Numbers may be prominent,
but units and meaning must not be hidden. Use `TextSecondary` for dense stats copy and `SuccessText`
or `PrimaryText` for the overline; keep values in ink.

### 5.6 Channel Strip

Borrowed from hardware encoder colors: up to four 6×6 px flat chips (orange, blue, green, yellow)
in a top-right row, spaced 10 px apart. They are orientation cues for the four signal colors and
must never carry information by themselves.

### 5.7 Activity Log, Progress, Rewards

Follow the content rules from v1: every log entry includes time, source, event and status; progress
bars use solid fill with text percentage/step count; level/XP/achievements tie to real or clearly
labeled simulated rules. Accent fills use the palette above, with ink outlines and no gradients.

## 06. Interaction and Feedback

Every interactive element must communicate: whether it is operable, selected/triggered, executing,
succeeded, or failed with a next step.

| Interaction | Required feedback |
| --- | --- |
| Hover | Face fill changes (primary brightens, secondary warms to `WarningSoft`) |
| Press | Face shifts 3 px toward its hard shadow and darkens/highlights |
| Selected | Orange fill/outline/marker plus text state, not color alone |
| Loading | Busy indicator + duplicate-submit prevention |
| Success | Success tag/text/result update |
| Error | Danger tag/text + understandable reason |
| Disabled | Reduced contrast, no shadow pop, ignores clicks |
| Focus | Visible 2 px Signal Orange outline outside the ink border |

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
| Page / demo title | 22 px | `Ink` | One per main card, sentence case |
| Section title / overline | 9 px uppercase | `PrimaryText` / `InfoText` / `SuccessText` | Numbered technical label (`01 / ...`) |
| Card title | 15 px | `Ink` | Short noun phrase |
| Body / stat | 11.5 px | `Ink` | Values and primary copy |
| Caption / subtitle | 10 px | `TextSecondary` | Uppercase when used as a technical descriptor |
| Micro hint | 8.5–9 px | `TextSecondary` | Uppercase control hints (`WASD PAN / ...`) |

Rules:

- Prefer clear sans-serif; avoid many font families/weights.
- Use uppercase + numbering for technical labels and overlines; keep titles/body in sentence case.
- Keep key actions/status text legible; do not hide critical info in micro text.
- Keep numbers, percentages and times aligned for comparison.
- Icons must have clear meaning; use simple code-drawn geometry, character symbols or existing
  project assets. Do not rely on external image/icon packs.
- Icon-only actions need text labels, especially for destructive/uncommon actions.

## 09. Animation Rules

Animation communicates state change, feedback, hierarchy or progress; it never fills empty space.
Field Instrument prefers quick, physical snaps over slow easing.

| Animation | Suggested duration |
| --- | --- |
| Button press (sink into shadow) | 60–120 ms |
| Hover change | 80–140 ms |
| Card state change | 120–180 ms |
| Panel expand/collapse | 140–220 ms |
| Success hint | 160–260 ms |
| Task completion emphasis | 220–380 ms |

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
- Use one shared corner radius (**4 px**; tags 3 px), outline width (**2 px**), shadow offset
  (**+4/+4 px ink**), spacing and font-size scale (`SandboxTheme`).
- No gradients, blur, glass, glow or soft shadows.
- Do not give each module a separate visual language.
- Textures are generated in `SandboxThemeAssets`; do not introduce one-off theme textures in demos.
- Do not replace grouping with heavy strokes or extra decoration beyond the single hard shadow.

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
- Key text has sufficient contrast; follow the ink-on-bright / paper-on-dark rules in 3.5.
- Interactive controls have clear focus state (orange 2 px outline planned/required where engine UI
  focus is added).
- Pointer targets are large enough with spacing (buttons ≥ 32 px tall; normal demo buttons 38 px).
- Keyboard-navigable environments should support basic keyboard navigation.

## 11. Acceptance Checklist

### Visual

- [ ] Palette comes from this guide; accents are rationed flat signal colors.
- [ ] No gradients, glassmorphism, blur, glow or soft shadows.
- [ ] Cards use paper fill, 2 px ink border, 4 px radius and +4/+4 px hard ink shadow.
- [ ] Buttons include their baked hard shadow and visibly change on hover/press.
- [ ] Canvas/paper/ink hierarchy is clear; signal colors stay on controls, tags and small accents.
- [ ] Text on orange/yellow is ink; text on blue/green/red is paper white.
- [ ] Information is complete without external images.

### Information Architecture

- [ ] Groups have clear numbered overlines/titles and boundaries.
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
| Base/derived tokens, ink/shadow/radius tokens, typography scale, spacing, tag colors | `Sandbox/Sandbox.Game/UI/SandboxTheme.cs` (`SandboxTheme`) |
| Generated hard-shadow 9-slice cards/frames/tags and exact-size baked-shadow button state sets | `SandboxThemeAssets` |
| UI helpers (`AddViewport`, `AddPanel` with shadow, `AddAccentFrame`, `AddStageFrame`, `AddTag`, `AddLabel`, `AddOverline`, `AddButton`) | `SandboxUi` |
| Themed reference demos | `Sandbox/Sandbox.Game/Demos/UiDemo.cs` (exemplar), `ShowcaseDemo.cs` (shared tokens) |
| Demo catalog/controls | `docs/demos.md` |

Implementation notes:

- `SandboxThemeAssets` owns generated GPU textures; create with the graphics device during demo
  initialization and dispose in demo `Dispose` while the context is current.
- `ShadowTexture` is a solid `Ink` rounded 9-slice texture; `SandboxUi.AddPanel` draws it as a
  sibling behind the panel shifted +4/+4 px. Leave room for the shadow in viewport offsets.
- Button state sets bake the hard shadow and pressed sink into each exact-size texture:
  normal face at (0,0), hover face at (1,1), pressed face at (3,3) with a 4 px face reserve.
- World backdrops are flat `SandboxTheme.Canvas` color sprites (no gradient/glow textures); HUD
  cards are paper `#FAFAF7` with 2 px ink borders and hard ink shadows.
- `UIButton` still stretches a texture to its rect, so buttons use exact-size textures from
  `theme.GetButtonSet`; do not stretch a 9-slice texture for buttons.
- Other demos (`architecture`, arcade, lighting, 3D, model, graybox, atlas, sensor, physics) are
  pending rollout to this guide; keep category/data-encoding colors within the base palette and
  convert HUD panels/typography as they are touched.
