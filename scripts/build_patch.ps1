param(
  [string]$GameDir = "D:\SteamLibrary\steamapps\common\A1",
  [int]$TargetCount = 9999,
  [int]$MinOriginalCount = 1,
  [switch]$IncludeSpiritStones
)

$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot
$OutPatch = Join-Path $RepoRoot "mod\tables\tbnpcbagrule.patch.json"
$PkgDir   = Join-Path $GameDir "WorldApart_Data\StreamingAssets\yoo\DefaultPackage"

if (-not (Test-Path -LiteralPath $PkgDir)) {
  throw "DefaultPackage directory not found: $PkgDir"
}

Write-Host "Scanning YooAsset bundles in $PkgDir for tbnpcbagrule..."
$bundleFile = $null
Get-ChildItem -LiteralPath $PkgDir -Filter "*.bundle" | Where-Object { $_.Length -lt 40MB } | ForEach-Object {
  if ($null -ne $bundleFile) { return }
  $b = [IO.File]::ReadAllBytes($_.FullName)
  $ascii = [Text.Encoding]::ASCII.GetString($b)
  if ($ascii.Contains("tbnpcbagrule") -and $ascii.Contains("supplyItemList")) {
    $bundleFile = $_.FullName
  }
}

if ($null -eq $bundleFile) {
  throw "Could not find a bundle containing tbnpcbagrule and supplyItemList."
}
Write-Host "Found bundle: $bundleFile"

$cs = @"
using System;
using System.IO;
using System.Text;

public static class WorldApartBundleReader {
    public static byte[] DecompressLz4(byte[] src, int srcOff, int compSize, int uncompSize) {
        byte[] dst = new byte[uncompSize];
        int s = srcOff, sEnd = srcOff + compSize, d = 0;
        while (s < sEnd) {
            int token = src[s++];
            int litLen = token >> 4;
            if (litLen == 15) { int add; do { add = src[s++]; litLen += add; } while (add == 255); }
            if (litLen > 0) { Buffer.BlockCopy(src, s, dst, d, litLen); s += litLen; d += litLen; }
            if (s >= sEnd) break;
            int offset = src[s] | (src[s + 1] << 8);
            s += 2;
            int matchLen = (token & 0x0F) + 4;
            if ((token & 0x0F) == 15) { int add; do { add = src[s++]; matchLen += add; } while (add == 255); }
            int mPos = d - offset;
            for (int i = 0; i < matchLen; i++) dst[d++] = dst[mPos++];
        }
        return dst;
    }
    static uint ReadU32BE(byte[] b, ref int p) { uint v = ((uint)b[p] << 24) | ((uint)b[p+1] << 16) | ((uint)b[p+2] << 8) | b[p+3]; p += 4; return v; }
    static ulong ReadU64BE(byte[] b, ref int p) { ulong hi = ReadU32BE(b, ref p); ulong lo = ReadU32BE(b, ref p); return (hi << 32) | lo; }
    static ushort ReadU16BE(byte[] b, ref int p) { ushort v = (ushort)((b[p] << 8) | b[p+1]); p += 2; return v; }
    static string ReadCStr(byte[] b, ref int p) { int start = p; while (b[p] != 0) p++; string s = Encoding.UTF8.GetString(b, start, p - start); p++; return s; }
    static byte[] Slice(byte[] src, int off, int len) { byte[] r = new byte[len]; Buffer.BlockCopy(src, off, r, 0, len); return r; }

