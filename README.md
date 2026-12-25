# GPUSetting

GPU configuration, hardware monitoring, 3D visualization and benchmarking
platform for Windows.

## What it is

GPUSetting is a user-friendly GPU control, monitoring, 3D visualization and
benchmarking platform. It combines:

- A modern web-based frontend (React, TypeScript, Vite, Tailwind CSS)
- A local Windows Companion (.NET 10, C#) for safe hardware access
- Real-time 3D rendering (Three.js, React Three Fiber)
- GPU profiles and graphics profiles
- Benchmark result storage and comparison (SQLite)

## Target audience

Beginner and intermediate PC users. Simple, intuitive, visually polished,
technically accurate. Not a copy of MSI Afterburner.

## Key design principles

- Preview is **completely separate** from Benchmark — Preview never runs a
  benchmark or creates benchmark records.
- Real hardware readings only — no fake or simulated telemetry in production.
- Unsupported controls are clearly identified, never exposed as functional.
- Settings are never applied without explicit user action.
- The Companion binds only to localhost (127.0.0.1) — no remote exposure.
- Localized in English, German and Russian.

## Architecture

```
frontend/   React + Vite + TypeScript + Tailwind + Three.js + R3F + Recharts
companion/  .NET 10 C# — ASP.NET Core API + WebSocket + SQLite + WMI
installer/  Inno Setup Windows installer
```

## Quick start (development)

```powershell
# Build the UI served by the Companion
npm ci --prefix frontend
npm run build --prefix frontend

# Start the Companion; it opens the UI and creates a local browser session
$env:Companion__OpenBrowser = "true"
dotnet run --project companion/Companion.API/Companion.API.csproj

# Optional: start Vite for hot reload after authorizing the same browser
npm run dev --prefix frontend -- --host 127.0.0.1
```

For Vite, use `http://127.0.0.1:5173` in the browser opened by the Companion.
Opening Vite in a fresh browser session does not create a local API session.

## Build

See docs/BUILD.md for full build and installer instructions.

## Acceptance

The production frontend is served by the local Companion. Preview is independent
of benchmark records. No mock hardware telemetry is used in production.

## Hardware support status

- **NVIDIA:** WMI identifies and reports installed GPUs with stable PNP-based
  IDs. Vendor telemetry and control operations require a separately installed
  and supported vendor interface. Until that interface is integrated,
  capabilities are reported as unavailable or unsupported.
- **AMD:** WMI detects AMD GPUs. Vendor telemetry and control operations are
  unavailable until an approved ADL or equivalent interface is integrated.
- **Intel:** WMI detects Intel graphics. Bus type is left unknown rather than
  inferred from a model name. Configuration controls are unsupported; telemetry
  is unavailable unless a documented real metric source is available.
- GPU discovery is repeated when the Companion detects hardware, so adapter
  availability changes are not frozen at process startup.
- **Mock adapter:** Development/testing only and disabled by default.

## Benchmark measurement limits

Standard uses a 1920×1080 drawing buffer, a fixed 60-second measurement, and a
5-second warm-up. Custom runs use the requested drawing-buffer size, a
configurable warm-up, and exclude warm-up frames from frame-time statistics.
Actual WebGL renderer strings and context attributes are saved when available.
The browser's optional renderer extension can only suggest a match with the
selected WMI GPU; GPU identity is never marked verified. The browser may render
on a different adapter than the one providing hardware telemetry. Frame
intervals measure application rendering cadence, not GPU execution time.

The Companion checks local Host and allowed Origin values, requires an Origin
for mutating API requests and WebSocket connections, and uses short-lived
HttpOnly cookies. The bootstrap proof is not placed in a URL. This is not a
security boundary against a malicious process running as the same Windows user.
Model storage validates containment and rejects reparse points, but path checks
are not atomic with later file operations; a same-user process racing filesystem
changes is outside the protection boundary.
