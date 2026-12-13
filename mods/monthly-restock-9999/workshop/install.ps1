param([string]$GameDir)
$ErrorActionPreference = 'Stop'

try {
  . (Join-Path $PSScriptRoot 'common.ps1')
  Confirm-GameStopped

  $src = Join-Path $PSScriptRoot 'MonthlyRestock9999.dll'
  if (!(Test-Path -LiteralPath $src -PathType Leaf)) {
    throw '找不到 MonthlyRestock9999.dll，請檢查工坊檔案是否完整。'
  }

  $game = Find-WorldApart $GameDir
  Confirm-WorldApart $game

  if (!(Test-Path -LiteralPath (Join-Path $game 'BepInEx\core\BepInEx.Unity.IL2CPP.dll') -PathType Leaf)) {
    throw '未找到 BepInEx 6 IL2CPP 環境，請先安裝 BepInEx 前置環境後再執行安裝。'
  }

  $pluginFolder = Join-Path $game 'BepInEx\plugins\MonthlyRestock9999'
  $dest = Join-Path $pluginFolder 'MonthlyRestock9999.dll'
  New-Item -ItemType Directory -Force -Path $pluginFolder | Out-Null

  Copy-Item -LiteralPath $src -Destination $dest -Force
  Write-Host ("安裝成功：{0}" -f $dest) -ForegroundColor Green
  Write-Host '現在可以啟動遊戲。首次啟動後可在 BepInEx\config\com.local.buwenfanchen.monthlyrestock9999.cfg 自訂補貨上限。'
} catch {
  Write-Host ('安裝未完成：' + $_.Exception.Message) -ForegroundColor Red
  exit 1
}
