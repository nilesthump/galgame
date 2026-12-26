#requires -Version 7.2
# Install the editor outside the project and only extract x64 Windows templates.
$ErrorActionPreference = 'Stop'
$version = '4.5.1'
$release = "https://github.com/godotengine/godot/releases/download/$version-stable"
$base = "Godot_v$version-stable_mono"
$cache = Join-Path $env:LOCALAPPDATA 'AfterHours/BuildTools'
$templates = Join-Path $env:APPDATA "Godot/export_templates/$version.stable.mono"
[void][IO.Directory]::CreateDirectory($cache)
[void][IO.Directory]::CreateDirectory($templates)

# Digests from the release's SHA512-SUMS.txt.
function Get-VerifiedArchive([string]$Name, [string]$Digest) {
    $path = Join-Path $cache $Name
    if (!(Test-Path -LiteralPath $path) -or (Get-FileHash $path -Algorithm SHA512).Hash -ne $Digest) {
        Write-Host "Downloading $Name"
        & curl.exe -fLsS --retry 3 "$release/$Name" -o "$path.part"
        if ($LASTEXITCODE -ne 0 -or (Get-FileHash "$path.part" -Algorithm SHA512).Hash -ne $Digest) {
            throw "Download or SHA512 check failed for $Name."
        }
        Move-Item -LiteralPath "$path.part" -Destination $path -Force
    }
    return $path
}

$editor = Get-VerifiedArchive "${base}_win64.zip" '168fb2502fe979f7a2258d036cae9e5d6a32c96263fe9193a3e34e2be60d5024732a28f713b1ce3f962a74b731a72b1501df891e80bc97ddc1638191199b8a13'
[IO.Compression.ZipFile]::ExtractToDirectory($editor, $cache, $true)

$pack = Get-VerifiedArchive "${base}_export_templates.tpz" '5f4379634ca1cfc176a30da1ca5cee4407cdce0da18e1f60de12a3e7bf497f91b7e525479d90a8c13feaa4bee6a592b4ea332c81ac31501bf76f01804afe76ba'
$zip = [IO.Compression.ZipFile]::OpenRead($pack)
try {
    foreach ($entry in $zip.Entries) {
        if ($entry.Name -match '^(version\.txt|icudt_godot\.dat|windows_(debug|release)_x86_64(_console)?\.exe)$') {
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $templates $entry.Name), $true)
        }
    }
} finally {
    $zip.Dispose()
}
return Join-Path $cache "${base}_win64/${base}_win64.exe"
