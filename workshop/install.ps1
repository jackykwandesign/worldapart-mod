param([string]$GameDir)
$ErrorActionPreference = 'Stop'

try {
  . (Join-Path $PSScriptRoot 'common.ps1')
  Confirm-GameStopped

  $src = Join-Path $PSScriptRoot 'MonthlyRestock9999.dll'
  if (!(Test-Path -LiteralPath $src -PathType Leaf)) {
    throw '找不到 MonthlyRestock9999.dll，请检查工坊文件是否完整。'
  }

  $game = Find-WorldApart $GameDir
  Confirm-WorldApart $game

  if (!(Test-Path -LiteralPath (Join-Path $game 'BepInEx\core\BepInEx.Unity.IL2CPP.dll') -PathType Leaf)) {
    throw '未找到 BepInEx 6 IL2CPP 环境，请先安装 BepInEx 前置环境后再运行安装。'
  }

  $pluginFolder = Join-Path $game 'BepInEx\plugins\MonthlyRestock9999'
  $dest = Join-Path $pluginFolder 'MonthlyRestock9999.dll'
  New-Item -ItemType Directory -Force -Path $pluginFolder | Out-Null

  Copy-Item -LiteralPath $src -Destination $dest -Force
  Write-Host ("安装成功：{0}" -f $dest) -ForegroundColor Green
  Write-Host '现在可以启动游戏。首次启动后可在 BepInEx\config\com.local.buwenfanchen.monthlyrestock9999.cfg 修改上限。'
} catch {
  Write-Host ('安装未完成：' + $_.Exception.Message) -ForegroundColor Red
  exit 1
}
