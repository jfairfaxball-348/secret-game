# Looks for anything that must not leave this machine or reach the player. Run before every commit.
#   1. Personal details: user name, computer name, profile path, git identity.
#   2. Hints about the design in the places the player reads.
#   3. Files that should never be tracked.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\env.ps1"
Set-Location $Repo
$problems = New-Object System.Collections.Generic.List[string]

# Everything git would take, whether or not it is staged yet.
$files = @(git ls-files --cached --others --exclude-standard | Where-Object { Test-Path $_ -PathType Leaf })
$binary = '.png', '.ogg', '.wav', '.glb', '.blend', '.ico', '.res', '.ttf', '.otf', '.land'

# 1. Personal details. Reports where, never what.
$private = @{}
$private['user name'] = $env:USERNAME
$private['computer name'] = $env:COMPUTERNAME
$private['profile path'] = $env:USERPROFILE
$private['git name'] = (git config user.name)
$private['git address'] = (git config user.email)
foreach ($f in $files) {
    if ([IO.Path]::GetExtension($f) -in $binary) { continue }
    $text = [IO.File]::ReadAllText((Join-Path $Repo $f))
    foreach ($kind in $private.Keys) {
        $value = $private[$kind]
        if (-not $value -or $value.Length -lt 4) { continue }
        foreach ($form in @($value, $value.Replace('\', '/'), $value.Replace('\', '\\')) | Select-Object -Unique) {
            if ($text.IndexOf($form, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $problems.Add("$f contains the $kind"); break }
        }
    }
    if ($text -match '(?i)[a-z]:[\\/]+users[\\/]+[a-z0-9._-]+') { $problems.Add("$f contains a path inside a user profile") }
    if ($text -match '(gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,}|sk-[A-Za-z0-9-]{30,}|-----BEGIN [A-Z ]*PRIVATE KEY)') { $problems.Add("$f contains something shaped like a secret") }
}

# 2. What the player may see. The word list itself is sealed.
$words = @(Get-Content (Join-Path $Repo 'sealed\WORDS.txt') | Where-Object { $_ -and -not $_.StartsWith('#') } | ForEach-Object { $_.Trim() })
$pattern = '(?i)\b(' + (($words | ForEach-Object { [regex]::Escape($_) }) -join '|') + ')\b'
foreach ($f in 'README.md', 'STATE.md') {
    if ((Get-Content (Join-Path $Repo $f) -Raw) -match $pattern) { $problems.Add("$f holds a word from the sealed list") }
}
foreach ($subject in (git log --format=%s)) {
    if ($subject -notmatch '^Session \d\d: (setup|checkpoint \d+|complete)$') { $problems.Add('a commit subject is not neutral') }
}
$settings = Get-Content (Join-Path $Repo 'game\project.godot') -Raw
if ($settings -notmatch '(?m)^config/name="secret-game"') { $problems.Add('the program name in project.godot is not secret-game') }
if ($settings -notmatch '(?m)^file_logging/enable_file_logging.pc=false') { $problems.Add('the engine would write a log file into the player''s profile') }
$exe = Join-Path $BuildDir 'secret-game\secret-game.exe'
if (Test-Path $exe) {
    $info = (Get-Item $exe).VersionInfo
    foreach ($field in 'ProductName', 'FileDescription', 'CompanyName') {
        if ($info.$field -and $info.$field.Trim() -ne 'secret-game') { $problems.Add("the exported program's $field is '$($info.$field.Trim())'") }
    }
}

# 3. Things that do not belong in the repository.
foreach ($f in $files) {
    if ($f -match '^(captures|build|\.local)/') { $problems.Add("$f should be ignored") }
    if ((Get-Item (Join-Path $Repo $f)).Length -gt 5MB) { $problems.Add("$f is larger than 5 MB") }
}

if ($problems.Count) { $problems | Sort-Object -Unique | ForEach-Object { Write-Host "LEAK: $_" }; exit 1 }
Write-Host "Clean: $($files.Count) files checked."
