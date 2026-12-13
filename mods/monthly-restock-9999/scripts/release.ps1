param(
  [string]$SteamUser,
  [string]$ChangeNote = "Release v1.0.0",
  [ValidateSet(-1, 0, 1, 2)]
  [int]$Visibility = -1,
  [string]$AppId = "4209920",
  [string]$PublishedFileId = "",
  [string]$PreviewFile = "",
  [string]$SteamCmdPath = "",
  [string]$GameDir = "D:\SteamLibrary\steamapps\common\A1",
  [switch]$RequireExistingId,
  [switch]$SkipBuild,
  [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

$RepoRoot    = Split-Path -Parent $PSScriptRoot
$WorkshopDir = Join-Path $RepoRoot "workshop"
$VdfPath     = Join-Path $RepoRoot "workshop.vdf"
$EnvPath     = Join-Path $RepoRoot ".env"
$DescPath    = Join-Path $WorkshopDir "workshop_description.txt"
$BuildScript = Join-Path $PSScriptRoot "build.ps1"

function Resolve-SteamCmd([string]$hint) {
  if ($hint -and (Test-Path -LiteralPath $hint -PathType Leaf)) { return $hint }
  $cmd = Get-Command steamcmd -ErrorAction SilentlyContinue
  if ($cmd -and $cmd.Source) { return $cmd.Source }
  $candidates = @(
    "C:\steamcmd\steamcmd.exe",
    "D:\steamcmd\steamcmd.exe",
    (Join-Path $env:USERPROFILE "steamcmd\steamcmd.exe"),
    (Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Links\steamcmd.exe")
  )
  foreach ($c in $candidates) {
    if ($c -and (Test-Path -LiteralPath $c -PathType Leaf)) { return $c }
  }
  return $null
}

function Escape-VdfPath([string]$s) {
  return $s.Replace('\', '\\').Replace('"', '')
}

function Format-VdfText([string]$s) {
  return $s.Replace('"', "'").Replace("`r`n", "`n")
}

function Save-ReleaseEnv([string]$path, [string]$appIdVal, [string]$pubIdVal, [string]$steamCmdVal, [string]$gameDirVal, [int]$visVal, [string]$previewVal) {
  $lines = @(
    "# Auto-generated after successful Steam Workshop release/update (non-sensitive defaults for update scripts)",
    ("APP_ID={0}" -f $appIdVal),
    ("PUBLISHED_FILE_ID={0}" -f $pubIdVal),
    ("STEAMCMD_PATH={0}" -f $steamCmdVal),
    ("GAME_DIR={0}" -f $gameDirVal),
    ("VISIBILITY={0}" -f $visVal)
  )
  if ($previewVal) {
    $lines += ("PREVIEW_FILE={0}" -f $previewVal)
  }
  [IO.File]::WriteAllText($path, (($lines -join "`r`n") + "`r`n"), (New-Object System.Text.UTF8Encoding $false))
}

# 1. Optionally build MonthlyRestock9999.dll
if (-not $SkipBuild) {
  Write-Host "[1/4] Building MonthlyRestock9999.dll..." -ForegroundColor Cyan
  & $BuildScript -GameDir $GameDir
  if ($LASTEXITCODE -ne 0) { throw "Build failed." }
} else {
  Write-Host "[1/4] Skipping build (-SkipBuild)." -ForegroundColor Yellow
}

# 2. Validate workshop/ content folder
Write-Host "[2/4] Validating workshop/ files..." -ForegroundColor Cyan
$requiredFiles = @(
  "MonthlyRestock9999.dll",
  "common.ps1",
  "install.ps1",
  "uninstall.ps1",
  "安裝.bat",
  "卸載.bat",
  "使用說明.txt"
)
foreach ($f in $requiredFiles) {
  $fp = Join-Path $WorkshopDir $f
  if (-not (Test-Path -LiteralPath $fp -PathType Leaf)) {
    throw "Missing required Workshop file: $fp"
  }
}

# Locate preview image (workshop/ first, then repo root)
if ($PreviewFile -and -not (Test-Path -LiteralPath $PreviewFile -PathType Leaf)) {
  $inWorkshop = Join-Path $WorkshopDir (Split-Path -Leaf $PreviewFile)
  if (Test-Path -LiteralPath $inWorkshop -PathType Leaf) { $PreviewFile = $inWorkshop }
}
if (-not $PreviewFile) {
  foreach ($dir in @($WorkshopDir, $RepoRoot)) {
    foreach ($cand in @("preview.jpg", "preview.png", "cover.jpg", "cover.png")) {
      $p = Join-Path $dir $cand
      if (Test-Path -LiteralPath $p -PathType Leaf) { $PreviewFile = $p; break }
    }
    if ($PreviewFile) { break }
  }
}
if ($PreviewFile) {
  if (-not (Test-Path -LiteralPath $PreviewFile -PathType Leaf)) {
    throw "Preview file not found: $PreviewFile"
  }
  $sizeKB = [Math]::Round((Get-Item -LiteralPath $PreviewFile).Length / 1KB, 1)
  if ($sizeKB -gt 1024) {
    throw "Preview image is $sizeKB KB; Steam Workshop requires preview images under 1 MB (1024 KB)."
  }
  Write-Host ("  Preview image: {0} ({1} KB)" -f $PreviewFile, $sizeKB)
} else {
  Write-Host "  Warning: No preview.jpg / preview.png found in workshop/ or repo root (Steam requires a preview image under 1 MB for a new item)." -ForegroundColor Yellow
}

# 3. Create or update workshop.vdf while preserving existing publishedfileid
Write-Host "[3/4] Preparing workshop.vdf..." -ForegroundColor Cyan
$resolvedId = "0"
$existingTitle = "每月商店補貨 9999 (Monthly Shop Restock 9999)"
$effectiveVis  = if ($Visibility -ge 0) { $Visibility } else { 2 }

if (Test-Path -LiteralPath $VdfPath -PathType Leaf) {
  $rawVdf = Get-Content -LiteralPath $VdfPath -Raw -Encoding UTF8
  if ($rawVdf -match '"publishedfileid"\s*"(\d+)"') { $resolvedId = $Matches[1] }
  if ($rawVdf -match '"title"\s*"([^"]*)"') { $existingTitle = $Matches[1] }
  if ($Visibility -lt 0 -and $rawVdf -match '"visibility"\s*"(\d+)"') { $effectiveVis = [int]$Matches[1] }
}

if ($PublishedFileId) {
  if ($PublishedFileId -notmatch '^\d+$' -or $PublishedFileId -eq "0") {
    throw "Invalid -PublishedFileId '$PublishedFileId'. Must be a non-zero numeric Steam Workshop ID."
  }
  $resolvedId = $PublishedFileId
}

if ($RequireExistingId -and ($resolvedId -eq "0" -or $resolvedId -notmatch '^\d+$')) {
  throw "Update aborted: no existing non-zero publishedfileid found in .env or workshop.vdf. Pass -PublishedFileId <id> (or run release.ps1 for initial publish)."
}

$descriptionText = ""
if (Test-Path -LiteralPath $DescPath -PathType Leaf) {
  $descriptionText = (Get-Content -LiteralPath $DescPath -Raw -Encoding UTF8).Trim()
} else {
  $descriptionText = "將所有 NPC / 商店每月刷新的商品補貨數量提升至 9999（預設保留原本的靈石數量）。需要 BepInEx 6 IL2CPP 環境，訂閱後執行目錄中的 安裝.bat 即可。"
}

$vdfLines = @(
  '"workshopitem"',
  '{',
  ('    "appid"            "{0}"' -f $AppId),
  ('    "publishedfileid"  "{0}"' -f $resolvedId),
  ('    "contentfolder"    "{0}"' -f (Escape-VdfPath $WorkshopDir))
)
if ($PreviewFile) {
  $vdfLines += ('    "previewfile"      "{0}"' -f (Escape-VdfPath $PreviewFile))
}
$vdfLines += @(
  ('    "visibility"       "{0}"' -f $effectiveVis),
  ('    "title"            "{0}"' -f (Format-VdfText $existingTitle)),
  ('    "description"      "{0}"' -f (Format-VdfText $descriptionText)),
  ('    "changenote"       "{0}"' -f (Format-VdfText $ChangeNote)),
  '}'
)
$vdfContent = ($vdfLines -join "`r`n") + "`r`n"
[IO.File]::WriteAllText($VdfPath, $vdfContent, (New-Object System.Text.UTF8Encoding $false))

$modeLabel = if ($resolvedId -eq "0") { "NEW ITEM" } else { "UPDATE #$resolvedId" }
Write-Host ("  VDF written: {0} ({1}, visibility={2})" -f $VdfPath, $modeLabel, $effectiveVis)

# 4. Run SteamCMD
$steamCmd = Resolve-SteamCmd $SteamCmdPath
if (-not $steamCmd) {
  if ($DryRun) {
    Write-Host "[4/4] DryRun complete (steamcmd.exe not auto-detected; pass -SteamCmdPath when running for real)." -ForegroundColor Yellow
    Write-Host $vdfContent
    exit 0
  }
  throw "Could not find steamcmd.exe automatically. Pass -SteamCmdPath 'C:\path\to\steamcmd.exe'."
}

if (-not $SteamUser -and -not $DryRun) {
  $SteamUser = Read-Host "Enter your Steam username"
  if (-not $SteamUser) { throw "Steam username is required." }
}

Write-Host ("[4/4] SteamCMD: {0}" -f $steamCmd) -ForegroundColor Cyan
if ($DryRun) {
  Write-Host ("DryRun command: `"{0}`" +login {1} +workshop_build_item `"{2}`" +quit" -f $steamCmd, $(if ($SteamUser) { $SteamUser } else { "<SteamUser>" }), $VdfPath) -ForegroundColor Yellow
  Write-Host "--- workshop.vdf ---"
  Write-Host $vdfContent
  exit 0
}

& $steamCmd "+login" $SteamUser "+workshop_build_item" $VdfPath "+quit"
$exitCode = $LASTEXITCODE
if ($exitCode -ne 0) {
  throw "SteamCMD exited with code $exitCode."
}

$updatedVdf = Get-Content -LiteralPath $VdfPath -Raw -Encoding UTF8
if ($updatedVdf -match '"publishedfileid"\s*"(\d+)"' -and $Matches[1] -ne "0") {
  $newId = $Matches[1]
  Save-ReleaseEnv -path $EnvPath -appIdVal $AppId -pubIdVal $newId -steamCmdVal $steamCmd -gameDirVal $GameDir -visVal $effectiveVis -previewVal $PreviewFile
  Write-Host ""
  Write-Host ("Published / updated successfully! Workshop ID: {0}" -f $newId) -ForegroundColor Green
  Write-Host ("URL: https://steamcommunity.com/sharedfiles/filedetails/?id={0}" -f $newId) -ForegroundColor Green
  Write-Host ("Saved non-sensitive defaults to: {0}" -f $EnvPath) -ForegroundColor Cyan
  if ($effectiveVis -eq 2) {
    Write-Host "Note: Visibility is set to Hidden (2). Verify subscribing & 安裝.bat, then switch to Public (0) on Steam or re-run with -Visibility 0." -ForegroundColor Yellow
  }
}
