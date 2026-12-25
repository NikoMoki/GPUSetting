# GPUSetting — User Documentation

## Overview

GPUSetting is a user-friendly GPU configuration, hardware monitoring, 3D
visualization and benchmarking platform for Windows. It combines a modern web
frontend with a local Windows Companion that accesses your GPU hardware
safely through supported interfaces.

GPUSetting is **not** an overclocking tool like MSI Afterburner. It is an
independent product designed for beginner and intermediate PC users, with a
focus on technical accuracy, safe GPU control, and a clear separation between
Preview (visualization only) and Benchmark (measured testing).

## Hardware support status

GPUSetting detects NVIDIA, AMD and Intel adapters through Windows hardware
enumeration. Detection does not mean that vendor telemetry or hardware controls
are implemented. In this release, vendor-specific telemetry and configuration
are unavailable unless the Companion reports a capability as supported; do not
expect temperature, clocks, fan, power or overclocking controls to work on a
particular GPU. The development-only mock adapter is not real hardware data.

## Main sections

The application has three independent sections in the sidebar:

1. **GPU Settings** — detect your GPU, view real-time monitoring, apply
   supported settings, and manage GPU profiles.
2. **3D Testing** — import 3D models, configure graphics settings, use the
   interactive Preview, and run Benchmarks.
3. **Settings** — language, companion status, model manager, profiles,
   import/export, and benchmark history.

## GPU Settings

### Hardware detection

GPUSetting detects the manufacturer, model and available device information
reported by Windows. Supported capabilities are shown; unsupported or
unavailable controls are clearly marked and are not exposed as functional.

### Monitoring

Potential readings include GPU temperature, usage, VRAM, core/memory clock,
power consumption, fan speed and voltage. Only values actually returned by a
supported hardware interface are shown; unavailable values are not simulated.

### Controls

The interface can display settings such as:
- Core Clock Offset
- Memory Clock Offset
- Power Limit
- Temperature Limit
- Fan Speed
- Voltage (only when supported by the hardware/driver)

All values are validated against hardware limits before applying. Settings are
never applied without your explicit action, and a setting is only reported as
applied when the hardware interface confirms success.

### GPU profiles

Create, rename, duplicate, delete, apply, import and export GPU profiles.
Profiles containing unsupported or invalid settings are never silently applied.

## 3D Testing

### Model library

Import GLB, GLTF and OBJ models. Imported models are validated; missing
textures and invalid geometry are handled gracefully. Use the Model Manager to
preview, rename or remove models.

### Graphics settings

Choose a quality preset (Low, Medium, High, Ultra) and adjust the renderer
options implemented for this preview: textures, shadows and anti-aliasing.
Other listed graphics options are not implemented and are disabled.

### Preview

Preview is a separate interactive visualization mode. It:
- Renders your selected model with your configured graphics settings
- Lets you rotate the camera and zoom
- Does **not** run a benchmark
- Does **not** create benchmark records
- Does **not** display fake benchmark statistics
- Does **not** switch GPU profiles

Use "Back to Settings" to return and adjust settings, then update the preview.

### Benchmark

Benchmark is completely separate from Preview. Standard uses a fixed built-in
scene, a 1920×1080 drawing buffer, a five-second warm-up and a 60-second
measurement. Custom measures a selected imported model with the configured
duration, quality, resolution, warm-up and supported renderer options. Warm-up
frames are excluded; the run is rejected if the actual drawing buffer does not
match the requested size.
FPS and frame-time statistics are calculated from browser renderer frame
intervals: they describe application rendering cadence and are **not** direct
GPU execution-time measurements. Average/minimum/maximum FPS and frame-time
P50/P95/P99, actual drawing-buffer resolution, pixel ratio, draw calls and
triangle count are recorded.

The result includes standard WebGL vendor/renderer/version values and context
attributes. If the browser exposes `WEBGL_debug_renderer_info`, its unmasked
renderer strings are also recorded. The renderer-to-selected-GPU status is
`Possible match`, `Mismatch` or `Unknown`; a WebGL string cannot prove which
physical adapter was used, so GPU identity is never reported as verified.
Hardware telemetry is sampled from the selected WMI GPU only when its real
hardware interface provides it; the browser may render on a different adapter.
Unsupported telemetry remains unavailable.

After completion, a result is stored with the GPU, scene, actual renderer
configuration, measured resolution, frame-time statistics and any available
telemetry. Comparisons show warnings when scene, renderer settings, resolution,
pixel ratio, warm-up duration, driver, renderer identity or GPU differ.

### Importing model dependencies

For GLTF files that reference external buffers or textures, import the entire
model folder so its relative directory structure is preserved. GLB files with
embedded resources can be imported individually. OBJ geometry can be previewed;
loading external OBJ/MTL materials is not currently supported.

## Comparison

Compare GPU profiles, graphics profiles and benchmark results side by side with
absolute and percentage differences. Warnings appear when test conditions
differ significantly — results from different GPUs or configurations are not
presented as directly equivalent.

## Settings

- Language: English, German, Russian
- Companion connection status
- Model Manager
- Profile management
- Import/export
- Benchmark history

## Local session and safety

The Companion opens the local UI without credentials in its URL. A
short-lived, one-use bootstrap proof is delivered only to a top-level browser
navigation in an `HttpOnly`, `SameSite=Strict` cookie and exchanged for a local
session cookie. Sessions expire after 30 minutes of
inactivity and no later than eight hours; restarting the Companion requires
authorizing the browser again. Session tokens are not stored in browser
JavaScript storage or placed in WebSocket URLs.
Use the Companion-served UI (or Vite in the already authorized browser);
opening the built files directly with `file://` is not supported.

The Companion rejects non-loopback Host values and disallowed Origins, and
requires an allowed Origin for state-changing API requests and WebSocket
connections. Cookies are `Secure` when HTTPS is used; the default local
Companion listener is HTTP on loopback, where browsers would reject a Secure
cookie.

Model files are stored in per-model directories. API model updates cannot set
physical paths, and file/resource routes only resolve relative to the selected
model's storage. This protects against hostile web origins and untrusted model
paths, but path/reparse-point checks are not atomic with later filesystem
operations. A malicious process running as the same Windows user could race
those checks; this is not a boundary against same-user processes or a
compromised Companion/browser process.

Hardware settings are applied only when a real adapter reports the relevant
capability as supported and the adapter confirms the operation. This release
does not claim vendor controls that have not been implemented.

## Localization

Interface text is fully localized. Switch languages in Settings; the change
applies throughout the interface.
