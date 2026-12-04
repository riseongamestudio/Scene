param([switch]$Check, [string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'Generator~/RiseOn.Scene.Analyzer.csproj'
$output = Join-Path $root 'Runtime/Analyzer/RiseOn.Scene.Analyzer.dll'
$version = & $Dotnet --version
if ($LASTEXITCODE -ne 0 -or $version -ne '8.0.408') { throw 'Analyzer builds require .NET SDK 8.0.408 for reproducible DLL parity.' }
& $Dotnet build $project --configuration Release --nologo /p:RestoreLockedMode=true /p:PathMap="$root=/_/Scene"
if ($LASTEXITCODE -ne 0) { throw 'Analyzer build failed.' }
$built = Join-Path $root 'Generator~/bin/Release/netstandard2.0/RiseOn.Scene.Analyzer.dll'
if ($Check) {
    if (!(Test-Path -LiteralPath $output) -or (Get-FileHash -LiteralPath $built).Hash -ne (Get-FileHash -LiteralPath $output).Hash) { throw 'Committed analyzer differs from source. Run tools/build-analyzer.ps1.' }
} else {
    New-Item -ItemType Directory -Force (Split-Path $output) | Out-Null
    Copy-Item -LiteralPath $built -Destination $output
}
