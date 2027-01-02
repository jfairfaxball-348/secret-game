# The one entry point:  .\sg <command> [options]      Run it with no command for the list.
# Written without a param block on purpose, so that --options reach the game untouched.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\env.ps1"
$command = if ($args.Count) { $args[0] } else { 'help' }
# Copied, because PowerShell remembers which arguments looked like its own parameters and passes those on without quotes,
# so that everything after a space in "--do=pour:...; draw:..." would be lost without a word.
$rest = @(if ($args.Count -gt 1) { $args[1..($args.Count - 1)] | ForEach-Object { [string]::Copy($_) } })
$KitExe   = Join-Path $Repo 'tools\kit\bin\Debug\net10.0\SecretGame.Kit.exe'
$TestsExe = Join-Path $Repo 'tests\bin\Debug\net10.0\SecretGame.Tests.exe'
$GameDir  = Join-Path $Repo 'game'
$ExportDir = Join-Path $BuildDir 'secret-game'
$ExportExe = Join-Path $ExportDir 'secret-game.exe'

function Fail([string]$message, [int]$code = 1) { Write-Host "FAILED: $message"; exit $code }

function Take-Option([string]$name, [string]$default) {
    # Removes --name=value (or --name) from the remaining options and returns its value.
    foreach ($o in $script:rest) {
        if ($o -eq "--$name") { $script:rest = @($script:rest | Where-Object { $_ -ne $o }); return 'yes' }
        if ($o.StartsWith("--$name=")) { $script:rest = @($script:rest | Where-Object { $_ -ne $o }); return $o.Substring($name.Length + 3) }
    }
    return $default
}

function Resolve-Load {
    # The engine runs in its own folder, so --load=NAME becomes a full path. NAME is looked for here and in captures. The same for --strand=NAME.
    $script:rest = @(foreach ($o in $script:rest) {
        if ($o -notmatch '^--(load|strand)=(.*)$') { $o; continue }
        $kind, $name = $Matches[1], $Matches[2]
        $ending = if ($kind -eq 'load') { 'land' } else { 'strand' }
        $found = @($name, (Join-Path $Captures $name), (Join-Path $Captures "$name.$ending")) | Where-Object { Test-Path $_ -PathType Leaf } | Select-Object -First 1
        if (-not $found) { Fail "there is no saved $ending called $name" 2 }
        "--$kind=$((Resolve-Path $found).Path)"
    })
}

function Build-Code([string]$what = 'secret-game.sln') {
    $output = & $Dotnet build (Join-Path $Repo $what) -v quiet -nologo
    if ($LASTEXITCODE -ne 0) { $output | Sort-Object -Unique | Out-Host; Fail "build of $what" }
}

function Import-Assets {
    # The engine must prepare new or changed assets once. Skipped when only the inside of code files has changed.
    $stamp = Join-Path $GameDir '.godot\imported.stamp'
    $assets = Get-ChildItem $GameDir -Recurse -File |
        Where-Object { $_.FullName -notlike '*\.godot\*' -and $_.Extension -notin '.cs', '.csproj', '.import', '.uid' }
    $newest = ($assets | Measure-Object LastWriteTimeUtc -Maximum).Maximum
    $scripts = @(Get-ChildItem (Join-Path $GameDir 'src') -Recurse -Filter *.cs).Count
    $state = "$($assets.Count) $($newest.Ticks) $scripts"
    if ((Test-Path $stamp) -and (Get-Content $stamp -Raw).Trim() -eq $state) { return }
    & $KitExe stage --seconds 180 --strict --quiet --home $StageHome -- $Godot --headless --path $GameDir --import | Out-Host
    if ($LASTEXITCODE -ne 0) { Fail 'asset import' }
    Set-Content $stamp $state -Encoding ascii
}

function Build-All {
    # --built skips this, for running several commands side by side after one build. Two builds at once would fight over files.
    if (Take-Option 'built' '') { return }
    Assert-Toolchain; Build-Code; Import-Assets
}

function Build-Kit {
    if (Take-Option 'built' '') { return }
    Assert-Toolchain; Build-Code 'tools\kit\SecretGame.Kit.csproj'
}

