param([string]$GameDir)
$ErrorActionPreference = 'Stop'

try {
  . (Join-Path $PSScriptRoot 'common.ps1')
  Confirm-GameStopped

  $game = Find-WorldApart $GameDir
  Confirm-WorldApart $game

  $pluginFolder = Join-Path $game 'BepInEx\plugins\MonthlyRestock9999'
  $dll = Join-Path $pluginFolder 'MonthlyRestock9999.dll'
  if (Test-Path -LiteralPath $dll -PathType Leaf) {
    Remove-Item -LiteralPath $dll -Force
    Write-Host ("已移除外掛：{0}" -f $dll)
  } else {
    Write-Host '未偵測到已安裝的 MonthlyRestock9999.dll。'
  }

  if (Test-Path -LiteralPath $pluginFolder -PathType Container) {
    $remaining = Get-ChildItem -LiteralPath $pluginFolder -Force
    if ($remaining.Count -eq 0) {
      Remove-Item -LiteralPath $pluginFolder -Force
    }
  }

  $cfg = Join-Path $game 'BepInEx\config\com.local.buwenfanchen.monthlyrestock9999.cfg'
  if (Test-Path -LiteralPath $cfg -PathType Leaf) {
    Remove-Item -LiteralPath $cfg -Force
    Write-Host ("已移除設定：{0}" -f $cfg)
  }

  Write-Host '解除安裝完成。' -ForegroundColor Green
} catch {
  Write-Host ('解除安裝未完成：' + $_.Exception.Message) -ForegroundColor Red
  exit 1
}
