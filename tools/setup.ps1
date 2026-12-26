<#
  Fetches the pinned toolchain into .local\tools (git-ignored). Safe to repeat.
  Everything comes from its official publisher and is checked against a SHA-512 before use.
  Each archive is fetched, checked and unpacked in its own process, all at the same time.
    -From <dir>       take the archives from a folder instead of the network (checksums still apply)
    -KeepDownloads    leave the archives in .local\downloads
#>
param([string]$From = '', [switch]$KeepDownloads)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\env.ps1"

$downloads = Join-Path $Local 'downloads'
$gh = 'https://github.com/godotengine/godot-builds/releases/download/4.8-stable'
$items = @(
    @{ Kind = 'sdk'
       Url  = 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip'
       Sha  = '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282'
       Dest = $DotnetDir
       Done = $Dotnet }
    @{ Kind = 'engine'
       Url  = "$gh/Godot_v4.8-stable_mono_win64.zip"
       Sha  = '949d5e8cb5c6e59d6c62ba925e41eb944500a11f5bf3f1959bfc6adf7b416b61229814de9a9ab6f834f40db6324c7a7dd76c16bdd631a7829d1e128c234fca79'
       Dest = (Join-Path $ToolsDir 'godot')
       Done = $Godot }
    @{ Kind = 'templates'
       Url  = "$gh/Godot_v4.8-stable_mono_export_templates.tpz"
       Sha  = '50110c0834c8a5bd183aba85842d6836798084f22f25874d8289f2a4605e2192b732aba35d9298deb46314765f36f8461526fa655f0660fc58495535b130992c'
       Dest = $TemplateDir
       Done = (Join-Path $TemplateDir 'windows_release_x86_64.exe') }
)

$work = {
    param($Item, $Downloads, $From)
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $curl = Join-Path $env:SystemRoot 'System32\curl.exe'
    $tar  = Join-Path $env:SystemRoot 'System32\tar.exe'
    $name = Split-Path $Item.Url -Leaf
    $file = Join-Path $Downloads $name
    if ($From) { $file = Join-Path $From $name }
    elseif (-not (Test-Path $file)) {
        & $curl --location --fail --silent --show-error --retry 5 --retry-delay 3 --output "$file.part" $Item.Url
        if ($LASTEXITCODE -ne 0) { throw "Download failed: $name" }
        Move-Item "$file.part" $file -Force
    }
    if ((Get-FileHash $file -Algorithm SHA512).Hash -ne $Item.Sha) { throw "Checksum mismatch: $name" }

    # Unpack to one side, then move into place, so an interrupted run leaves nothing half-made. Not beside the
    # destination: the templates belong inside the engine's folder, which does not exist yet.
    $tmp = $Item.Temp
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
    New-Item -ItemType Directory -Force $tmp | Out-Null
    if ($Item.Kind -eq 'templates') {
        $wanted = 'version.txt', 'windows_debug_x86_64.exe', 'windows_debug_x86_64_console.exe',
                  'windows_release_x86_64.exe', 'windows_release_x86_64_console.exe' | ForEach-Object { "templates/$_" }
        & $tar -xf $file -C $tmp --strip-components 1 @wanted
    }
    else { & $tar -xf $file -C $tmp }
    if ($LASTEXITCODE -ne 0) { throw "Could not unpack $name" }
    if ($Item.Kind -eq 'engine') {
        # Self-contained mode: settings, caches and templates stay beside this copy of the engine.
        Get-ChildItem $tmp -Directory | ForEach-Object { Set-Content (Join-Path $_.FullName '._sc_') '' -Encoding ascii }
    }
    "$name verified and unpacked"
}

foreach ($i in $items) { $i.Temp = Join-Path $ToolsDir "$($i.Kind).tmp" }

$needed = @($items | Where-Object { -not (Test-Path $_.Done) })
if ($needed.Count -eq 0) { Write-Host 'Toolchain already in place.'; exit 0 }
if ($From) { $From = (Resolve-Path $From).Path }
New-Item -ItemType Directory -Force $downloads, $ToolsDir | Out-Null
$jobs = foreach ($i in $needed) { Start-Job -ScriptBlock $work -ArgumentList $i, $downloads, $From }
$jobs | Wait-Job | Out-Null
$failed = $false
foreach ($j in $jobs) {
    try { Receive-Job $j -ErrorAction Stop | ForEach-Object { Write-Host $_ } }
    catch { Write-Host "FAILED: $($_.Exception.Message)"; $failed = $true }
}
if ($failed) { exit 1 }

# The engine goes first: the templates live inside its folder.
foreach ($kind in 'sdk', 'engine', 'templates') {
    $i = $needed | Where-Object { $_.Kind -eq $kind }
    if (-not $i) { continue }
    if (Test-Path $i.Dest) { Remove-Item $i.Dest -Recurse -Force }
    New-Item -ItemType Directory -Force (Split-Path $i.Dest) | Out-Null
    Move-Item $i.Temp $i.Dest
    if (-not (Test-Path $i.Done)) { throw "Expected file missing: $($i.Done)" }
}
if (-not $KeepDownloads -and -not $From) { Remove-Item $downloads -Recurse -Force }
Write-Host 'Toolchain ready.'