function Show-Timing([string]$file) {
    $r = Get-Content $file -Raw | ConvertFrom-Json
    $t = $r.timing
    if ($t.sampled_frames -and $t.sampled_frames -lt $t.frames) { Write-Host "  Percentiles, parts and examples use $($t.sampled_frames) sampled frames. Counts over budget and worst cover all frames." }
    Write-Host ('{0} frames at {1}: median {2} ms, 99% under {3} ms, worst {4} ms, {5} over 16.7 ms. Graphics {6} ms. Memory {7:N0} MB. First picture after {8:N1} s. {9} KB of rubbish a frame.' -f `
        $t.frames, $r.pixels, $t.frame_ms.median, $t.frame_ms.p99, $t.frame_ms.max, $t.over_16_7_ms, $t.render_gpu_ms.median, $r.process_mb, ($r.first_picture_ms / 1000), $t.managed_kb_per_frame)
    if ($r.loading) { Write-Host "  loading, in seconds: $($r.loading)" }
    if ($r.cleared_too_early) { Write-Host "  Rubbish was cleared $($r.cleared_too_early) time(s) while the scene was being built. Raise the numbers in Rubbish.cs." }
    Write-Host "  Rubbish was cleared $($t.collections) time(s), $($t.large_collections) of them large, and held everything up for $($t.paused_ms) ms altogether."
    foreach ($line in @($t.doings) + @($t.parts) + @($t.slowest) + @($r.facts.lands)) { if ($line) { Write-Host "  $line" } }
    if ($t.prepared_late.Count) { Write-Host "  New to the graphics driver after the first picture, so slow on another machine: $($t.prepared_late -join '; ')" }
}

# A place where everything can be done that a player can do, and all of it in one go. Whoever makes a new act work adds it here.
$Everywhere = @('--land=toys', '--find=Fork', '--do=pour:-3,-13,3,30@0-3', '--at=-3,-16,0.1,0', '--weight=0.3', '--foes=toller:-3,2,0.7,1;ewer:14,-16,0.5,0;moult:-17,-16,0,0')
$EveryAct = 'gear@0.16-0.72;pour@0.2-0.68;gear@7.56-8.62;draw@0.8-2.2;depths@2.26-2.39;move:1,0@2.5-2.65;pour@2.7-3.6;strike@3.8-3.94;draw@4.8-5;depths@5.46-5.54;move:0,1@5.6-6.6;jump@6.1-6.4;move:1,0@6.6-7.4;slip@6.9-7;pour@7.6-8.6;move:0,-1@8.7-9.4;jump@8.8-9.3;heavy@9.15-9.3;heavy@10.6-10.7;eye:1,0@11.1-11.5;eye:0,1@11.5-11.8;move:-1,0@11.8-12.4;slip@12-12.3;focus@12.4-12.5;move:0,1@12.6-13.8;strike@13.2-13.25;strike@13.5-13.55;strike@13.8-13.85;heavy@14.4-14.5;move:0,1@15-15.5;slip@15.2-15.3;strike@15.4-15.45'
$StageHome = Join-Path $Local 'stage-home'
function Start-Staged([string[]]$program, [string[]]$gameOptions, [int]$seconds, [string]$log, [string[]]$stageOptions = @(), [string[]]$window = @('--windowed')) {
    # Every unattended run goes through here: private desktop, own settings folder, no sound, a time limit, and
    # errors are failures. Display sync stays off: nothing refreshes a private desktop, so waiting for it takes 46 ms a frame.
    # Whoever starts the program without options gets it on the whole screen. These runs need a window of a known size instead.
    $stage = @('stage', '--seconds', $seconds, '--strict', '--log', $log, '--home', $StageHome) + $stageOptions
    $stage += @('--') + $program + @('--audio-driver', 'Dummy', '--disable-vsync') + $window
    & $KitExe @stage @gameOptions | Out-Host
    return $LASTEXITCODE
}

switch ($command) {
    'setup'  {
        # --from=DIR uses archives already on disk. --keep-downloads leaves them in .local\downloads.
        $from = Take-Option 'from' ''
        $keep = [bool](Take-Option 'keep-downloads' '')
        & "$PSScriptRoot\setup.ps1" -From $from -KeepDownloads:$keep
        exit $LASTEXITCODE
    }

    'build'  { Build-All; Write-Host 'Build ready.' }

    'test'   {
        # .\sg test            everything
        # .\sg test Flow       only tests whose full name contains the word
        if (-not (Take-Option 'built' '')) { Assert-Toolchain; Build-Code 'tests\SecretGame.Tests.csproj' }
        $filter = @(if ($rest.Count) { '-method'; "*$($rest[0])*" })
        & $TestsExe -noLogo @filter; exit $LASTEXITCODE
    }

    'run'    {
        # Plays in real time. On the private stage unless --visible, which would show the game on the player's screen.
        # As in play it goes from one land to the next: with --bot=average --stay=5 somebody leaves each of them after five seconds. What stays the same from session to session is --land=toys.
        # --exported takes the program that .\sg export has made, which is compiled ahead: what holds up a frame only there is what a player would notice.
        $visible = Take-Option 'visible' ''
        $exported = Take-Option 'exported' ''
        Resolve-Load
        $seconds = [int](Take-Option 'seconds' '15')
        if ($exported) { Build-Kit; if (-not (Test-Path $ExportExe)) { Fail 'there is no exported program yet. Run .\sg export first' 2 } } else { Build-All }
        if ($visible) { & $Godot --path $GameDir -- @rest; exit $LASTEXITCODE }
        New-Item -ItemType Directory -Force $Captures | Out-Null
        $program = if ($exported) { @($ExportExe) } else { @($Godot, '--path', $GameDir) }
        $code = Start-Staged $program (@('--', "--out=$Captures\run", "--play=$seconds") + $rest) ($seconds + 60) "$Captures\run.log" @(if ($exported) { '--times', '--bare', '--quiet' } else { '--times' })
        if ($code -ne 0) { Fail 'run' $code }
        Show-Timing "$Captures\run\report.json"
    }

    'capture' {
        # .\sg capture NAME [--frames=1,60,120 | --frames=start:step:count] [--columns=3] [--size=1920x1080] [--seed=1] ...
        # Writes frames, sheet.png and report.json into captures\NAME.
        if ($rest.Count -and -not $rest[0].StartsWith('--')) { $name = $rest[0]; $rest = @($rest | Select-Object -Skip 1) } else { $name = 'capture' }
        $drivers = (Take-Option 'driver' 'vulkan,d3d12') -split ','
        $seconds = [int](Take-Option 'seconds' '120')
        Resolve-Load
        Build-All
        $out = Join-Path $Captures $name
        if (Test-Path $out) { Remove-Item $out -Recurse -Force }
        New-Item -ItemType Directory -Force $out | Out-Null
        $code = 1
        foreach ($d in $drivers) {
            # The second back end is the fallback if the first cannot draw, for example after a driver reset.
            $program = @($Godot, '--path', $GameDir, '--rendering-driver', $d, '--fixed-fps', '60')
            $code = Start-Staged $program (@('--', "--out=$out") + $rest) $seconds "$out\log.txt"
            if ($code -eq 0) { break }
            Write-Host "Back end $d failed with $code."
            # A mistake in our own code or options would only fail again.
            if (Select-String -Path "$out\log.txt" -Pattern 'Exception:' -Quiet) { break }
        }
        if ($code -ne 0) { Fail 'capture' $code }
        Write-Host "Captured to captures\$name"
    }

    'export' {
        # Builds the program as the player would get it, then starts it on the private stage to prove that it runs.
        Build-All
        if (Test-Path $ExportDir) { Remove-Item $ExportDir -Recurse -Force }
        New-Item -ItemType Directory -Force $ExportDir | Out-Null
        & $KitExe stage --seconds 300 --strict --quiet --home $StageHome --log "$BuildDir\export.log" -- $Godot --headless --path $GameDir --export-release win $ExportExe
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $ExportExe)) { Get-Content "$BuildDir\export.log" -Tail 30; Fail 'export' }
        $size = (Get-ChildItem $ExportDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
        Write-Host ('Exported {0:N0} MB to build\secret-game. Starting it with no developer tools on the path:' -f $size)
        foreach ($launch in 'first ever', 'second') {
            $smoke = Join-Path $Captures "export-smoke-$($launch.Split(' ')[0])"
            $fresh = @('--times', '--bare', '--quiet') + @(if ($launch -eq 'first ever') { '--fresh' })
            $unseen = @(if ($launch -eq 'first ever') { '--unseen' })
            $code = Start-Staged @($ExportExe) (@('--', "--out=$smoke", '--play=2', '--record=1', '--opening') + $unseen) 60 "$BuildDir\smoke.log" $fresh
            if ($code -ne 0) { Fail "the exported program did not start and exit cleanly ($launch launch)" $code }
            Write-Host "$launch launch: " -NoNewline; Show-Timing "$smoke\report.json"
            $played = Get-Content "$smoke\report.json" -Raw | ConvertFrom-Json
            if ($played.cleared_too_early) { Fail 'the exported program cleared rubbish while it was building the scene' }
            if ($played.facts.elapsed -le $played.facts.began) { Fail 'the exported program did not advance' }
            if ($launch -eq 'first ever') { $leftAt = $played.facts.elapsed }
            elseif ($played.facts.began -ne $leftAt) { Fail 'the exported program did not resume where it stopped' }
        }
        # Try the ordinary acts, going over from land to land and coming back into
        # the first air with both hands held. A bad engine lifetime fails quickly here.
        $tries = @{
            rubbish = @('--play=17', '--collect', "--act=$EveryAct", '--by=keys') + $Everywhere
            lands = @('--play=120', '--landings=1', '--collect=10', '--bot=average', '--stay=1', '--route=2', '--record=1')
            forms = @('--play=53', '--collect=10', '--opening', '--record=1', '--by=pad', '--act=move:-1,0@1-3;move:1,0@13-15;pour@38-60;draw@38-60;move:-1,0@42-46')
        }
        $workers = foreach ($try in $tries.Keys) {
            Start-Job -Name $try -ArgumentList $KitExe, $ExportExe, (Join-Path $Captures "export-smoke-$try"), "$BuildDir\smoke-$try.log", "$StageHome-$try", $tries[$try] {
                param($kit, $program, $out, $log, $home_, $options)
                & $kit stage --seconds 170 --strict --quiet --bare --log $log --home $home_ --fresh -- $program --audio-driver Dummy --disable-vsync --windowed -- "--out=$out" @options 2>&1 | Out-Null
                $LASTEXITCODE
            }
        }
        foreach ($worker in $workers) {
            $code = $worker | Wait-Job | Receive-Job
            if ($code -ne 0) { Get-Content "$BuildDir\smoke-$($worker.Name).log" -Tail 30; Fail "the exported program lets go of something too early, $($worker.Name) (see `"Handing things to the engine`" in TECH.md)" $code }
        }
        $workers | Remove-Job
        $trip = (Get-Content (Join-Path $Captures 'export-smoke-lands\report.json') -Raw | ConvertFrom-Json).facts
        $all = (Get-Content (Join-Path $Captures 'export-smoke-rubbish\report.json') -Raw | ConvertFrom-Json).facts
        if (!$all.hill -or $all.inside -or $all.missing -ne 0) { Fail 'did not visit the inside and come back' }
        $forms = (Get-Content (Join-Path $Captures 'export-smoke-forms\report.json') -Raw | ConvertFrom-Json).facts
        if ($forms.original -eq 0 -or $forms.first -ge 3900 -or $forms.bank -le 0) { Fail 'the first air did not come back under both hands' }
        $went = @($trip.lands).Count
        if ($went -lt 2 -or $trip.landings -ne 1 -or -not ($trip.dives -like '*side 2,*')) { Fail "nobody came down on the right land in time ($went)" }
        # Then the view from which lands are tied, pushed and swapped, and the slow pass after it. On its own, because four programs at once are too many.
        $hung = Join-Path $Captures 'export-smoke-ties'
        $code = Start-Staged @($ExportExe) @('--', "--out=$hung", '--play=90', '--collect=10', '--bot=ties', '--stay=1', '--record=1', '--drop=1200', '--seed=3') 170 "$BuildDir\smoke.log" @('--bare', '--quiet', '--fresh')
        if ($code -ne 0) { Fail 'the exported program lets go of something too early where lands are tied (see "Handing things to the engine" in TECH.md)' $code }
        $tied = @((Get-Content "$hung\report.json" -Raw | ConvertFrom-Json).facts.strand -split ' ' | Where-Object { $_ }).Count
        if ($tied -lt 2) { Fail "only $tied lands were tied in time" }
        Write-Host "Played with rubbish cleared all the time, went over to $went lands and tied $tied, without an error."
        # And once as it is really used: without any option, on the whole screen, walked about with, paused and left by its own keys.
        # The program ends well only if it heard every one of them, and it has to remember what the player learned.
        $kept = Join-Path $StageHome 'Roaming\secret-game\settings.json'
        # Whoever is played has to stand somewhere first. Going somewhere counts after half a second.
        $keys = 'W@0.2-1.7 SPACE@1-1.2 ESCAPE@2.2-2.3 LEFT@2.7-2.8 ENTER@3.2-3.3'
        $code = Start-Staged @($ExportExe) @() 60 "$BuildDir\smoke.log" @('--bare', '--quiet', '--fresh', '--press', $keys, '--after', 'ready') @()
        if ($code -ne 0) { Fail 'the exported program did not do what its keys say' $code }
        $known = if (Test-Path $kept) { (Get-Content $kept -Raw | ConvertFrom-Json).known } else { @() }
        if (@($known) -notcontains 'Up' -or @($known) -notcontains 'Jump') { Fail "the exported program did not remember what was done in it (it knows: $known)" }
        if (-not (Test-Path "$StageHome\Roaming\secret-game\0\?.dat")) { Fail 'ordinary play did not save the journey' }
        Write-Host 'Played, paused and left with its own keys, and it remembered.'
    }

    'match' {
        Build-Kit
        if ($rest.Count -ne 2 -or $rest[0] -notmatch '^[1-9][0-9]*$' -or $rest[1] -notmatch '^[1-9][0-9]*$') { Fail 'use two record numbers' 2 }
        $books = Join-Path $StageHome 'Roaming\secret-game'
        & $KitExe match "$books\$($rest[0])" "$books\$($rest[1])"
        exit $LASTEXITCODE
    }

    'interrupt' {
        # Private exported starts, cut at seeded wall-clock times or either side of the handover.
        $mode = Take-Option 'mode' 'travel'
        $count = Take-Option 'count' $(if ($mode -eq 'edge') { '2' } else { '100' })
        $seed = Take-Option 'seed' '9'
        $id = [guid]::NewGuid().ToString('N')
        Build-Kit
        if (-not (Test-Path $ExportExe)) { Fail 'run sg export first' 2 }
        Write-Host "Run $id"
        & $KitExe interrupt $ExportExe "$Local\run-$id" "$Captures\run-$id" $mode $count $seed
        exit $LASTEXITCODE
    }

    'starts' {
        # .\sg starts [--count=45] [--collect]
        # Starts the exported program again and again, three side by side, each with a settings folder of its own, and says how many went wrong. For what shows once in a hundred starts. Each begins with
        # another number, as for whoever plays, because what is made first takes one more try now and then.
        Build-Kit
        if (-not (Test-Path $ExportExe)) { Fail 'there is no exported program yet. Run .\sg export first' 2 }
        $count = [int](Take-Option 'count' '45')
        $folder = Join-Path $Captures 'starts'
        if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
        New-Item -ItemType Directory -Force $folder | Out-Null
        $workers = foreach ($worker in 1..3) {
            Start-Job -ArgumentList $KitExe, $ExportExe, "$folder\$worker", ([math]::Floor(($count + 3 - $worker) / 3)), $rest {
                param($kit, $program, $out, $many, $options)
                $worker = [int](Split-Path $out -Leaf)
                for ($i = 1; $i -le $many; $i++) {
                    $seed = @(if (-not ($options -like '--seed=*')) { "--seed=$(100 * $worker + $i)" })
                    & $kit stage --seconds 60 --strict --quiet --bare --log "$out-$i.txt" --home "$out-home" -- $program --audio-driver Dummy --disable-vsync --windowed -- "--out=$out" --play=0.1 @seed @options 2>&1 | Out-Null
                    if ($LASTEXITCODE) { "ended with ${LASTEXITCODE}: $out-$i.txt"; continue }
                    Remove-Item "$out-$i.txt"
                    if ((Get-Content "$out\report.json" -Raw | ConvertFrom-Json).cleared_too_early) { "cleared rubbish while it was building the scene, with $seed" }
                }
                "$many done"
            }
        }
        $said = @($workers | Wait-Job | Receive-Job)
        $workers | Remove-Job
        $bad = @($said | Where-Object { $_ -notlike '* done' })
        $bad | ForEach-Object { Write-Host "  $_" }
        if ($bad.Count -or $said.Count -ne 3) { Fail "$($bad.Count) of $count starts" }
        Write-Host "$count starts, and all of them went well."
    }

    'react'  {
        # .\sg react [--react=20] [--rates=60,30] [--weight=0.5]
        # How long a key takes until a finished picture shows the answer, in real time.
        Resolve-Load
        Build-All
        New-Item -ItemType Directory -Force $Captures | Out-Null
        if (-not ($rest -like '--react=*')) { $rest += '--react=20' }
        exit (Start-Staged @($Godot, '--path', $GameDir) (@('--', '--land=toys', '--at=0,0,0.1,0') + $rest) 180 "$Captures\react.txt" @('--times'))
    }

    'hands'  {
        # .\sg hands [--act="..."] [--quality=low]
        # Plays the same script once with keys alone and once with a controller alone. Every act has to be in it, and the pictures have to be the same to the last bit.
        # Whoever makes a new act work adds it to $EveryAct and to the list of what must have been done.
        $act = Take-Option 'act' $EveryAct
        $quality = Take-Option 'quality' 'high'
        $must = 'Up', 'Jump', 'Heavy', 'Slip', 'Pour', 'Draw', 'Strike', 'Focus', 'Gear', 'Depths'
        Build-All
        $made = @{}
        foreach ($by in 'keys', 'pad') {
            $out = Join-Path $Captures "hands-$by"
            if (Test-Path $out) { Remove-Item $out -Recurse -Force }
            New-Item -ItemType Directory -Force $out | Out-Null
            $code = Start-Staged @($Godot, '--path', $GameDir, '--fixed-fps', '60') (@('--', "--out=$out") + $Everywhere + @("--act=$act", "--by=$by", "--quality=$quality", '--size=960x540', '--columns=6', '--frames=30:24:41')) 120 "$out\log.txt" @('--quiet')
            if ($code -ne 0) { Fail "playing with $by" $code }
            $done = (Get-Content "$out\report.json" -Raw | ConvertFrom-Json).facts.done.Split(' ')
            foreach ($one in $must) { if ($done -notcontains $one) { Fail "with $by nobody did: $one" } }
            # A nested Windows PowerShell may not have the module that exports Get-FileHash.
            $sha = [System.Security.Cryptography.SHA256]::Create()
            try {
                $made[$by] = @(Get-ChildItem $out -Filter 'frame_*.png' | Sort-Object Name | ForEach-Object {
                    [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($_.FullName)))
                })
            } finally { $sha.Dispose() }
            if ($made[$by].Count -ne 41) { Fail "expected 41 pictures for $by, got $($made[$by].Count)" }
        }
        $differ = @(0..($made['keys'].Count - 1) | Where-Object { $made['keys'][$_] -ne $made['pad'][$_] })
        if ($made['keys'].Count -ne $made['pad'].Count -or $differ.Count) { Fail "keys and controller do not do the same: $($differ.Count) of $($made['keys'].Count) pictures differ" }
        Write-Host "Keys alone and a controller alone did all of it ($($must -join ', ')), and $($made['keys'].Count) pictures are the same to the last bit."
    }

    'bench'  { Build-Kit; & $KitExe bench @rest; exit $LASTEXITCODE }

    'lab'    {
        # .\sg lab NAME [--ways="Slip=0|Slip=0.1"] [--times=20,60,180] [--cells=256] [--seed=1,2] [--land=hill|hollow] [--do="pour:0,0,2,10@0-20"] [--set=...]
        # Runs one land many ways at once without the engine. Writes maps seen from above, a row for each way, to captures\NAME.png.
        if ($rest.Count -and -not $rest[0].StartsWith('--')) { $name = $rest[0]; $rest = @($rest | Select-Object -Skip 1) } else { $name = 'lab' }
        Resolve-Load
        Build-Kit
        & $KitExe lab "--out=$Captures\$name.png" @rest; exit $LASTEXITCODE
    }
    'lands'  {
        # .\sg lands [NAME] [--seeds=24] [--from=1] [--form=all|NAME] [--columns=6] [--panel=320] [--list] [--reach=0.5] [--tries=8]
        # Makes many grounds, looks each of them over and says how many are good. With a name it draws maps of them as well. Fails if one is no good.
        Build-Kit
        $out = @()
        if ($rest.Count -and -not $rest[0].StartsWith('--')) { $out = @("--out=$Captures\$($rest[0]).png"); $rest = @($rest | Select-Object -Skip 1) }
        & $KitExe lands @out @rest; exit $LASTEXITCODE
    }

    'walk'   {
        # .\sg walk [--feel] [--trips=20] [--seed=1,2,3] [--land=hollow,hill,dam] [--worn=300] [--weights=0,0.5,1] [--worst]
        # Prints how moving feels as numbers, then lets bots cross worn lands at every weight. Fails if one of them never arrives.
        Build-Kit
        & $KitExe walk "--keep=$Captures\worn" @rest; exit $LASTEXITCODE
    }

    'tinker' {
        # .\sg tinker [--each] [--seed=1], or on lands that were made: [--made=40] [--from=1] [--only=Tank]
        # Lets a bot go about the land that is there to be played with and change it, saves it, loads it, and checks that all of it is still so. "--each": every change on a land of its own.
        Build-Kit
        & $KitExe tinker @rest; exit $LASTEXITCODE
    }

    'practice' {
        Build-Kit
        & $KitExe practice @rest; exit $LASTEXITCODE
    }
    'sounding' {
        Build-Kit
        & $KitExe sounding @rest; exit $LASTEXITCODE
    }
    'orbits' {
        # .\sg orbits [--fights=6] [--seed=1] [--only=skilled|Strikes|...] [--tell]
        Build-Kit
        & $KitExe orbits @rest; exit $LASTEXITCODE
    }
    'turn' {
        # .\sg turn [--lands=16] [--seed=101] [--hours=400] [--depth=quarter] [--rain=1.5,3,7]
        Build-Kit
        & $KitExe turn @rest; exit $LASTEXITCODE
    }
    'banks' {
        Build-Kit
        & $KitExe banks @rest; exit $LASTEXITCODE
    }
    'choir' {
        # .\sg choir [--seed=1] [--tell]
        Build-Kit
        & $KitExe choir @rest; exit $LASTEXITCODE
    }
    'away' {
        # .\sg away [--seed=1] [--lands=3]
        # Three bots close their books in the middle of a land. Each is opened again after minutes, days, weeks and a year, and by a clock that has gone wrong, and everything in it is compared.
        Build-Kit
        & $KitExe away @rest; exit $LASTEXITCODE
    }
    'strand' {
        # .\sg strand [--seed=1] [--lands=8] [--save=NAME]
        # NAME goes to captures\NAME.strand. A staged run opens that with --strand=NAME --record=N.
        # .\sg strand --rim [--seed=1] [--tell] [--save=NAME]   a bot cuts through the rim of one land, another only stands there, and all lands are compared
        # .\sg strand --ways [--same] [--seed=1] [--voyages=3] [--tell] [--save=NAME]
        #   Three bots that want different things, on the same voyages. Each picks its lands by what it sees of them, unless they all have to go the --same way.
        # .\sg strand --grow=HOURS --save=NAME [--only=1,2] [--tell] [--write=NAME2] [--draw=NAME3] [--near=KIND]
        #   What would become of the strands that were saved as NAME if so many hours went by. Takes seconds, but only hints at what bots make of such lands.
        Build-Kit
        New-Item -ItemType Directory -Force $Captures | Out-Null
        & $KitExe strand $Captures @rest; exit $LASTEXITCODE
    }
    'slope' {
        Build-Kit
        & $KitExe slope $Captures @rest; exit $LASTEXITCODE
    }
    'spar'   {
        # .\sg spar [--fights=12] [--seed=1] [--only=NAME] [--tell=0] [--each] [--toys], or on lands that were made: --made=26 [--from=1] [--form=NAME] [--each] [--tell]
        # Lets bots fight, three that do it more or less well and some that do one thing over and over. Fails if better is not clearly better, or if one habit wins everywhere.
        Build-Kit
        & $KitExe spar @rest; exit $LASTEXITCODE
    }

    'prices' {
        # Measures what each rendering feature costs on this machine at 1920x1080.
        Build-All
        Resolve-Load
        New-Item -ItemType Directory -Force $Captures | Out-Null
        $driver = Take-Option 'driver' 'vulkan'
        $program = @($Godot, '--path', $GameDir, '--rendering-driver', $driver)
        exit (Start-Staged $program (@('--', '--land=toys', '--prices') + $rest) 180 "$Captures\prices-$driver.txt" @('--times'))
    }

    'swatch' {
        # Draws the patterns that all materials are made from: the four of the fluid above, the four of all else below.
        Build-Kit
        New-Item -ItemType Directory -Force $Captures | Out-Null
        & $KitExe swatch "$Captures\swatch.png"; exit $LASTEXITCODE
    }

    'state'  { Build-Kit; & $KitExe state; exit $LASTEXITCODE }

    'check'  { & "$PSScriptRoot\check.ps1" @rest; exit $LASTEXITCODE }

    'save'   {
        # .\sg save 3          checks for leaks, commits everything as "Session NN: checkpoint 3", pushes
        # .\sg save complete   the same for "Session NN: complete", after STATE.md has been updated
        # The commit never carries the player's own git identity. --author="Name <address>" and --trailer="..." are optional.
        $author = Take-Option 'author' 'Claude <noreply@anthropic.com>'
        $trailer = Take-Option 'trailer' ''
        if (-not $rest.Count -or $rest[0] -notmatch '^(\d+|complete)$') { Fail 'say which: a checkpoint number, or complete' 2 }
        if ($author -notmatch '^(.+) <(.+)>$') { Fail 'the author must look like: Name <address>' 2 }
        $name, $address = $Matches[1], $Matches[2]
        & "$PSScriptRoot\check.ps1"
        if ($LASTEXITCODE -ne 0) { Fail 'nothing was committed' }
        $state = Get-Content (Join-Path $Repo 'STATE.md') -Raw
        $row = if ($rest[0] -eq 'complete') { 'Sessions completed' } else { 'Next session' }
        if ($state -notmatch "(?m)^\| $row \| (\d+)") { Fail 'STATE.md has no session number' }
        $subject = 'Session {0:00}: {1}' -f [int]$Matches[1], $(if ($rest[0] -eq 'complete') { 'complete' } else { "checkpoint $($rest[0])" })
        $message = @('-m', $subject) + @(if ($trailer) { '-m'; $trailer })
        # Git reports progress on the error stream, which must not count as failure here.
        $ErrorActionPreference = 'Continue'
        git -C $Repo add -A
        git -C $Repo -c "user.name=$name" -c "user.email=$address" commit --quiet @message
        if ($LASTEXITCODE -ne 0) { Fail 'commit' }
        git -C $Repo push --quiet
        if ($LASTEXITCODE -ne 0) { Fail 'push' }
        Write-Host "Saved: $subject"
    }

    default  {
        Write-Host @'
  .\sg setup      fetch the pinned tools into .local (once per clone)
  .\sg build      compile everything and prepare assets
  .\sg test       run the tests                       .\sg test WORD    only matching ones
  .\sg run        play on a private desktop           --seconds=15 --exported --land=toys --bot=average --stay=5
  .\sg capture    save pictures without showing them  NAME --frames=60,120 --columns=3 --size=1920x1080
  .\sg export     build and prove the Windows program  .\sg starts     start it many times  --count=45
  .\sg bench      time the simulation                 .\sg prices       time each rendering feature
  .\sg interrupt  cut off exported play and check recovery  --count=100 --mode=walk|travel|ties|edge --seed=9
  .\sg away       close the book for minutes, days and years, and compare what is in it  --seed=1
  .\sg match      compare two staged records at the same time  101 102
  .\sg hands      keys and controller do the same
  .\sg slope      compare different habits with the same hands
  .\sg sounding   test the three strokes and what a bot learned on each attempt
  .\sg orbits     the same for whoever is further down  --fights=6 --only=skilled --tell
  .\sg turn       the first land again, long afterwards  --lands=16
  .\sg banks      compare the same land in four hands
  .\sg react      how soon a press is answered       --react=20 --rates=60,30
  .\sg lab        compare many settings at once       NAME --ways="A=1|A=2" --times=20,60,180
  .\sg lands      make many grounds and draw maps     NAME --seeds=24 --from=1 --form=all
  .\sg walk       numbers of moving, and bots         --feel --trips=20 --seed=1,2,3 --worst
  .\sg tinker     let a bot try everything            --seed=2 --each --made=40 --from=1
  .\sg practice   try one, five and fifteen hours
  .\sg spar       let bots measure themselves         --fights=12 --only=skilled --tell=0 --toys --each --made=26 --from=1
  .\sg swatch     draw the patterns of all materials
  .\sg state      describe this machine               .\sg check        look for leaks
  .\sg save K     check, commit and push checkpoint K; "save complete" at the end of a session
'@
        if ($command -ne 'help') { exit 2 }
    }
}
exit 0
