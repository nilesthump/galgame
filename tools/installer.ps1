#requires -Version 7.2
# Run after ./tools/export.ps1 on Windows. Use -Verify on a clean user account.
# pwsh -File ./tools/installer.ps1 -Version v2026.12.0 -Verify
# Supply -MakeNsis path/to/makensis.exe for an existing NSIS 3.13 installation.
[CmdletBinding()]
param(
    [string]$Version,
    [switch]$Verify,
    [string]$MakeNsis
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$Version) { $Version = (Get-Content -LiteralPath "$root/VERSION" -Raw).Trim() }
if ($Version -cnotmatch '^v([0-9]{4})\.(0[1-9]|1[0-2])\.(0|[1-9][0-9]{0,4})$' -or [int]$Matches[3] -gt 65535) {
    throw "Expected vYYYY.MM.PATCH (patch from 0 to 65535), got '$Version'."
}
$fileVersion = '{0}.{1}.{2}.0' -f $Matches[1], [int]$Matches[2], $Matches[3]
$dist = Join-Path $root 'dist'
$portable = Join-Path $dist 'AfterHours-win-x64.zip'
$name = "AfterHours-$Version-Setup-x64.exe"
if (!$IsWindows -and $Verify) { throw 'Installer verification requires Windows.' }

function Get-Compiler {
    if ($MakeNsis) { return (Get-Command $MakeNsis -CommandType Application).Source }
    if (!$IsWindows) { return (Get-Command makensis -CommandType Application).Source }
    # Portable compiler; no changes to the machine or its installed NSIS versions.
    $file = 'NSIS%203/3.13/nsis-3.13.zip'
    $urls = @("https://downloads.sourceforge.net/project/nsis/$file",
              "https://sourceforge.net/projects/nsis/files/$file/download",
              "https://netix.dl.sourceforge.net/project/nsis/$file")
    $sha = 'ba63dffc4410ee89193e1cb5a41989991bd77c61068da17e3156d136b7b0b3d8'
    $zip = Join-Path $stage 'nsis.zip'
    foreach ($url in $urls) {
        & curl.exe -fsSL --max-time 60 --retry 1 $url -o $zip
        if ($LASTEXITCODE -eq 0 -and (Get-FileHash -LiteralPath $zip).Hash -eq $sha) {
            [IO.Compression.ZipFile]::ExtractToDirectory($zip, $stage)
            return Join-Path $stage 'nsis-3.13/Bin/makensis.exe'
        }
    }
    throw 'NSIS 3.13 download or SHA256 check failed. Supply a local compiler with -MakeNsis.'
}

function Invoke-Checked([string]$Exe, [string]$Arguments) {
    $start = [Diagnostics.ProcessStartInfo]::new($Exe, $Arguments)
    $start.UseShellExecute = $false
    $start.WorkingDirectory = $stage
    $proc = [Diagnostics.Process]::Start($start)
    try {
        if (!$proc.WaitForExit(120000)) { $proc.Kill($true); throw "Timeout running $Exe" }
        if ($proc.ExitCode) { throw "$Exe exited with $($proc.ExitCode)" }
    } finally { $proc.Dispose() }
}

