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

The application is complete when the frontend communicates with the Companion,
GPU monitoring displays real readings, unsupported controls are identified,
settings can be applied and verified, profiles save/load, GLB/GLTF/OBJ models
import, Preview renders without launching a benchmark, Benchmark runs
independently with real measurements, results save and compare, language
switching works, reset works, error states are handled, and the Windows
installer builds successfully.
