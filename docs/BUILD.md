# GPUSetting Build Instructions

## Prerequisites

- Windows 10 or Windows 11
- .NET 10 SDK (`dotnet --version` should show 10.0.x)
- Node.js 18+ and npm (`node --version`, `npm --version`)
- (Optional) Inno Setup Compiler 6+ for building the Windows installer (.exe)
  - Download: https://jrsoftware.org/isinfo.php

## Repository layout

```
GPUSetting/
  frontend/            React + Vite + TypeScript + Tailwind frontend
  companion/           .NET 10 Windows Companion (C#)
    Companion.API/     ASP.NET Core local API + WebSocket
    Companion.Hardware/ GPU hardware adapters (NVIDIA, AMD, Intel, Mock)
    Companion.Monitoring/ Telemetry polling service
    Companion.Profiles/  GPU + graphics profile services
    Companion.Benchmark/ Benchmark engine + comparison
    Companion.Storage/   SQLite database + repositories
    Companion.Security/  Localhost policy, origin validation, tokens
    Companion.Tests/     xUnit tests
  installer/           Inno Setup script (install.iss)
  docs/                User and build documentation
```

## 1. Build the Companion (backend)

From the repository root:

```powershell
# Build all companion projects
dotnet build companion/Companion.sln -c Release

# Run the complete test project
dotnet test companion/Companion.Tests/Companion.Tests.csproj -c Release
```

## 2. Publish the Companion as a self-contained Windows executable

```powershell
.\publish-companion.ps1
```

This produces a self-contained `win-x64` publish folder at:
`companion/Companion.API/bin/Release/net10.0-windows/win-x64/publish`

The Companion binds only to `127.0.0.1:47123` by default and never exposes
hardware-control endpoints to remote networks.

## 3. Build the frontend

```powershell
cd frontend
npm ci
npx tsc --noEmit
npm run lint
npm run build
```

The production output goes to `frontend/dist/`.

## Production launch

Build the frontend, publish the Companion, and run:

```powershell
npm run build --prefix frontend
.\publish-companion.ps1
.\companion\Companion.API\bin\Release\net10.0-windows\win-x64\publish\Companion.API.exe
```

Open `http://127.0.0.1:47123/`. The Companion serves the React UI and `/api`
routes from the same loopback origin.

## 4. Run the application (development)

Build the frontend first so the Companion can open its local UI with a
one-time browser bootstrap cookie:

```powershell
npm run build --prefix frontend
$env:Companion__OpenBrowser = "true"
dotnet run --project companion/Companion.API/Companion.API.csproj
```

The Companion launches the local UI without credentials in the URL. Its
short-lived launch proof is delivered in an HttpOnly cookie during a
top-level browser navigation and exchanged for the API session.
To use Vite hot reload after that, keep the same browser session and open the
Vite server on the same loopback host:

```powershell
npm run dev --prefix frontend -- --host 127.0.0.1
```

Navigate to `http://127.0.0.1:5173` in the opened browser; Vite proxies `/api`
to the Companion. Opening Vite directly in a fresh browser session will not
authorize it.

## 5. Build the Windows installer (Inno Setup)

Install Inno Setup Compiler, then compile `installer/install.iss`. The script
expects:

- The published Companion at `companion/Companion.API/bin/Release/net10.0-windows/win-x64/publish`
- The frontend build at `frontend/dist/`

Output: `installer/output/GPUSetting-Setup-1.0.0.exe`

## Notes

- Hardware detection uses Windows hardware enumeration. Vendor telemetry
  (temperature, clocks, power, fan) and configuration require real vendor
  interfaces and are unavailable unless reported as supported by an adapter.
  Do not treat GPU detection as proof of vendor API integration.
- A clearly-labelled `MockGpuAdapter` is registered for development and testing
  only. It is never presented to the user as real hardware.
- SQLite is used for profiles, graphics profiles, benchmark results, models and
  app settings.
- Standard benchmarks use a 1920×1080 drawing buffer, five seconds of warm-up
  and 60 seconds of measurement. Custom runs use their requested resolution and
  configurable warm-up; warm-up frames are excluded. Frame intervals and
  P50/P95/P99 describe browser rendering cadence, not direct GPU execution time.
- WebGL renderer strings, context attributes and optional unmasked debug strings
  are recorded. They can suggest a GPU-vendor match but cannot verify the
  physical adapter; telemetry remains associated with the selected WMI GPU.
- The API validates loopback Host values and allowed Origins and requires Origin
  for mutations and WebSocket handshakes. Its bootstrap proof is cookie-only,
  short-lived and one-use, never part of a URL. Same-user local processes remain
  outside this security boundary.
- Model path and reparse-point checks protect against untrusted paths, but are
  path-based rather than handle-anchored. A same-user process can race a check
  and subsequent filesystem operation; do not treat this as race-proof
  containment.
