<#
.SYNOPSIS
    The last step of the tidy-up for the MAIN checkout: merges claude/cleanup-3rdparty (optional), moves the local
    raw sources of the packs into Assets/3rdParty, deletes the old pack folders and the empty folders, then checks.

.DESCRIPTION
    The merge brings every pack into Assets/3rdParty/<Pack> (in git, without raw sources). The old copies stay on
    disk at Assets/<Pack> as untracked or ignored files with THE SAME GUIDs, so Unity must not be opened while both
    exist. For each old pack folder this script:
      1. moves the files the new place does not have (PSD and other raw sources, Assets/3rdParty/.gitignore),
         never overwriting anything;
      2. deletes the old folder and its .meta;
    then deletes empty folders under Assets (nothing but .meta files in them), and checks:
      - every Unity editor on this project is closed (before anything else);
      - no old pack folder is left, no GUID is used by two .meta files;
      - the GUID scan Tools/Cleanup/check-pack-refs.sh (UI -> Synty hits are expected until claude/ui-voxel lands);
      - what git status shows afterwards.
    Without -Apply it only prints what it would do (dry run). A log goes to Logs/finish-pack-move.txt.

.EXAMPLE
    # From the main checkout, editor closed. Before the merge, run the copy of the script on the branch:
    & .\.claude\worktrees\cleanup-3rdparty\Tools\Cleanup\Finish-PackMove.ps1 -ProjectPath . -Merge -DiscardFontResave
    & .\.claude\worktrees\cleanup-3rdparty\Tools\Cleanup\Finish-PackMove.ps1 -ProjectPath . -Merge -DiscardFontResave -Apply
.EXAMPLE
    # After the merge was done by hand:
    .\Tools\Cleanup\Finish-PackMove.ps1
    .\Tools\Cleanup\Finish-PackMove.ps1 -Apply
