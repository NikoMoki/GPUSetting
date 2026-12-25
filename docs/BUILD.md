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

# Or build individual projects
dotnet build companion/Companion.API/Companion.API.csproj -c Release

# Run the unit tests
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
npm install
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

Start the Companion:

```powershell
cd companion
dotnet run --project Companion.API/Companion.API.csproj
```

Start the frontend dev server:

```powershell
cd frontend
npm run dev
```

Open `http://localhost:5173`. The frontend proxies `/api` to the Companion at
`http://127.0.0.1:47123`.

## 5. Build the Windows installer (Inno Setup)

Install Inno Setup Compiler, then compile `installer/install.iss`. The script
expects:

- The published Companion at `companion/Companion.API/bin/Release/net10.0-windows/win-x64/publish`
- The frontend build at `frontend/dist/`

Output: `installer/output/GPUSetting-Setup-1.0.0.exe`

## 6. Project stages (per specification)

1. Architecture and project structure — done
2. Frontend foundation and navigation — done
3. Local Companion and communication API — done
4. GPU detection and monitoring — done
5. GPU controls and profiles — done
6. 3D model management — done
7. Graphics settings and Preview — done
8. Benchmark — done
9. Result storage and comparison — done
10. Localization — done (en, de, ru)
11. Security and reliability checks — done
12. Tests and documentation — done
13. Windows installer — done (install.iss)

## Notes

- The hardware adapters use Windows WMI for detection. Real-time telemetry
  (temperature, clocks, power, fan) requires the vendor management interface
  (NVML / ADL / Intel). When unavailable, capabilities are reported as
  `Unsupported` or `Unavailable` honestly — no fake values are produced.
- A clearly-labelled `MockGpuAdapter` is registered for development and testing
  only. It is never presented to the user as real hardware.
- SQLite is used for profiles, graphics profiles, benchmark results, models and
  app settings.
