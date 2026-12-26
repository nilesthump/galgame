#requires -Version 7.2
# Run on Windows with the .NET 8 SDK. Supply -GodotExe or use -InstallGodot.
[CmdletBinding(DefaultParameterSetName = 'Local')]
param(
    [Parameter(ParameterSetName = 'Local')][string]$GodotExe = $env:GODOT,
    [Parameter(ParameterSetName = 'Install', Mandatory)][switch]$InstallGodot
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ($InstallGodot) { $GodotExe = & "$PSScriptRoot/install-godot.ps1" }
if (!$GodotExe) { $GodotExe = 'godot' }
$GodotExe = (Get-Command $GodotExe -CommandType Application -ErrorAction Stop).Source

# Godot GUI executables must be awaited explicitly. Some export errors return 0.
function Invoke-GameProcess([string]$Exe, [string]$Step, [string[]]$Options, [int]$Seconds = 600) {
    $log = Join-Path $stage "$Step.log"
    $info = [Diagnostics.ProcessStartInfo]::new($Exe)
    $info.WorkingDirectory = Split-Path -Parent $Exe
    $info.UseShellExecute = $false
    foreach ($arg in (@('--headless', '--log-file', $log) + $Options)) {
        $info.ArgumentList.Add($arg)
    }
    $proc = [Diagnostics.Process]::Start($info)
    try {
        if (!$proc.WaitForExit($Seconds * 1000)) {
            $proc.Kill($true)
            $proc.WaitForExit()
            throw "$Step timed out after $Seconds seconds."
        }
        $text = Get-Content -LiteralPath $log -Raw
        if ($proc.ExitCode -ne 0 -or !$text -or $text -match '(?im)^\s*(SCRIPT )?ERROR:|Unhandled exception') {
            throw "$Step failed with exit code $($proc.ExitCode)."
        }
        if ($Step -eq 'smoke' -and $text -cnotmatch '(?m)^AFTERHOURS_OK\s*$') {
            throw 'The exported game did not print AFTERHOURS_OK.'
        }
    } catch {
        if (Test-Path $log) { Get-Content -LiteralPath $log -Tail 100 | Out-Host }
        throw
    } finally {
        $proc.Dispose()
    }
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ("AfterHours-" + [Guid]::NewGuid())
$out = Join-Path $stage 'win-x64'
[void][IO.Directory]::CreateDirectory($out)
Push-Location $root
try {
    dotnet build AfterHours.csproj
    if ($LASTEXITCODE) { throw 'Build failed.' }
    dotnet run --project tests/Checks.csproj -- .
    if ($LASTEXITCODE) { throw 'Game checks failed.' }

    $exe = Join-Path $out 'AfterHours.exe'
    Invoke-GameProcess $GodotExe 'import' @('--path', $root, '--import')
    Invoke-GameProcess $GodotExe 'export' @('--path', $root, '--export-release', 'Windows Desktop', $exe)
    $data = 'data_AfterHours_windows_x86_64'
    foreach ($name in @('AfterHours.exe', 'AfterHours.pck', "$data/AfterHours.dll", "$data/AfterHours.runtimeconfig.json",
                       "$data/GodotSharp.dll", "$data/coreclr.dll", "$data/hostfxr.dll")) {
        if ((Get-Item -LiteralPath (Join-Path $out $name)).Length -le 0) {
            throw "Empty export file $name."
        }
    }

    foreach ($dir in @('content', 'expansions', 'assets', 'credits')) {
        Copy-Item -LiteralPath (Join-Path $root $dir) -Destination $out -Recurse -Force
        Get-ChildItem -LiteralPath (Join-Path $out $dir) -Recurse -File -Force |
            Where-Object { $_.Name -eq '.gdignore' -or $_.Extension -eq '.import' } |
            Remove-Item -Force
    }
    Invoke-GameProcess $exe 'smoke' @('--', '--smoke') 30

    $name = 'AfterHours-win-x64.zip'
    $zip = Join-Path $stage $name
    [IO.Compression.ZipFile]::CreateFromDirectory($out, $zip)
    [void][IO.Directory]::CreateDirectory((Join-Path $root 'dist'))
    Move-Item -LiteralPath $zip -Destination "dist/$name" -Force
    Write-Host "Verified dist/$name"
} finally {
    Pop-Location
    Remove-Item -LiteralPath $stage -Recurse -Force
}
