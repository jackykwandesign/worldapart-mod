param(
  [string]$GameDir = "D:\SteamLibrary\steamapps\common\A1",
  [switch]$ForceCsc
)

$ErrorActionPreference = 'Stop'

$RepoRoot    = Split-Path -Parent $PSScriptRoot
$SrcDir      = Join-Path $RepoRoot "src"
$Csproj      = Join-Path $SrcDir "NpcTalentSearch.csproj"
$WorkshopDir = Join-Path $RepoRoot "workshop"
$OutDll      = Join-Path $WorkshopDir "NpcTalentSearch.dll"

New-Item -ItemType Directory -Force -Path $WorkshopDir | Out-Null

$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $ForceCsc -and $null -ne $dotnetCmd) {
  Write-Host "Building with dotnet SDK..."
  $binDir = Join-Path $SrcDir "bin\Release"
  & dotnet build $Csproj -c Release "-p:GameDir=$GameDir" "-p:OutDir=$binDir"
  if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }
  Copy-Item -LiteralPath (Join-Path $binDir "NpcTalentSearch.dll") -Destination $OutDll -Force
} else {
  Write-Host "dotnet SDK not found; compiling with Windows csc.exe against game .NET 6 runtime..."
  $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
  if (-not (Test-Path -LiteralPath $csc)) { throw "csc.exe not found at $csc" }

  $dotnetDir  = Join-Path $GameDir "dotnet"
  $coreDir    = Join-Path $GameDir "BepInEx\core"
  $interopDir = Join-Path $GameDir "BepInEx\interop"

  # Legacy csc.exe throws CS0008 when an IL2CPP interop DLL contains a self-referencing AssemblyRef.
  # Create sanitized compile-time reference copies under src\obj\csc-refs\ using Mono.Cecil.
  $cecilDll = Join-Path $coreDir "Mono.Cecil.dll"
  $refCacheDir = Join-Path $SrcDir "obj\csc-refs"
  New-Item -ItemType Directory -Force -Path $refCacheDir | Out-Null

  Add-Type -Path $cecilDll
  function Get-SanitizedRef([string]$dllPath) {
    $fileName = Split-Path -Leaf $dllPath
    $cached = Join-Path $refCacheDir $fileName
    $srcTime = (Get-Item -LiteralPath $dllPath).LastWriteTimeUtc
    if ((Test-Path -LiteralPath $cached -PathType Leaf) -and ((Get-Item -LiteralPath $cached).LastWriteTimeUtc -ge $srcTime)) {
      return $cached
    }

    $resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
    $resolver.AddSearchDirectory($interopDir)
    $resolver.AddSearchDirectory($coreDir)
    $resolver.AddSearchDirectory($dotnetDir)
    $rp = New-Object Mono.Cecil.ReaderParameters
    $rp.AssemblyResolver = $resolver
    $asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dllPath, $rp)
    $mod = $asm.MainModule
    $selfName = $asm.Name.Name
    $selfRef = $mod.AssemblyReferences | Where-Object { $_.Name -eq $selfName } | Select-Object -First 1
    if ($null -eq $selfRef) {
      $asm.Dispose()
      return $dllPath
    }

    $typeMap = @{}
    foreach ($td in $mod.Types) {
      $typeMap[$td.FullName] = $td
    }

    foreach ($td in $mod.Types) {
      if ($null -ne $td.BaseType -and $null -ne $td.BaseType.Scope -and $td.BaseType.Scope.Name -eq $selfName) {
        if ($typeMap.ContainsKey($td.BaseType.FullName)) {
          $td.BaseType = $typeMap[$td.BaseType.FullName]
        }
      }
      foreach ($nt in $td.NestedTypes) {
        if ($null -ne $nt.BaseType -and $null -ne $nt.BaseType.Scope -and $nt.BaseType.Scope.Name -eq $selfName) {
          if ($typeMap.ContainsKey($nt.BaseType.FullName)) {
            $nt.BaseType = $typeMap[$nt.BaseType.FullName]
          }
        }
      }
    }

    $mod.AssemblyReferences.Remove($selfRef) | Out-Null
    $asm.Write($cached)
    $asm.Dispose()
    Write-Host ("  Sanitized self-ref interop assembly for csc.exe: {0}" -f $fileName) -ForegroundColor DarkGray
    return $cached
  }

  $rawRefs = @(
    (Join-Path $dotnetDir "System.Private.CoreLib.dll"),
    (Join-Path $dotnetDir "System.Runtime.dll"),
    (Join-Path $dotnetDir "netstandard.dll"),
    (Join-Path $dotnetDir "mscorlib.dll"),
    (Join-Path $dotnetDir "System.Collections.dll"),
    (Join-Path $dotnetDir "System.Linq.dll"),
    (Join-Path $dotnetDir "System.ObjectModel.dll"),
    (Join-Path $coreDir "BepInEx.Core.dll"),
    (Join-Path $coreDir "BepInEx.Unity.IL2CPP.dll"),
    (Join-Path $coreDir "0Harmony.dll"),
    (Join-Path $coreDir "Il2CppInterop.Common.dll"),
    (Join-Path $coreDir "Il2CppInterop.Runtime.dll"),
    (Join-Path $interopDir "Il2Cppmscorlib.dll"),
    (Join-Path $interopDir "Il2CppSystem.dll"),
    (Join-Path $interopDir "Il2CppSystem.Core.dll"),
    (Join-Path $interopDir "A1Framework.dll"),
    (Join-Path $interopDir "A1GUI.dll"),
    (Join-Path $interopDir "A1ResourceSystem.dll"),
    (Join-Path $interopDir "A1.UPF.Runtime.dll"),
    (Join-Path $interopDir "Loxodon.Framework.dll"),
    (Join-Path $interopDir "Game.dll"),
    (Join-Path $interopDir "Luban.Runtime.dll"),
    (Join-Path $interopDir "SimpleSave.Runtime.dll"),
    (Join-Path $interopDir "UnityEngine.CoreModule.dll"),
    (Join-Path $interopDir "UnityEngine.UI.dll"),
    (Join-Path $interopDir "UnityEngine.UIModule.dll"),
    (Join-Path $interopDir "UnityEngine.TextRenderingModule.dll"),
    (Join-Path $interopDir "Unity.TextMeshPro.dll"),
    (Join-Path $interopDir "Unity.InputSystem.dll"),
    (Join-Path $interopDir "UnityEngine.InputModule.dll"),
    (Join-Path $interopDir "UnityEngine.InputLegacyModule.dll")
  )

  $args = New-Object System.Collections.Generic.List[string]
  $args.Add("/nologo")
  $args.Add("/nostdlib")
  $args.Add("/noconfig")
  $args.Add("/nowarn:1701")
  $args.Add("/target:library")
  $args.Add("/optimize+")
  $args.Add("/out:$OutDll")
  foreach ($r in $rawRefs) {
    if (-not (Test-Path -LiteralPath $r)) { throw "Missing reference DLL: $r" }
    $resolvedRef = if ($r.StartsWith($interopDir, [StringComparison]::OrdinalIgnoreCase)) { Get-SanitizedRef $r } else { $r }
    $args.Add("/r:$resolvedRef")
  }

  $csFiles = Get-ChildItem -LiteralPath $SrcDir -Filter "*.cs" -File | Sort-Object Name
  foreach ($csf in $csFiles) {
    $args.Add($csf.FullName)
  }

  & $csc @args
  if ($LASTEXITCODE -ne 0) { throw "csc.exe compilation failed with exit code $LASTEXITCODE" }
}

