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

## Supported hardware

- NVIDIA GeForce, Quadro, Tesla
- AMD Radeon
- Intel UHD, Iris, Arc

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

GPUSetting automatically detects your GPU manufacturer, model, driver version
and video memory. Supported capabilities are shown; unsupported controls are
clearly marked and not exposed as functional.

### Monitoring

Real-time readings (when supported by your hardware and driver) include:
GPU temperature, usage, VRAM, core/memory clock, power consumption, fan speed
and voltage. Values come from real hardware — never simulated.

### Controls

Expose all settings supported by the detected hardware:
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

Choose a quality preset (Low, Medium, High, Ultra) and adjust rendering
options such as textures, shadows, reflections, anti-aliasing and post
processing. Features not available in the rendering engine are clearly
explained — never presented as real hardware ray tracing.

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

Benchmark is completely separate from Preview. Choose Standard (predefined,
fixed duration) or Custom (duration, scene, quality, resolution). Real metrics
are collected: FPS, frame time, GPU usage, VRAM, temperature, clocks, power
and fan speed. Unavailable metrics are marked as unavailable — never invented.

After completion, a report is generated with the GPU model, driver, scene,
graphics configuration, resolution, duration, FPS statistics, telemetry and
date/time. Reports can be saved, viewed, exported and compared.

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

## Safety

GPUSetting validates all configuration values, respects hardware and driver
limits, uses safe defaults, requires confirmation for risky changes, and never
applies settings without explicit user action. It does not automatically
overclock hardware.

## Localization

Interface text is fully localized. Switch languages in Settings; the change
applies throughout the interface.
