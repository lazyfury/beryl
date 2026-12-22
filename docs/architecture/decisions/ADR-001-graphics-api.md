# ADR-001: Graphics API and Bindings

- **Status:** Accepted
- **Date:** 2026-12-23
- **Owner approval:** Approved (project bootstrap decisions)

## Context

MyGameEngine is an educational, extensible, 2D-first desktop engine targeting Windows, Linux and macOS on .NET 10. The project wants to learn low-level graphics internals and keep a clean future path to 3D, without adopting an existing engine or a high-level graphics framework.

## Problem

Which graphics API and which .NET bindings should the engine use for Milestone 1 and beyond?

## Considered alternatives

1. **OpenGL 3.3 Core Profile + Silk.NET** — mature, well-documented, runs on all three desktop platforms, directly teaches rendering pipeline fundamentals (contexts, buffers, shaders, state), and Silk.NET provides thin, actively maintained bindings. GL 3.3 Core avoids legacy fixed-function APIs and is supported by essentially every desktop GPU/driver.
2. **Vulkan (+ Silk.NET)** — modern and explicit, but high boilerplate and complexity; poor fit for learning incrementally and unnecessary for a first 2D renderer.
3. **Direct3D 11/12** — Windows-only; conflicts with cross-platform desktop support.
4. **Software renderer** — educational but does not satisfy the goal of learning GPU/OpenGL concepts or providing a real engine baseline.
5. **Wrapping an existing engine/framework** (MonoGame, Godot, etc.) — conflicts with the goal of implementing engine internals.

## Decision

- Graphics API: **OpenGL 3.3 Core Profile**.
- Shaders: **GLSL 330 Core**; avoid APIs requiring OpenGL 4.x.
- Bindings: **Silk.NET**, version **2.23.0** for `Silk.NET.Windowing`, `Silk.NET.Input`, and `Silk.NET.OpenGL` (all pinned and aligned in `Directory.Packages.props`).
- Silk.NET is an implementation dependency only. It must not appear in the public engine API (`Engine.Core`, `Engine.Graphics`, `Engine.Rendering`, `Engine.Scene`) or in game code.
- Rendering is single-threaded initially; the context is owned by the platform/window integration.

## Consequences

- Cross-platform desktop support is straightforward.
- The engine must keep OpenGL calls confined to `Engine.Graphics.OpenGL` and never leak GL handles into public APIs.
- A future Vulkan or other backend remains possible because `Engine.Graphics` is backend-agnostic, but no speculative Vulkan abstractions are built now.
- Silk.NET versions must be kept in lockstep; upgrades require build verification on all desktop targets and a runtime graphics check.
- Platform/window integration must explicitly request a 3.3 Core context and validate the actual version at runtime.