# Stamp PE TimeDateStamp & .NET #GUID MVID deterministically from the compiled bytes
# so identical source produces byte-for-byte identical DLLs even with legacy csc.exe.
function Set-DeterministicPe([string]$dllPath) {
  $bytes = [IO.File]::ReadAllBytes($dllPath)
  $peOff = [BitConverter]::ToInt32($bytes, 0x3C)
  $tsOff = $peOff + 8

  $mvidOff = -1
  for ($i = 0; $i -lt $bytes.Length - 16; $i++) {
    if ($bytes[$i] -eq 0x42 -and $bytes[$i+1] -eq 0x53 -and $bytes[$i+2] -eq 0x4A -and $bytes[$i+3] -eq 0x42) {
      $verLen = [BitConverter]::ToInt32($bytes, $i + 12)
      $p = $i + 16 + $verLen
      if (($p % 4) -ne 0) { $p += (4 - ($p % 4)) }
      $numStreams = [BitConverter]::ToUInt16($bytes, $p + 2)
      $p += 4
      for ($s = 0; $s -lt $numStreams; $s++) {
        $sOff = [BitConverter]::ToInt32($bytes, $p)
        $p += 8
        $nameStart = $p
        while ($bytes[$p] -ne 0) { $p++ }
        $sName = [Text.Encoding]::ASCII.GetString($bytes, $nameStart, $p - $nameStart)
        $p++
        if (($p % 4) -ne 0) { $p += (4 - ($p % 4)) }
        if ($sName -eq '#GUID') { $mvidOff = $i + $sOff; break }
      }
      break
    }
  }

  for ($k = 0; $k -lt 4; $k++) { $bytes[$tsOff + $k] = 0 }
  if ($mvidOff -ge 0) {
    for ($k = 0; $k -lt 16; $k++) { $bytes[$mvidOff + $k] = 0 }
  }

  $sha = [Security.Cryptography.SHA256]::Create()
  $hash = $sha.ComputeHash($bytes)
  $sha.Dispose()

  [Array]::Copy($hash, 0, $bytes, $tsOff, 4)
  if ($mvidOff -ge 0) {
    [Array]::Copy($hash, 4, $bytes, $mvidOff, 16)
  }
  [IO.File]::WriteAllBytes($dllPath, $bytes)
}

Set-DeterministicPe $OutDll
Write-Host ("Built: {0} ({1} bytes)" -f $OutDll, (Get-Item -LiteralPath $OutDll).Length) -ForegroundColor Green
