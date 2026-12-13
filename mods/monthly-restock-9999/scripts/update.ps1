param(
  [string]$SteamUser,
  [string]$PublishedFileId = "",
  [string]$AppId = "",
  [string]$ChangeNote = "",
  [ValidateSet(-1, 0, 1, 2)]
  [int]$Visibility = -1,
  [string]$PreviewFile = "",
  [string]$SteamCmdPath = "",
  [string]$GameDir = "",
  [switch]$SkipBuild,
  [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot
$EnvPath  = Join-Path $RepoRoot ".env"

# Load non-sensitive defaults from .env if present
$envMap = @{}
if (Test-Path -LiteralPath $EnvPath -PathType Leaf) {
  foreach ($line in Get-Content -LiteralPath $EnvPath -Encoding UTF8) {
    $trimmed = $line.Trim()
    if (-not $trimmed -or $trimmed.StartsWith("#")) { continue }
    $eq = $trimmed.IndexOf("=")
    if ($eq -gt 0) {
      $k = $trimmed.Substring(0, $eq).Trim()
      $v = $trimmed.Substring($eq + 1).Trim()
      $envMap[$k] = $v
    }
  }
}

if (-not $AppId           -and $envMap.ContainsKey("APP_ID"))            { $AppId           = $envMap["APP_ID"] }
if (-not $PublishedFileId -and $envMap.ContainsKey("PUBLISHED_FILE_ID")) { $PublishedFileId = $envMap["PUBLISHED_FILE_ID"] }
if (-not $SteamCmdPath    -and $envMap.ContainsKey("STEAMCMD_PATH"))     { $SteamCmdPath    = $envMap["STEAMCMD_PATH"] }
if (-not $GameDir         -and $envMap.ContainsKey("GAME_DIR"))          { $GameDir         = $envMap["GAME_DIR"] }
if (-not $PreviewFile     -and $envMap.ContainsKey("PREVIEW_FILE"))      { $PreviewFile     = $envMap["PREVIEW_FILE"] }
if ($Visibility -lt 0     -and $envMap.ContainsKey("VISIBILITY") -and $envMap["VISIBILITY"] -match '^[012]$') {
  $Visibility = [int]$envMap["VISIBILITY"]
}

if (-not $AppId)   { $AppId   = "4209920" }
if (-not $GameDir) { $GameDir = "D:\SteamLibrary\steamapps\common\A1" }

if (-not $ChangeNote) {
  if ($DryRun) {
    $ChangeNote = "Update (dry run)"
  } else {
    $ChangeNote = Read-Host "Enter change note for this update (e.g. v1.0.1: fix ...)"
    if (-not $ChangeNote) { $ChangeNote = "Update" }
  }
}

$releaseScript = Join-Path $PSScriptRoot "release.ps1"
$params = @{
  AppId             = $AppId
  ChangeNote        = $ChangeNote
  Visibility        = $Visibility
  GameDir           = $GameDir
  RequireExistingId = $true
}
if ($SteamUser)       { $params.SteamUser       = $SteamUser }
if ($PublishedFileId) { $params.PublishedFileId = $PublishedFileId }
if ($PreviewFile)     { $params.PreviewFile     = $PreviewFile }
if ($SteamCmdPath)    { $params.SteamCmdPath    = $SteamCmdPath }
if ($SkipBuild)       { $params.SkipBuild       = $true }
if ($DryRun)          { $params.DryRun          = $true }

& $releaseScript @params