#>
[CmdletBinding()]
param(
    # The checkout to tidy (default: the one this script lives in).
    [string]$ProjectPath,
    # Really do it. Without it: a dry run.
    [switch]$Apply,
    # Merge the branch first if it is not merged yet.
    [switch]$Merge,
    # Discard local changes to TextMesh Pro font assets (*_SDF.asset) that the branch also changes. They are Unity
    # re-saving the dynamic atlas, nothing of value; without this switch the script stops on them.
    [switch]$DiscardFontResave,
    [string]$Branch = 'claude/cleanup-3rdparty',
    [string]$ExpectedBranch = 'game/develop'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2

$Packs = @('PolygonApocalypse', 'Synty', 'SimplePoly City - Low Poly Assets', 'Kawaii_Tanks_Project (Free)', 'SCI-FI UI Pack Pro')
# Raw sources Assets/3rdParty/.gitignore keeps out of git (they are expected to land at the new place untracked-ignored).
$RawSource = '\.(psd|psb|blend|blend1|max|ma|mb|zip|7z|rar|unitypackage|mp4|mov|avi)(\.meta)?$|(^|/)Editable PSD Files\.meta$'

$log = New-Object System.Collections.Generic.List[string]
function Say([string]$text, [string]$color = 'Gray') { Write-Host $text -ForegroundColor $color; $log.Add($text) }
function Fail([string]$text) { Say "STOP: $text" 'Red'; Save-Log; exit 1 }
function Save-Log {
    if ($script:Root) {
        $dir = Join-Path $script:Root 'Logs'
        if (-not (Test-Path -LiteralPath $dir)) { [void][IO.Directory]::CreateDirectory($dir) }
        [IO.File]::WriteAllLines((Join-Path $dir 'finish-pack-move.txt'), $log)
    }
}
function Invoke-Git([string[]]$GitArgs) {
    # Native stderr under ErrorActionPreference=Stop would throw in Windows PowerShell 5.1.
    $ErrorActionPreference = 'Continue'
    $out = & git -C $script:Root @GitArgs 2>&1
    $script:GitCode = $LASTEXITCODE
    return $out | ForEach-Object { "$_" }
}

# ---------------------------------------------------------------- where and in what state
if (-not $ProjectPath) { $ProjectPath = (& git -C $PSScriptRoot rev-parse --show-toplevel) }
# git gives the long form of the path (no 8.3 names): relative paths below are cut by its length.
$top = & git -C (Resolve-Path -LiteralPath $ProjectPath).Path rev-parse --show-toplevel
if ($LASTEXITCODE -ne 0 -or -not $top) { Write-Host "STOP: $ProjectPath is not in a git checkout" -ForegroundColor Red; exit 1 }
$script:Root = $top.Replace('/', '\').TrimEnd('\')
$mode = if ($Apply) { 'APPLY' } else { 'DRY RUN (nothing is changed; add -Apply)' }
Say "Finish-PackMove: $Root  [$mode]" 'Cyan'

foreach ($need in 'Assets', 'ProjectSettings', '.git') {
    if (-not (Test-Path -LiteralPath (Join-Path $Root $need))) { Fail "$Root is not the project root (no $need)" }
}
$gitDir = Join-Path $Root '.git'
if (Test-Path -LiteralPath $gitDir -PathType Leaf) { Fail "$Root is a git worktree, not the main checkout" }

$current = ( Invoke-Git @('branch', '--show-current')) -join ''
if ($current -ne $ExpectedBranch) { Fail "the checkout is on '$current', expected '$ExpectedBranch'" }
if (Test-Path -LiteralPath (Join-Path $gitDir 'MERGE_HEAD')) { Fail 'a merge is in progress: finish or abort it first' }

# Every Unity editor on this project closed: the lock file is held exclusively while one runs.
$lock = Join-Path $Root 'Temp\UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { $fs = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $fs.Close() }
    catch { Fail 'a Unity editor has this project open (Temp\UnityLockfile is locked): close it' }
}
$rootRx = [regex]::Escape($Root)
$editors = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -match "-projectPath\s+`"?$rootRx\\?`"?(\s|$)" })
if ($editors.Count -gt 0) { Fail "Unity.exe runs on this project (PID $($editors.ProcessId -join ', ')): close it" }
Say 'ok: no Unity editor on this project' 'Green'

# ---------------------------------------------------------------- 0. the merge
$null =  Invoke-Git @('rev-parse', '--verify', '--quiet', "$Branch^{commit}")
if ($GitCode -ne 0) { Fail "branch $Branch not found" }
$null =  Invoke-Git @('merge-base', '--is-ancestor', $Branch, 'HEAD')
$merged = ($GitCode -eq 0)
if ($merged) {
    Say "ok: $Branch is merged into $current" 'Green'
    $target = 'HEAD'
}
else {
    if (-not $Merge) { Fail "$Branch is not merged into ${current}: merge it first or pass -Merge" }
    $target = $Branch
    $behind = ( Invoke-Git @('rev-list', '--count', "$Branch..HEAD")) -join ''
    if ($behind -ne '0') { Say "note: $Branch is $behind commits behind $current (the merge will join them)" 'Yellow' }

    # Local changes to files the branch also changes block the merge.
    $branchFiles = @( Invoke-Git @('diff', '--name-only', "HEAD...$Branch"))
    $dirty = @( Invoke-Git @('diff', '--name-only', 'HEAD'))
    $clash = @($dirty | Where-Object { $branchFiles -contains $_ })
    $fonts = @($clash | Where-Object { $_ -match '_SDF\.asset$' })
    $other = @($clash | Where-Object { $_ -notmatch '_SDF\.asset$' })
    if ($other.Count -gt 0) { Fail ("local changes to files the merge changes (commit or discard them):`n  " + ($other -join "`n  ")) }
    if ($fonts.Count -gt 0) {
        if (-not $DiscardFontResave) { Fail ("re-saved TMP font atlases the merge changes (pass -DiscardFontResave to drop them):`n  " + ($fonts -join "`n  ")) }
        Say "+ git checkout -- $($fonts -join ' ')   (Unity's re-save of the font atlas)"
        if ($Apply) { $null = Invoke-Git (@('checkout', '--') + $fonts); if ($GitCode -ne 0) { Fail 'git checkout of the fonts failed' } }
    }
    # Untracked files at paths the branch adds would make git refuse.
    $added = @( Invoke-Git @('diff', '--name-only', '--diff-filter=A', "HEAD...$Branch"))
    $inWay = @($added | Where-Object { Test-Path -LiteralPath (Join-Path $Root $_) })
    if ($inWay.Count -gt 0) { Fail ("untracked files where the merge adds files:`n  " + (($inWay | Select-Object -First 20) -join "`n  ")) }

    Say "+ git merge --no-ff --no-edit $Branch"
    if ($Apply) {
        $out = Invoke-Git @('merge', '--no-ff', '--no-edit', $Branch)
        if ($GitCode -ne 0) { $out | Select-Object -Last 20 | ForEach-Object { Say "  $_" }; Fail 'the merge failed: resolve it, then run this script again without -Merge' }
        Say 'ok: merged' 'Green'
        $target = 'HEAD'
        $merged = $true
    }
}

# What the new place has: files of the merged tree plus files already on disk there.
$tracked = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach ($f in ( Invoke-Git @('-c', 'core.quotepath=off', 'ls-tree', '-r', '--name-only', $target, '--', 'Assets/3rdParty'))) { [void]$tracked.Add($f) }
if ($tracked.Count -lt 1000) { Fail "Assets/3rdParty in $target has only $($tracked.Count) files: is it the right branch?" }

# ---------------------------------------------------------------- 1-2. old pack folders
$moved = 0; $kept = 0; $dropped = 0; $removedDirs = @()
foreach ($p in $Packs) {
    $old = Join-Path $Root "Assets\$p"
    $newRel = "Assets/3rdParty/$p"
    if (-not (Test-Path -LiteralPath $old)) { Say "  (no Assets/$p)"; continue }
    if (-not ($tracked | Where-Object { $_.StartsWith("$newRel/", [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1)) {
        Fail "$newRel is not in ${target}: Assets/$p left as it is"
    }
    $stillTracked = @( Invoke-Git @('ls-files', '--', "Assets/$p") | Select-Object -First 3)
    if ($merged -and $stillTracked.Count -gt 0) { Fail "git still tracks files under Assets/$p (e.g. $($stillTracked[0])): not deleting tracked files" }

    $files = @(Get-ChildItem -LiteralPath $old -Recurse -File -Force)
    $packMoved = 0; $packOther = @()
    foreach ($file in $files) {
        $rel = $file.FullName.Substring($old.Length + 1).Replace('\', '/')
        $dstRel = "$newRel/$rel"
        $dst = Join-Path $Root ($dstRel.Replace('/', '\'))
        if ($tracked.Contains($dstRel) -or (Test-Path -LiteralPath $dst)) { $dropped++; continue }
        if ($rel -notmatch $RawSource) { $packOther += $rel }
        $packMoved++
        $log.Add("  move Assets/$p/$rel -> $dstRel")
        if ($Apply) {
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dst))
            [IO.File]::Move($file.FullName, $dst)
        }
    }
    $moved += $packMoved
    Say "Assets/$p : $($files.Count) files; $packMoved move to $newRel (only the local copy has them), the rest are duplicates of the merged pack"
    if ($packOther.Count -gt 0) {
        $kept += $packOther.Count
        Say "  note: $($packOther.Count) of them are not raw sources, they will show as untracked under $newRel (decide: commit or delete):" 'Yellow'
        $packOther | Select-Object -First 10 | ForEach-Object { Say "    $_" 'Yellow' }
    }
    Say "+ delete Assets/$p and Assets/$p.meta"
    if ($Apply) {
        [IO.Directory]::Delete($old, $true)
        if (Test-Path -LiteralPath "$old.meta") { [IO.File]::Delete("$old.meta") }
    }
    $removedDirs += $old
}

# ---------------------------------------------------------------- 3. empty folders
$assets = Join-Path $Root 'Assets'
# One walk: every folder that holds a real file (not a .meta), at any depth, is kept; the rest are empty.
$full = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$all = @(Get-ChildItem -LiteralPath $assets -Recurse -Force |
    Where-Object { $_.FullName -notmatch '~(\\|$)' } |
    Where-Object { $f = $_.FullName; -not ($removedDirs | Where-Object { $f -eq $_ -or $f.StartsWith("$_\", [StringComparison]::OrdinalIgnoreCase) }) })
foreach ($item in $all) {
    if ($item.PSIsContainer -or $item.Extension -eq '.meta') { continue }
    for ($d = $item.DirectoryName; $d.Length -gt $assets.Length; $d = [IO.Path]::GetDirectoryName($d)) {
        if (-not $full.Add($d)) { break }
    }
}
$dirs = @($all | Where-Object { $_.PSIsContainer -and -not $full.Contains($_.FullName) } | Sort-Object { $_.FullName.Length } -Descending)
$empty = 0
foreach ($d in $dirs) {
    $rel = $d.FullName.Substring($Root.Length + 1).Replace('\', '/')
    $metaTracked = @( Invoke-Git @('ls-files', '--', "$rel.meta")).Count -gt 0
    $why = if ($metaTracked) { ' (its .meta is in git: a deletion to commit)' } else { '' }
    Say "+ delete empty folder $rel$why"
    $empty++
    if ($Apply) {
        if (Test-Path -LiteralPath $d.FullName) { [IO.Directory]::Delete($d.FullName, $true) }
        if (Test-Path -LiteralPath "$($d.FullName).meta") { [IO.File]::Delete("$($d.FullName).meta") }
    }
}

Say ("summary: {0} files moved to Assets/3rdParty, {1} duplicates deleted with the old folders, {2} empty folders, {3} non-source leftovers" -f $moved, $dropped, $empty, $kept) 'Cyan'

if (-not $Apply) {
    Say 'dry run done. Run again with -Apply.' 'Cyan'
    Save-Log
    exit 0
}

# ---------------------------------------------------------------- 4. checks
$problems = 0
foreach ($p in $Packs) {
    if (Test-Path -LiteralPath (Join-Path $Root "Assets\$p")) { Say "FAIL: Assets/$p is still there" 'Red'; $problems++ }
}

Say 'checking .meta GUIDs for duplicates...'
$seen = @{}
$dupes = 0
Get-ChildItem -LiteralPath $assets -Recurse -File -Force -Filter '*.meta' | ForEach-Object {
    $line = [IO.File]::ReadLines($_.FullName) | Where-Object { $_ -like 'guid:*' } | Select-Object -First 1
    if ($line) {
        $g = $line.Substring(5).Trim()
        if ($seen.ContainsKey($g)) { $dupes++; if ($dupes -le 10) { Say "FAIL: GUID $g in $($seen[$g]) and $($_.FullName)" 'Red' } }
        else { $seen[$g] = $_.FullName }
    }
}
if ($dupes -gt 0) { $problems++ } else { Say "ok: $($seen.Count) .meta GUIDs, no duplicates" 'Green' }

$bash = @("$env:ProgramFiles\Git\bin\bash.exe", "${env:ProgramFiles(x86)}\Git\bin\bash.exe") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if ($bash) {
    Say 'GUID scan (Tools/Cleanup/check-pack-refs.sh Assets/3rdParty):'
    Push-Location $Root
    $ErrorActionPreference = 'Continue'
    try { $scan = & $bash -c 'Tools/Cleanup/check-pack-refs.sh Assets/3rdParty' 2>&1 | ForEach-Object { "$_" }; $scanCode = $LASTEXITCODE }
    finally { Pop-Location; $ErrorActionPreference = 'Stop' }
    $hits = @($scan | Where-Object { $_ -like '* <- *' })
    $nonUi = @($hits | Where-Object { $_ -notlike '*<- Assets/3rdParty/Synty/InterfaceApocalypseHUD/*' })
    Say "  $($scan | Select-Object -First 1)"
    if ($nonUi.Count -gt 0) { $nonUi | ForEach-Object { Say "  FAIL: $_" 'Red' }; $problems++ }
    elseif ($hits.Count -gt 0) { Say "  $($hits.Count) UI -> Synty references: expected until claude/ui-voxel lands" 'Yellow' }
    elseif ($scanCode -ne 0) { $scan | Select-Object -Skip 1 | ForEach-Object { Say "  $_" 'Red' }; $problems++ }
    else { Say '  ok: nothing of ours points into a pack' 'Green' }
}
else { Say 'note: Git Bash not found, run Tools/Cleanup/check-pack-refs.sh by hand' 'Yellow' }

$status = @( Invoke-Git @('-c', 'core.quotepath=off', 'status', '--short'))
Say "git status: $($status.Count) entries"
$status | Select-Object -First 30 | ForEach-Object { Say "  $_" }

Say ''
Say 'Next: open the editor (it re-imports the packs from the new place, takes a while), then run' 'Cyan'
Say '      Tools > Cleanup > Check Scenes And Prefabs  (report: Logs/pack-reference-check.txt, expect 0 problems).' 'Cyan'
Save-Log
if ($problems -gt 0) { Say "$problems problem(s): see above" 'Red'; exit 1 }
Say 'done' 'Green'
