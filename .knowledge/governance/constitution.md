---
id: governance-constitution
type: governance
title: KeyPressCounter Constitution
appliesTo:
  - "**"
---

# KeyPressCounter Constitution

## Core Principles

### I. Privacy

The desktop application must keep activity data local. Count input events without
recording typed text, key identities, scan codes, clipboard contents, or cursor
positions. Logs and diagnostics must preserve this guarantee. Do not transmit
activity data or introduce telemetry without an explicit change to the project's
privacy policy approved by the maintainer.

### II. Correctness

Counters, peak rates, idle measurements, and daily summaries must agree with their
documented behavior. Protect shared state across background hooks, timers, and the
UI thread. Verify behavior changes with focused, repeatable checks; add regression
tests when they meaningfully protect a changed behavior.

### III. Reliable Windows Behavior

Preserve Windows 10 and later support, system tray operation, single-instance
enforcement, and predictable startup and shutdown. Dispose hooks, timers, and
performance counters. Handle unavailable metrics, configuration failures, and
Windows API errors without corrupting saved settings or destabilizing the desktop.

### IV. Low Overhead

Keep input callbacks and the UI responsive. Bound retained monitoring history,
avoid unnecessary polling and allocations, and release resources promptly.
Expensive work must not block input processing or the UI thread. Evaluate the
resource cost of new background monitoring.

### V. Simplicity

Prefer clear code, focused changes, and the existing project conventions.
Introduce dependencies, configuration, or abstractions only when a concrete need
justifies their maintenance cost. Keep documentation aligned with shipped behavior.

## Technology

- Desktop: C# and .NET 10, Windows Forms, targeting
  `net10.0-windows10.0.19041.0`.
- Input monitoring: SharpHook; Windows integration through User32, WMI,
  System.Management, and Windows performance counters.
- Configuration and activity output: local JSON settings and local text logs.
- Tests: MSTest in `tests/KeyPressCounter.SmokeTests/`.
- Companion content: static HTML, CSS, and JavaScript under `docs/` and `web/`;
  an ASP.NET Core server under `server/` currently targets .NET 7.
- Delivery: GitHub Actions and MinVer; DevSpark provides development workflows
  with both PowerShell and Bash scripts.

## Development Workflow

- Read this constitution before changing code, tests, or project guidance.
- Keep the change and its verification proportional to the affected behavior.
  For desktop code changes, build the application and run the relevant tests.
- Verify Windows integration changes on Windows when automated checks cannot
  establish tray, hook, startup, or shutdown behavior.
- Review privacy, correctness, resource use, and error handling for affected paths.
- Update current documentation when behavior, configuration, or build steps change.
- Keep framework defaults in `.devspark/`. Place team and personal DevSpark
  customizations in `.devspark.work/`; keep durable project knowledge in
  `.knowledge/`.

## Governance

These principles apply across KeyPressCounter and its companion content.
Constitution changes must identify the reason, affected behavior, and verification
needed, and receive maintainer review. Routine work within these principles follows
the repository's normal development process.

**Version**: 1.0.0 | **Ratified**: 2026-12-05 | **Last Amended**: 2026-12-05
