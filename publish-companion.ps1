# Publish the GPUSetting Windows Companion as a self-contained executable.
# Run this from the repository root.
# Requires: .NET 10 SDK

$ErrorActionPreference = "Stop"

Write-Host "Publishing GPUSetting Companion (self-contained, win-x64)..." -ForegroundColor Cyan

dotnet publish companion/Companion.API/Companion.API.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=false `
  -p:PublishTrimmed=false `
  -o companion/Companion.API/bin/Release/net10.0-windows/win-x64/publish

if ($LASTEXITCODE -ne 0) {
  Write-Host "Publish failed." -ForegroundColor Red
  exit 1
}

$frontendPublish = Join-Path $PSScriptRoot 'frontend/dist'
if (-not (Test-Path $frontendPublish)) {
    throw 'Frontend build is missing. Run npm run build in the frontend directory first.'
}

$publishPath = Join-Path $PSScriptRoot 'companion/Companion.API/bin/Release/net10.0-windows/win-x64/publish'
$frontendDestination = Join-Path $publishPath 'frontend'
New-Item -ItemType Directory -Force -Path $frontendDestination | Out-Null
Copy-Item -Path (Join-Path $frontendPublish '*') -Destination $frontendDestination -Recurse -Force

Write-Host "Companion published to companion/Companion.API/bin/Release/net10.0-windows/win-x64/publish" -ForegroundColor Green
