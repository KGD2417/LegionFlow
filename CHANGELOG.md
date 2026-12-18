# Changelog

All notable changes to LegionFlow are listed here. Versions follow [Semantic Versioning](https://semver.org).

## [1.0.0] - 2026-12-19

First public release.

### Added
- Live CPU/GPU temperatures, fan speeds, power mode and max-fan state, refreshed every 2 seconds.
- Power modes Quiet / Balanced / Performance / Custom (same as Fn+Q).
- Drag-to-edit 10-point fan curve with a live "Now" marker, plain-language tooltips and presets (Quiet, Default, Cool).
- "How does this work?" guide that explains the fan curve.
- Max-fan toggle and an overheat watchdog (trigger and release temperatures are configurable).
- Tray icon with quick mode switching; optional start with Windows through Task Scheduler (no UAC prompt at logon).
- Read-only Diagnostics report and an in-app Log.
- Dark, owner-drawn UI with the LegionFlow logo; fixed proportions with no scrolling.

### Safety
- Curves are validated against firmware minimums and must never go down; invalid curves are never sent.
- Every firmware write is verified by reading it back; refused Custom mode restores the previous mode.
- Automatic sensor-source fallback for BIOSes that don't answer the usual GameZone calls (e.g. Legion 5 Pro Gen 6).
