param(
  [string]$GameDir = "D:\SteamLibrary\steamapps\common\A1",
  [switch]$ForceCsc
)

$ErrorActionPreference = 'Stop'

$RepoRoot    = Split-Path -Parent $PSScriptRoot
$Csproj      = Join-Path $RepoRoot "src\MonthlyRestock9999.csproj"
$PluginCs    = Join-Path $RepoRoot "src\Plugin.cs"
$WorkshopDir = Join-Path $RepoRoot "workshop"
$OutDll      = Join-Path $WorkshopDir "MonthlyRestock9999.dll"

New-Item -ItemType Directory -Force -Path $WorkshopDir | Out-Null

$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $ForceCsc -and $null -ne $dotnetCmd) {
  Write-Host "Building with dotnet SDK..."
  $binDir = Join-Path $RepoRoot "src\bin\Release"
  & dotnet build $Csproj -c Release "-p:GameDir=$GameDir" "-p:OutDir=$binDir"
  if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }
  Copy-Item -LiteralPath (Join-Path $binDir "MonthlyRestock9999.dll") -Destination $OutDll -Force
} else {
  Write-Host "dotnet SDK not found; compiling with Windows csc.exe against game .NET 6 runtime..."
  $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
  if (-not (Test-Path -LiteralPath $csc)) { throw "csc.exe not found at $csc" }

  $dotnetDir  = Join-Path $GameDir "dotnet"
  $coreDir    = Join-Path $GameDir "BepInEx\core"
  $interopDir = Join-Path $GameDir "BepInEx\interop"

  $refs = @(
    (Join-Path $dotnetDir "System.Private.CoreLib.dll"),
    (Join-Path $dotnetDir "System.Runtime.dll"),
    (Join-Path $dotnetDir "netstandard.dll"),
    (Join-Path $dotnetDir "mscorlib.dll"),
    (Join-Path $dotnetDir "System.Collections.dll"),
    (Join-Path $dotnetDir "System.Linq.dll"),
    (Join-Path $coreDir "BepInEx.Core.dll"),
    (Join-Path $coreDir "BepInEx.Unity.IL2CPP.dll"),
    (Join-Path $coreDir "0Harmony.dll"),
    (Join-Path $coreDir "Il2CppInterop.Runtime.dll"),
    (Join-Path $interopDir "Il2Cppmscorlib.dll"),
    (Join-Path $interopDir "A1Framework.dll"),
    (Join-Path $interopDir "Game.dll"),
    (Join-Path $interopDir "Luban.Runtime.dll")
  )

  $args = New-Object System.Collections.Generic.List[string]
  $args.Add("/nologo")
  $args.Add("/nostdlib")
  $args.Add("/noconfig")
  $args.Add("/nowarn:1701")
  $args.Add("/target:library")
  $args.Add("/optimize+")
  $args.Add("/out:$OutDll")
  foreach ($r in $refs) {
    if (-not (Test-Path -LiteralPath $r)) { throw "Missing reference DLL: $r" }
    $args.Add("/r:$r")
  }
  $args.Add($PluginCs)

  & $csc @args
  if ($LASTEXITCODE -ne 0) { throw "csc.exe compilation failed with exit code $LASTEXITCODE" }
}

Write-Host ("Built: {0} ({1} bytes)" -f $OutDll, (Get-Item -LiteralPath $OutDll).Length) -ForegroundColor Green