function Test-Installer {
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AfterHours'
    $link = Join-Path ([Environment]::GetFolderPath('Programs')) '零点续币.lnk'
    if ((Test-Path -LiteralPath $key) -or (Test-Path -LiteralPath $link)) {
        throw 'Use a clean Windows test account. This account already has a game installation or shortcut.'
    }
    $app = Join-Path $stage '测试 AfterHours'
    $uninstall = Join-Path $app 'Uninstall.exe'
    $plugin = Join-Path $app 'expansions/user-test/marker.txt'
    # Never execute the artifact that will be published. Exercise literal
    # Unicode paths and characters that would be unsafe in a shell command.
    $downloads = Join-Path $stage '下载 & Setup (1) %TEMP%'
    [void][IO.Directory]::CreateDirectory($downloads)
    $setup = Join-Path $downloads $name
    $nearby = @("$setup.bak", "$downloads/AfterHours-v2026.12.0-Setup-x64.exe", "$downloads/AfterHours-win-x64.zip")
    Set-Content -LiteralPath $nearby -Value 'keep' -NoNewline
    $artifact = Join-Path $stage $name
    $hash = (Get-FileHash -LiteralPath $artifact).Hash
    function Test-SetupCopy([string]$Arguments) {
        Copy-Item -LiteralPath $artifact -Destination $setup
        Invoke-Checked $setup $Arguments
        $deadline = [DateTime]::UtcNow.AddSeconds(20)
        while ((Test-Path -LiteralPath $setup) -and [DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Milliseconds 100
        }
        if ((Test-Path -LiteralPath $setup) -or !(Test-Path -LiteralPath $uninstall) -or
            !(Test-Path -LiteralPath "$app/AfterHours.exe") -or (Get-FileHash -LiteralPath $artifact).Hash -ne $hash) {
            throw 'Setup cleanup failed or affected the installed game or publishable installer.'
        }
        foreach ($file in $nearby) {
            if ((Get-Content -LiteralPath $file -Raw) -cne 'keep') { throw "Modified neighbor: $file" }
        }
    }
    try {
        # NSIS takes the entire remainder of the command line as the unquoted /D value.
        Test-SetupCopy "/S /D=$app"
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $plugin))
        Set-Content -LiteralPath $plugin -Value 'retain' -NoNewline
        # An in-use payload must not turn a failed update into a cleanup.
        $failedSetup = Join-Path $downloads '重试 Setup.exe'
        Copy-Item -LiteralPath $artifact -Destination $failedSetup
        $lock = [IO.File]::Open("$app/AfterHours.pck", 'Open', 'Read', 'None')
        try {
            $failed = $false
            try { Invoke-Checked $failedSetup '/S' }
            catch { if ($_.Exception.Message -notmatch ' exited with [1-9]') { throw }; $failed = $true }
            if (!$failed) { throw 'Expected a locked-file update to fail.' }
        } finally { $lock.Dispose() }
        # The update must use the registered destination and restore the payload.
        Set-ItemProperty -LiteralPath $key -Name DisplayVersion -Value 'v2026.11.0'
        Set-Content -LiteralPath "$app/AfterHours.pck" -Value 'outdated' -NoNewline
        Test-SetupCopy '/S'
        if ((Get-FileHash -LiteralPath $failedSetup).Hash -ne $hash) { throw 'Removed installer after failure.' }
        Write-Host 'Verified cleanup after fresh install and update, including adjacent file retention.'
        if (!(Test-Path -LiteralPath $link) -or (Get-ItemPropertyValue $key DisplayVersion) -cne $Version) {
            throw 'Missing shortcut or incorrect version registration.'
        }
        & "$PSScriptRoot/check-windows-icon.ps1" -Exe $uninstall
        foreach ($file in $files) {
            $target = Join-Path $app $file
            if ((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath (Join-Path $payload $file)).Hash) {
                throw "Installed file mismatch: $file"
            }
        }
        Write-Host "Verified $($files.Count) installed files against the tested Windows ZIP."
        $log = Join-Path $stage 'launch.log'
        Invoke-Checked "$app/AfterHours.exe" "--headless --log-file `"$log`" --quit-after 5"
        $output = Get-Content -LiteralPath $log -Raw
        if ($output -notmatch 'Godot Engine' -or $output -match '(?im)^\s*(SCRIPT )?ERROR:|Unhandled exception') {
            throw "Installed game startup failed. $output"
        }
    } finally {
        # _?= keeps the uninstaller in this process so CI waits for all its work.
        if (Test-Path -LiteralPath $uninstall) { Invoke-Checked $uninstall "/S _?=$app" }
    }
    if ((Get-Content -LiteralPath $plugin -Raw) -cne 'retain' -or (Test-Path -LiteralPath $key) -or
        (Test-Path -LiteralPath $link) -or ($files | Where-Object { Test-Path -LiteralPath (Join-Path $app $_) })) {
        throw 'Uninstall check failed.'
    }
    Write-Host 'Verified installed game startup, uninstall and user plugin retention.'
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ("AfterHours-Setup-" + [Guid]::NewGuid())
$payload = Join-Path $stage 'payload'
try {
    [IO.Compression.ZipFile]::ExtractToDirectory($portable, $payload)
    $files = @(Get-ChildItem -LiteralPath $payload -File -Recurse -Force |
        ForEach-Object { [IO.Path]::GetRelativePath($payload, $_.FullName).Replace('/', '\') })
    if ($files -notcontains 'AfterHours.exe' -or $files -notcontains 'AfterHours.pck' -or
        ($files -match '[^A-Za-z0-9._\\-]')) { throw 'Unexpected or missing game files.' }
    # Only explicit, packaged files go into the uninstaller. RMDir only removes empty folders.
    $remove = foreach ($file in $files) { 'Delete "$INSTDIR\' + $file + '"' }
    $remove += Get-ChildItem -LiteralPath $payload -Directory -Recurse -Force |
        Sort-Object { $_.FullName.Length } -Descending |
        ForEach-Object { 'RMDir "$INSTDIR\' + [IO.Path]::GetRelativePath($payload, $_.FullName).Replace('/', '\') + '"' }
    Set-Content -LiteralPath "$stage/remove.nsh" -Value $remove -Encoding utf8BOM
    Copy-Item -LiteralPath "$PSScriptRoot/installer.nsi", "$root/icon.ico" -Destination $stage
    $compiler = Get-Compiler
    $opt = if ($IsWindows) { '/' } else { '-' }
    & $compiler "${opt}V2" "${opt}INPUTCHARSET" UTF8 "${opt}DVersionTag=$Version" "${opt}DFileVersion=$fileVersion" "$stage/installer.nsi"
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath "$stage/$name")) { throw 'Installer compilation failed.' }
    & "$PSScriptRoot/check-windows-icon.ps1" -Exe "$stage/$name"
    if ($Verify) { Test-Installer }
    Move-Item -LiteralPath "$stage/$name" -Destination (Join-Path $dist $name) -Force
    Write-Host "Built dist/$name"
} finally {
    Remove-Item -LiteralPath $stage -Recurse -Force
}
