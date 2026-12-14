function Find-WorldApart([string]$hint) {
  if ($hint) { return $hint.Trim().Trim('"') }
  $dirs = New-Object System.Collections.Generic.List[string]
  $steam = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
  if ($steam) {
    $dirs.Add($steam.Replace('/', '\'))
    $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path -LiteralPath $vdf) {
      foreach ($line in Get-Content -LiteralPath $vdf -Encoding UTF8) {
        if ($line -match '"path"\s*"([^"]+)"') {
          $dirs.Add($Matches[1].Replace('\\', '\'))
        }
      }
    }
  }
  foreach ($library in $dirs) {
    $manifest = Join-Path $library 'steamapps\appmanifest_4209920.acf'
    if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { continue }
    $line = Get-Content -LiteralPath $manifest -Encoding UTF8 | Where-Object { $_ -match '"installdir"\s*"([^"]+)"' } | Select-Object -First 1
    if ($line -match '"installdir"\s*"([^"]+)"') {
      $candidate = Join-Path (Join-Path $library 'steamapps\common') $Matches[1]
      if (Test-Path -LiteralPath (Join-Path $candidate 'WorldApart.exe') -PathType Leaf) { return $candidate }
    }
  }
  $entered = Read-Host '未找到遊戲目錄，請輸入包含 WorldApart.exe 的遊戲路徑'
  if (!$entered) { return $null }
  return $entered.Trim().Trim('"')
}

function Confirm-WorldApart([string]$path) {
  if (!$path -or !(Test-Path -LiteralPath (Join-Path $path 'WorldApart.exe') -PathType Leaf)) {
    throw '遊戲目錄不正確，未找到 WorldApart.exe。'
  }
}

function Confirm-GameStopped {
  if (Get-Process -Name WorldApart -ErrorAction SilentlyContinue) {
    throw '請先完全退出遊戲，再執行此程式。'
  }
}
