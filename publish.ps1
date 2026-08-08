<#
.SYNOPSIS
    Publishes MockPrinter as a self-contained Windows build that runs on a
    machine with no .NET runtime installed.

.DESCRIPTION
    Wraps `dotnet publish` with the flags for a self-contained, single-file
    executable. The printer artwork in Assets\ is copied next to the .exe (the
    app loads it from disk at startup), so the finished folder is what you ship.

.PARAMETER Runtime
    Target runtime identifier. Default win-x64; use win-arm64 for ARM devices.

.PARAMETER Configuration
    Build configuration, Release or Debug. Default Release.

.PARAMETER Output
    Output directory. Default publish\<runtime>.

.PARAMETER SingleFile
    Bundle the runtime and assemblies into one .exe. On by default; pass
    -SingleFile:$false to leave the runtime as loose DLLs beside the .exe.

.EXAMPLE
    .\publish.ps1

.EXAMPLE
    .\publish.ps1 -Runtime win-arm64
#>
[CmdletBinding()]
param(
    [string]$Runtime = 'win-x64',
    [ValidateSet('Release', 'Debug')][string]$Configuration = 'Release',
    [string]$Output,
    [bool]$SingleFile = $true
)

$ErrorActionPreference = 'Stop'
$projectDir = $PSScriptRoot
$project = Join-Path $projectDir 'MockPrinter.csproj'
if (-not $Output) { $Output = Join-Path $projectDir "publish\$Runtime" }

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET SDK (dotnet) was not found on PATH. Install it from https://dotnet.microsoft.com/download'
}

$mode = if ($SingleFile) { 'self-contained, single-file' } else { 'self-contained' }
Write-Host "Publishing MockPrinter ($Configuration, $Runtime, $mode)..." -ForegroundColor Cyan

$publishArgs = @(
    'publish', $project,
    '-c', $Configuration,
    '-r', $Runtime,
    '--self-contained', 'true',
    '-p:DebugType=none',
    '-o', $Output
)
if ($SingleFile) {
    $publishArgs += '-p:PublishSingleFile=true'
    $publishArgs += '-p:IncludeNativeLibrariesForSelfExtract=true'
    $publishArgs += '-p:EnableCompressionInSingleFile=true'
}

& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

$exe = Join-Path $Output 'MockPrinter.exe'
$size = if (Test-Path $exe) { '{0:N1} MB' -f ((Get-Item $exe).Length / 1MB) } else { '?' }

Write-Host ''
Write-Host 'Done. Self-contained build at:' -ForegroundColor Green
Write-Host "  $Output"
Write-Host "  MockPrinter.exe ($size) + Assets\"
