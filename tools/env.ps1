# Shared paths and environment for every tool script. Dot-source it; it changes only this process.
$Repo      = Split-Path -Parent $PSScriptRoot
$Local     = Join-Path $Repo '.local'
$ToolsDir  = Join-Path $Local 'tools'
$Captures  = Join-Path $Repo 'captures'
$BuildDir  = Join-Path $Repo 'build'

$GodotVersion    = '4.8-stable'
$GodotTemplateId = '4.8.stable.mono'
$DotnetVersion   = '10.0.405'

$GodotDir    = Join-Path $ToolsDir 'godot\Godot_v4.8-stable_mono_win64'
$Godot       = Join-Path $GodotDir 'Godot_v4.8-stable_mono_win64_console.exe'
$TemplateDir = Join-Path $GodotDir "editor_data\export_templates\$GodotTemplateId"
$DotnetDir   = Join-Path $ToolsDir 'dotnet'
$Dotnet      = Join-Path $DotnetDir 'dotnet.exe'

# Keep the SDK, its caches and its first-run files inside the repository's ignored folder.
$env:DOTNET_ROOT                 = $DotnetDir
$env:DOTNET_MULTILEVEL_LOOKUP    = '0'
$env:DOTNET_CLI_HOME             = Join-Path $Local 'dotnet-home'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO               = '1'
# As in game/secret-game.csproj, which the engine only heeds in an exported program.
$env:DOTNET_TC_QuickJitForLoops  = '0'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE   = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE  = 'false'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH     = 'false'
$env:MSBUILDDISABLENODEREUSE     = '1'
$env:NUGET_PACKAGES              = Join-Path $Local 'nuget'
if (-not ($env:PATH -split ';' -contains $DotnetDir)) { $env:PATH = "$DotnetDir;$env:PATH" }

function Assert-Toolchain {
    foreach ($p in $Godot, $Dotnet, (Join-Path $TemplateDir 'windows_release_x86_64.exe')) {
        if (-not (Test-Path $p)) { throw "Toolchain missing. Run: .\sg setup" }
    }
}
