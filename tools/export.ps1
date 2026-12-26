#requires -Version 7.2
# Run on Windows with the .NET 10 SDK. Supply -GodotExe or use -InstallGodot.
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
        if ($Step -eq 'plugin' -and $text -cnotmatch '(?m)^AFTERHOURS_PLUGIN_OK\s*$') {
            throw 'The exported game did not print AFTERHOURS_PLUGIN_OK.'
        }
        if ($Step -eq 'smoke') {
            Get-Content -LiteralPath $log | Where-Object { $_ -match '^AFTERHOURS_MOVIE_OK' } | Out-Host
        }
        if ($Step -eq 'plugin') {
            Get-Content -LiteralPath $log | Where-Object { $_ -match '^(\[plugin-check\]|AFTERHOURS_PLUGIN_OK)' } | Out-Host
        }
    } catch {
        if (Test-Path $log) { Get-Content -LiteralPath $log -Tail 100 | Out-Host }
        throw
    } finally {
        $proc.Dispose()
    }
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ("AfterHours-" + [Guid]::NewGuid())
$project = Join-Path $stage 'project'
$out = Join-Path $stage 'win-x64'
$dist = Join-Path $root 'dist'
[void][IO.Directory]::CreateDirectory($out)
Push-Location -LiteralPath $root
try {
    # Build a clean host. Never move the user's plugins or let Godot import them.
    [void][IO.Directory]::CreateDirectory("$project/expansions")
    [void][IO.Directory]::CreateDirectory("$project/tests")
    foreach ($item in @('AfterHours.csproj', 'AfterHours.sln', 'project.godot', 'export_presets.cfg',
                        'Main.tscn', 'icon.png', 'icon.png.import', 'icon.ico', 'src', 'content', 'assets', 'credits')) {
        Copy-Item -LiteralPath (Join-Path $root $item) -Destination $project -Recurse -Force
    }
    # Both Windows packages share the workflow run number. Local exports use 0.
    $build = [int]$env:GITHUB_RUN_NUMBER
    $settings = Join-Path $project 'project.godot'
    $config = (Get-Content -LiteralPath $settings -Raw -Encoding utf8).Replace('[application]', "[application]`nconfig/build_number=$build")
    Set-Content -LiteralPath $settings -Value $config -Encoding utf8NoBOM -NoNewline
    # The Android preset starts adb with the staging folder as its working
    # directory. Never start or shut down a developer's adb for Windows builds.
    $presets = Join-Path $project 'export_presets.cfg'
    $desktop = (Get-Content -LiteralPath $presets -Raw -Encoding utf8) -split '(?m)^\[preset\.1\]', 2
    Set-Content -LiteralPath $presets -Value $desktop[0] -Encoding utf8NoBOM -NoNewline
    Get-ChildItem -LiteralPath "$root/tests" -Force |
        Where-Object Name -NotIn @('bin', 'obj', 'orbit.json') |
        Copy-Item -Destination "$project/tests" -Recurse -Force
    Copy-Item -LiteralPath "$root/expansions/.gdignore", "$root/expansions/relay" -Destination "$project/expansions" -Recurse -Force
    Set-Location -LiteralPath $project
    dotnet build AfterHours.csproj
    if ($LASTEXITCODE) { throw 'Build failed.' }
    dotnet run --project tests/Checks.csproj -- .
    if ($LASTEXITCODE) { throw 'Game checks failed.' }

    $exe = Join-Path $out 'AfterHours.exe'
    Invoke-GameProcess $GodotExe 'import' @('--path', $project, '--import')
    Invoke-GameProcess $GodotExe 'export' @('--path', $project, '--export-release', 'Windows Desktop', $exe)
    & "$PSScriptRoot/check-windows-icon.ps1" -Exe $exe
    $data = 'data_AfterHours_windows_x86_64'
    foreach ($name in @('AfterHours.exe', 'AfterHours.pck', "$data/AfterHours.dll", "$data/AfterHours.runtimeconfig.json",
                       "$data/GodotSharp.dll", "$data/coreclr.dll", "$data/hostfxr.dll")) {
        if ((Get-Item -LiteralPath (Join-Path $out $name)).Length -le 0) {
            throw "Empty export file $name."
        }
    }

    foreach ($dir in @('content', 'expansions', 'assets', 'credits')) {
        Copy-Item -LiteralPath (Join-Path $project $dir) -Destination $out -Recurse -Force
        Get-ChildItem -LiteralPath (Join-Path $out $dir) -Recurse -File -Force |
            Where-Object { $_.Name -eq '.gdignore' -or $_.Extension -eq '.import' } |
            Remove-Item -Force
    }
    $binaries = @($exe, "$out/AfterHours.pck", "$out/$data/AfterHours.dll")
    if (Test-Path -LiteralPath "$out/expansions/orbit") { throw 'Sample plugin already installed.' }
    $before = Get-FileHash -LiteralPath $binaries -Algorithm SHA256
    Invoke-GameProcess $exe 'smoke' @('--', '--smoke') 150

    # Freeze the Windows package before the first install. Exercise the actual
    # plugin ZIP from a separate directory, using this same exported executable.
    $packages = @('AfterHours-win-x64.zip')
    [IO.Compression.ZipFile]::CreateFromDirectory($out, "$stage/AfterHours-win-x64.zip")
    $sample = Join-Path $root 'expansions/orbit'
    if (Test-Path -LiteralPath $sample -PathType Container) {
        $package = "$stage/plugin/expansions/orbit"
        [void][IO.Directory]::CreateDirectory($package)
        Copy-Item -LiteralPath "$sample/manifest.json", "$sample/main.gd" -Destination $package
        $packages += 'AfterHours-orbit.zip'
        $pluginZip = "$stage/AfterHours-orbit.zip"
        [IO.Compression.ZipFile]::CreateFromDirectory("$stage/plugin", $pluginZip)
        $sequence = Join-Path $root 'tests/orbit.json'
        if (Test-Path -LiteralPath "$out/expansions/orbit") { throw 'Sample plugin present before plugin check.' }
        Invoke-GameProcess $exe 'plugin' @('--', '--plugin-check', $pluginZip, $sequence) 90
        if (Test-Path -LiteralPath "$out/expansions/orbit") { throw 'Sample plugin not removed.' }
    }
    foreach ($file in $before) {
        $after = (Get-FileHash -LiteralPath $file.Path -Algorithm SHA256).Hash
        if ($after -ne $file.Hash) { throw "Host changed during verification: $($file.Path)" }
        Write-Host "Unchanged SHA256 $(Split-Path -Leaf $file.Path) $after"
    }
    [void][IO.Directory]::CreateDirectory($dist)
    foreach ($name in $packages) {
        Move-Item -LiteralPath "$stage/$name" -Destination (Join-Path $dist $name) -Force
        Write-Host "Verified dist/$name"
    }
} finally {
    Pop-Location
    Remove-Item -LiteralPath $stage -Recurse -Force
}
