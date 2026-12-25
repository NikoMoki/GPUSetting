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
# Backend
cd companion
dotnet run --project Companion.API/Companion.API.csproj

# Frontend (another terminal)
cd frontend
npm install
npm run dev
```

Then open http://localhost:5173.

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
- **Intel:** WMI detects Intel graphics and distinguishes Arc/discrete-style
  names from integrated-style names. Configuration controls are unsupported;
  telemetry is unavailable unless a documented real metric source is available.
- **Mock adapter:** Development/testing only and disabled by default.