    public static byte[] DecompressBundleData(string path) {
        byte[] raw = File.ReadAllBytes(path);
        int baseOff = Encoding.ASCII.GetString(raw, 0, 8) == "A1BNDLHP" ? BitConverter.ToInt32(raw, 12) : 0;
        int p = baseOff;
        ReadCStr(raw, ref p); uint fmt = ReadU32BE(raw, ref p); ReadCStr(raw, ref p); ReadCStr(raw, ref p);
        ulong size = ReadU64BE(raw, ref p); uint compInfoSize = ReadU32BE(raw, ref p); uint uncompInfoSize = ReadU32BE(raw, ref p); uint flags = ReadU32BE(raw, ref p);
        if (fmt >= 7) { int rel = p - baseOff; p += (16 - (rel % 16)) % 16; }
        bool infoAtEnd = (flags & 0x80) != 0; int infoCompType = (int)(flags & 0x3F);
        byte[] blocksInfo; int dataStart;
        if (infoAtEnd) {
            int infoStart = baseOff + (int)size - (int)compInfoSize;
            blocksInfo = infoCompType == 0 ? Slice(raw, infoStart, (int)compInfoSize) : DecompressLz4(raw, infoStart, (int)compInfoSize, (int)uncompInfoSize);
            dataStart = p;
        } else {
            blocksInfo = infoCompType == 0 ? Slice(raw, p, (int)compInfoSize) : DecompressLz4(raw, p, (int)compInfoSize, (int)uncompInfoSize);
            dataStart = p + (int)compInfoSize;
        }
        if ((flags & 0x200) != 0) { int rel = dataStart - baseOff; dataStart += (16 - (rel % 16)) % 16; }
        int bp = 16; int blockCount = (int)ReadU32BE(blocksInfo, ref bp);
        var ms = new MemoryStream(); int cur = dataStart;
        for (int i = 0; i < blockCount; i++) {
            uint uSize = ReadU32BE(blocksInfo, ref bp); uint cSize = ReadU32BE(blocksInfo, ref bp); ushort bFlags = ReadU16BE(blocksInfo, ref bp);
            byte[] blockData = (bFlags & 0x3F) == 0 ? Slice(raw, cur, (int)cSize) : DecompressLz4(raw, cur, (int)cSize, (int)uSize);
            ms.Write(blockData, 0, blockData.Length); cur += (int)cSize;
        }
        return ms.ToArray();
    }
}
"@

Add-Type -TypeDefinition $cs
$payload = [WorldApartBundleReader]::DecompressBundleData($bundleFile)
$utf8 = [Text.Encoding]::UTF8.GetString($payload)

$markerIdx = $utf8.IndexOf('"supplyItemList":')
if ($markerIdx -lt 0) { throw "Failed to locate quoted supplyItemList in decompressed payload." }

$arrStart = $utf8.LastIndexOf("[", $markerIdx)
while ($arrStart -gt 0) {
  $slice = $utf8.Substring($arrStart, [Math]::Min(80, $utf8.Length - $arrStart))
  if ($slice -match '^\[\s*\{\s*"npcId"') { break }
  $arrStart = $utf8.LastIndexOf("[", $arrStart - 1)
}
if ($arrStart -lt 0) { throw "Failed to locate start of tbnpcbagrule JSON array." }

$depth = 0; $inStr = $false; $esc = $false; $end = $arrStart
for ($k = $arrStart; $k -lt $utf8.Length; $k++) {
  $ch = $utf8[$k]
  if ($esc) { $esc = $false; continue }
  if ($ch -eq '\') { if ($inStr) { $esc = $true }; continue }
  if ($ch -eq '"') { $inStr = -not $inStr; continue }
  if (-not $inStr) {
    if ($ch -eq '[' -or $ch -eq '{') { $depth++ }
    elseif ($ch -eq ']' -or $ch -eq '}') { $depth--; if ($depth -eq 0) { $end = $k; break } }
  }
}

$baseJson = $utf8.Substring($arrStart, $end - $arrStart + 1)
$rows = $baseJson | ConvertFrom-Json

$upsertRows = New-Object System.Collections.Generic.List[object]
$modifiedItems = 0

foreach ($row in $rows) {
  if ($null -eq $row.supplyItemList -or $row.supplyItemList.Count -eq 0) { continue }
  $changedThisNpc = $false
  foreach ($item in $row.supplyItemList) {
    # NpcHoldItemSupplyType.EVERY_MONTH == 2
    if ($item.supplyType -ne 2) { continue }
    # itemId 50000 is Spirit Stones (already 100000 or 200000)
    if (-not $IncludeSpiritStones -and $item.itemId -eq 50000) { continue }
    if ($item.count -ge $MinOriginalCount -and $item.count -lt $TargetCount) {
      $item.count = $TargetCount
      $modifiedItems++
      $changedThisNpc = $true
    }
  }
  if ($changedThisNpc) {
    $upsertRows.Add($row)
  }
}

$patchObj = [ordered]@{
  table     = "tbnpcbagrule"
  keyFields = @("npcId")
  upsert    = $upsertRows
}

$outDir = Split-Path -Parent $OutPatch
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$patchJson = $patchObj | ConvertTo-Json -Depth 20
[IO.File]::WriteAllText($OutPatch, $patchJson, (New-Object System.Text.UTF8Encoding $false))

Write-Host ("Generated {0}" -f $OutPatch) -ForegroundColor Green
Write-Host ("Patched NPC merchants: {0}, modified monthly supply items: {1} (target count = {2})" -f $upsertRows.Count, $modifiedItems, $TargetCount)
