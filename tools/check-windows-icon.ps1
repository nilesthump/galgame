#requires -Version 7.2
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'

# Both Godot and NSIS copy the ICO frames verbatim. Only inspect PE resources,
# never the appended ZIP/installer payload. Latin-1 maps each byte to one char
# for an ordinal subsequence search in PowerShell.
$pe = [Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead($Exe))
try {
    $table = $pe.PEHeaders.PEHeader.ResourceTableDirectory
    $bytes = $pe.GetSectionData($table.RelativeVirtualAddress).GetContent(0, $table.Size)
    $resources = [Text.Encoding]::Latin1.GetString([byte[]]$bytes)
} finally { $pe.Dispose() }

$icon = [IO.File]::ReadAllBytes("$PSScriptRoot/../icon.ico")
$frames = @{}
for ($i = 0; $i -lt [BitConverter]::ToUInt16($icon, 4); $i++) {
    $entry = 6 + 16 * $i
    $size = if ($icon[$entry]) { [int]$icon[$entry] } else { 256 }
    $length = [BitConverter]::ToInt32($icon, $entry + 8)
    $offset = [BitConverter]::ToInt32($icon, $entry + 12)
    $frames[$size] = [Text.Encoding]::Latin1.GetString($icon, $offset, $length)
}
foreach ($size in 16, 32, 48, 64, 128, 256) {
    if (!$frames[$size] -or !$resources.Contains($frames[$size])) {
        throw "Missing or incorrect ${size}px icon in $Exe."
    }
}
Write-Host "Verified all six icon sizes in $(Split-Path -Leaf $Exe)."
