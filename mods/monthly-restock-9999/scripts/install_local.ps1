param(
  [string]$ModFolderName = "monthly_restock_9999"
)

$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot
$SrcMod   = Join-Path $RepoRoot "mod"
$DestRoot = Join-Path $env:USERPROFILE "AppData\LocalLow\Nuverse\WorldApart\Mods"
$DestMod  = Join-Path $DestRoot $ModFolderName

if (-not (Test-Path -LiteralPath (Join-Path $SrcMod "tables\tbnpcbagrule.patch.json"))) {
  throw "Patch file not found. Run scripts\build_patch.ps1 first."
}

New-Item -ItemType Directory -Force -Path $DestRoot | Out-Null
if (Test-Path -LiteralPath $DestMod) {
  Remove-Item -LiteralPath $DestMod -Recurse -Force
}
Copy-Item -LiteralPath $SrcMod -Destination $DestMod -Recurse -Force

Write-Host "Installed local mod to: $DestMod" -ForegroundColor Green
Write-Host "Launch the game -> Workshop/Mods -> Local Mods -> Enable 'Monthly Shop Restock 9999'."
