#requires -Version 7.2
# Install the editor outside the project and only extract x64 Windows templates.
$ErrorActionPreference = 'Stop'
$version = '4.8'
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

$editor = Get-VerifiedArchive "${base}_win64.zip" '949d5e8cb5c6e59d6c62ba925e41eb944500a11f5bf3f1959bfc6adf7b416b61229814de9a9ab6f834f40db6324c7a7dd76c16bdd631a7829d1e128c234fca79'
[IO.Compression.ZipFile]::ExtractToDirectory($editor, $cache, $true)

$pack = Get-VerifiedArchive "${base}_export_templates.tpz" '50110c0834c8a5bd183aba85842d6836798084f22f25874d8289f2a4605e2192b732aba35d9298deb46314765f36f8461526fa655f0660fc58495535b130992c'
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
