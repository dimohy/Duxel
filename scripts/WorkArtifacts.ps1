#requires -Version 7.4
<#
.SYNOPSIS
Keep a verified stage available to later stages, then retire the whole work item.
.DESCRIPTION
Inspect never moves files. It flags top-level entries referenced by visible
process paths. A missing match is not proof that references have closed.
Begin returns an empty output directory. Complete and
Migrate require a check that returns the single Boolean $true. Resolve checks
the stored digest and returns the completed output path. Retire moves one
whole work item after completion or a deletion request, once all references
have been closed. It never deletes files.
.EXAMPLE
$paths = @{ ProjectRoot=$PWD.Path; Work='gallery-20261217' }
$out = & $tool Begin @paths -Stage layout
# Run the producer in $out, check its exit code, close its files, then check the output.
$ready = & $tool Complete @paths -Stage layout -Check {
    param($p) (Get-Content -Raw -LiteralPath (Join-Path $p 'result.json') | ConvertFrom-Json).passed -eq $true
}
$inputForNextStage = & $tool Resolve @paths -Stage layout
.EXAMPLE
# Review only the selected legacy path. Its original parent may still be in use.
& $tool Inspect -ProjectRoot $PWD.Path
& $tool Migrate @paths -Stage old -Legacy 'old-run/images' -Check $verifyOldImages
# After the last consumer finishes, select one reason for retiring the work.
& $tool Retire @paths -WorkFinished -ReferencesClosed -Receipt $privateResultJson
# For an explicit deletion request use -DeleteRequested in place of -WorkFinished.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position=0)]
    [ValidateSet('Inspect','Begin','Complete','Resolve','Migrate','Retire')]
    [string]$Action,
    [string]$ProjectRoot = (Get-Location).ProviderPath,
    [string]$Work,
    [string]$Stage,
    [string]$Legacy,
    [scriptblock]$Check,
    [switch]$WorkFinished,
    [switch]$DeleteRequested,
    [switch]$ReferencesClosed,
    [string]$Receipt
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-ArtifactName([string]$Name) {
    if (!$Name -or $Name.Length -gt 120 -or $Name -notmatch '^[\p{L}\p{N}_][\p{L}\p{N}_. -]*$' -or
        $Name.EndsWith('.') -or $Name.EndsWith(' ') -or $Name -match '^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)') {
        throw 'Invalid work, stage or legacy item name.'
    }
}

function Get-LegacyRelativePath([string]$Name) {
    if (!$Name) { throw 'Specify a reviewed legacy item.' }
    $parts = $Name.Replace('/','\').Split('\')
    foreach ($component in $parts) { Assert-ArtifactName $component }
    if ($parts[0] -in 'active','complete') { throw 'Reserved name for a managed tree.' }
    return $parts -join '\'
}

# Check every ancestor, including the project and any existing destination.
function Assert-ArtifactPath([string]$Path) {
    $cursor = [IO.Path]::GetFullPath($Path)
    while ($cursor) {
        if ((Test-Path -LiteralPath $cursor) -and
            ((Get-Item -LiteralPath $cursor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Linked path: $cursor"
        }
        $cursor = [IO.Path]::GetDirectoryName($cursor)
    }
}

# Use the same process check for read-only startup inspection and move preflight.
# Match the parent first so inspecting a large legacy tree needs one CIM query.
function Get-ArtifactUse([string]$Path, [string[]]$Children) {
    $prefix = $Path.Replace('\','/').TrimEnd('/')
    $end = '(?:/|$|[\s"''])'
    $needle = [regex]::Escape($prefix) + $end
    foreach ($process in Get-CimInstance -ClassName Win32_Process -Property ProcessId,ExecutablePath,CommandLine) {
        if ($process.ProcessId -eq $PID) { continue }
        $paths = @($process.ExecutablePath, $process.CommandLine) -replace '\\','/'
        if (!($paths -match $needle)) { continue }
        if (!$Children) {
            [pscustomobject]@{ name=[IO.Path]::GetFileName($Path); pid=$process.ProcessId }
            continue
        }
        foreach ($child in $Children) {
            $candidate = "$prefix/$child"
            foreach ($value in $paths) {
                if ($value -and $value.Contains($candidate,[StringComparison]::OrdinalIgnoreCase) -and
                    $value -match ([regex]::Escape($candidate) + $end)) {
                    [pscustomobject]@{ name=$child; pid=$process.ProcessId }
                    break
                }
            }
        }
    }
}

function Assert-ArtifactIdle([string]$Path) {
    $busy = Get-ArtifactUse $Path | Select-Object -First 1
    if ($busy) { throw "Process $($busy.pid) uses $Path" }
}

function Assert-ArtifactUntracked([string]$Path) {
    $parent = [IO.Path]::GetDirectoryName($Path)
    while ($parent -and $parent -ne $project) {
        if (Test-Path -LiteralPath (Join-Path $parent '.git')) { throw "Nested repository: $parent" }
        $parent = [IO.Path]::GetDirectoryName($parent)
    }
    if (!$parent) { throw 'Source outside project.' }
    $cursor = $project
    while ($cursor -and !(Test-Path -LiteralPath (Join-Path $cursor '.git'))) {
        $cursor = [IO.Path]::GetDirectoryName($cursor)
    }
    if (!$cursor) { return }
    $relative = [IO.Path]::GetRelativePath($project,$Path).Replace('\','/')
    $tracked = @(git --no-optional-locks --literal-pathspecs -C $project ls-files -- $relative)
    if ($LASTEXITCODE -ne 0 -or $tracked.Count) { throw "Git check failed or tracked content: $relative" }
}

# Hash paths, empty directories and file contents. Do not follow directory links.
function Get-StageSnapshot([string]$Path, [switch]$AllowReaders) {
    Assert-ArtifactPath $Path
    $queue = [Collections.Generic.Stack[IO.FileSystemInfo]]::new()
    $queue.Push((Get-Item -LiteralPath $Path -Force))
    $lines = [Collections.Generic.List[string]]::new()
    $share = if ($AllowReaders) { [IO.FileShare]::Read } else { [IO.FileShare]::None }
    [long]$bytes = 0
    $count = $longest = 0
    while ($queue.Count) {
        $entry = $queue.Pop()
        if (($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $entry.Name -eq '.git') {
            throw "Nested repository or link: $($entry.FullName)"
        }
        $relative = $entry.FullName.Substring($Path.Length)
        $longest = [Math]::Max($longest,$relative.Length)
        if ($entry -is [IO.DirectoryInfo]) {
            $lines.Add("D $relative")
            foreach ($child in $entry.EnumerateFileSystemInfos()) { $queue.Push($child) }
            continue
        }
        $file = [IO.File]::Open($entry.FullName,'Open','Read',$share)
        try {
            $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($file))
            $lines.Add("F $hash $($file.Length) $relative")
            $bytes += $file.Length
            $count++
        } finally { $file.Dispose() }
    }
    if (!$count) { throw 'No generated files.' }
    $lines.Sort([StringComparer]::Ordinal)
    $digest = [Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes(($lines -join [char]10)))
    [pscustomobject]@{ files=$count; bytes=$bytes; longest=$longest; sha256=[Convert]::ToHexString($digest) }
}

function Write-StageRecord([string]$Path, $Record) {
    Assert-ArtifactPath $Path
    $json = $Record | ConvertTo-Json -Depth 8
    $stream = [IO.File]::Open($Path,'CreateNew','Write','None')
    try { $stream.Write([Text.Encoding]::UTF8.GetBytes($json)) } finally { $stream.Dispose() }
    if ([IO.File]::ReadAllText($Path) -cne $json) { throw "Unreadable receipt: $Path" }
}

function Get-ManagedWork([string]$Container) {
    $path = Join-Path $outputs $Container
    Assert-ArtifactPath $path
    if (Test-Path -LiteralPath $path -PathType Container) {
        foreach ($entry in Get-ChildItem -LiteralPath $path -Directory -Force) {
            if (!($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -and
                ($entry.EnumerateFileSystemInfos() | Select-Object -First 1)) { $entry.Name }
        }
    }
}

function Move-StageItem([string]$From, [string]$To) {
    Assert-ArtifactPath $From
    Assert-ArtifactPath $To
    if (![IO.Path]::GetFullPath($From).StartsWith($outputs + '\',[StringComparison]::OrdinalIgnoreCase) -or
        !([IO.Path]::GetFullPath($To).StartsWith($outputs + '\',[StringComparison]::OrdinalIgnoreCase) -or
          ($Action -eq 'Retire' -and $From -ceq $completed -and $To -ceq $destination)) -or
        (Test-Path -LiteralPath $To)) { throw "Unsafe destination or name in use: $To" }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($To))
    # Same-volume rename without the "move inside an existing directory" fallback.
    if ([IO.Directory]::Exists($From)) { [IO.Directory]::Move($From,$To) }
    else { [IO.File]::Move($From,$To) }
    if ((Test-Path -LiteralPath $From) -or !(Test-Path -LiteralPath $To)) { throw 'Incomplete move.' }
}

function Read-Stage([string]$Directory, [switch]$ForRetirement) {
    $name = [IO.Path]::GetFileName($Directory)
    Assert-ArtifactName $name
    $manifest = Join-Path $Directory 'stage.json'
    Assert-ArtifactPath $manifest
    if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { throw "Missing verified stage: $name" }
    $record = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    if ($record.schema -ne 1 -or $record.project -cne $project -or $record.work -cne $Work -or
        $record.stage -cne $name -or $record.status -cne 'verified') { throw "Not a verified stage: $name" }
    $payload = Join-Path $Directory 'files'
    if ($record.legacy) {
        $original = Get-LegacyRelativePath $record.legacy
        Assert-ArtifactPath $payload
        if (@(Get-ChildItem -LiteralPath $payload -Force).Count -ne 1) { throw 'Unexpected imported files.' }
        $payload = Join-Path $payload ([IO.Path]::GetFileName($original))
    }
    $expectedCount = if ($record.legacy) { 2 } else { 3 }
    if (@(Get-ChildItem -LiteralPath $Directory -Force).Count -ne $expectedCount) { throw 'Unexpected stage entries.' }
    if (!$record.legacy) { Assert-StageOwner $Directory $name }
    $actual = Get-StageSnapshot $payload -AllowReaders:(!$ForRetirement)
    if ($actual.sha256 -cne $record.snapshot.sha256 -or $actual.files -ne $record.snapshot.files -or
        $actual.bytes -ne $record.snapshot.bytes) { throw "Changed stage: $name" }
    [pscustomobject]@{ path=$payload; record=$record }
}

function Assert-StageOwner([string]$Directory, [string]$Name) {
    $ownerFile = Join-Path $Directory 'started.json'
    Assert-ArtifactPath $ownerFile
    if (!(Test-Path -LiteralPath $ownerFile -PathType Leaf)) { throw 'Missing stage owner.' }
    $ownerRecord = Get-Content -LiteralPath $ownerFile -Raw | ConvertFrom-Json
    if ($ownerRecord.project -cne $project -or $ownerRecord.work -cne $Work -or $ownerRecord.stage -cne $Name) {
        throw 'Wrong stage owner.'
    }
}

function Test-StageOutput([string]$Path) {
    if (!$Check) { throw 'Supply a verification script block.' }
    Assert-ArtifactPath $Path
    Assert-ArtifactUntracked $Path
    Assert-ArtifactIdle $Path
    $before = Get-StageSnapshot $Path
    $previousExit = Get-Variable LASTEXITCODE -Scope Global -ValueOnly -ErrorAction SilentlyContinue
    try {
        $global:LASTEXITCODE = 0
        $result = @(& $Check $Path)
        $exitCode = $global:LASTEXITCODE
    } catch [System.Management.Automation.NativeCommandExitException] {
        # Strict callers throw before LASTEXITCODE can be inspected. The stage
        # must fail the same way on every locale and keep the native error.
        throw [InvalidOperationException]::new("Stage verification failed (exit code $($_.Exception.ExitCode)).", $_.Exception)
    } finally { $global:LASTEXITCODE = $previousExit }
    if ($exitCode -ne 0 -or $result.Count -ne 1 -or $result[0] -isnot [bool] -or !$result[0]) {
        throw 'Stage verification failed.'
    }
    Assert-ArtifactPath $Path
    Assert-ArtifactUntracked $Path
    Assert-ArtifactIdle $Path
    if ((Get-StageSnapshot $Path).sha256 -cne $before.sha256) { throw 'Inputs changed during verification.' }
    return $before
}

if (!$IsWindows) { throw 'Use PowerShell on the project Windows drive.' }
if ($Action -eq 'Retire') {
    if ($PSBoundParameters.ContainsKey('Stage') -or $PSBoundParameters.ContainsKey('Legacy') -or
        $PSBoundParameters.ContainsKey('Check')) { throw 'Retire acts on a whole work item only.' }
    if (($WorkFinished -eq $DeleteRequested) -or !$ReferencesClosed -or !$Receipt) {
        throw 'Choose one retirement reason, close references and supply a receipt path.'
    }
} elseif ($WorkFinished -or $DeleteRequested -or $ReferencesClosed -or $Receipt) {
    throw 'Retirement options require Retire.'
}
$project = (Get-Item -LiteralPath $ProjectRoot -Force).FullName.TrimEnd('\')
if ($project -notmatch '^[a-z]:\\.' -or $project -match '\\(artifacts|must_delete)(\\|$)' -or
    ![IO.Directory]::Exists($project)) { throw 'Expected a project directory on a local drive.' }
$outputs = Join-Path $project 'artifacts'
Assert-ArtifactPath $outputs
if (Test-Path -LiteralPath $outputs -PathType Leaf) { throw 'Expected an artifacts directory.' }
$projectName = [IO.Path]::GetFileName($project)
$holding = Join-Path ([IO.Path]::GetPathRoot($project)) 'must_delete'
if ($Action -eq 'Inspect') {
    $entries = @(if (Test-Path -LiteralPath $outputs) { Get-ChildItem -LiteralPath $outputs -Force })
    [pscustomobject]@{
        project=$project
        legacy=@($entries | Where-Object Name -NotIn 'active','complete' | Select-Object -ExpandProperty Name)
        linked=@($entries | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint } | Select-Object -ExpandProperty Name)
        inUse=@(if ($entries.Count) { Get-ArtifactUse $outputs $entries.Name })
        active=(Join-Path $outputs 'active')
        complete=(Join-Path $outputs 'complete')
        activeWork=@(Get-ManagedWork 'active')
        completeWork=@(Get-ManagedWork 'complete')
    }
    return
}
Assert-ArtifactName $Work
$active = Join-Path $outputs "active\$Work"
$completed = Join-Path $outputs "complete\$Work"
$destination = Join-Path $holding "$projectName\$Work"
foreach ($p in $active,$completed,$destination) { Assert-ArtifactPath $p }
$key = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($project.ToUpperInvariant())))
$mutex = [Threading.Mutex]::new($false,"Local\WorkArtifacts-$key")
$owned = $false
try {
    $owned = $mutex.WaitOne(0)
    if (!$owned) { throw 'Another stage transition is active.' }
    if ($Action -ne 'Resolve' -and (Test-Path -LiteralPath $destination)) { throw "Work already retired or occupied: $destination" }
    if ($Action -eq 'Retire') {
        if ((Test-Path -LiteralPath $active) -and @(Get-ChildItem -LiteralPath $active -Force).Count) {
            throw 'Work still has unfinished stages.'
        }
        $proof = [IO.Path]::GetFullPath($Receipt,$PWD.ProviderPath)
        Assert-ArtifactPath $proof
        if ($proof -match '\\(artifacts|must_delete|\.git)\\|[. ]\\' -or $proof.Substring(2).Contains(':') -or
            [IO.Path]::GetExtension($proof) -ne '.json' -or
            [IO.Path]::GetPathRoot($proof) -ne [IO.Path]::GetPathRoot($project) -or (Test-Path -LiteralPath $proof)) {
            throw 'Supply a new JSON receipt outside artifacts and must_delete.'
        }
        Assert-ArtifactUntracked $completed
        Assert-ArtifactIdle $completed
        $stages = @(foreach ($dir in Get-ChildItem -LiteralPath $completed -Force) {
            if (!$dir.PSIsContainer) { throw 'Unmanaged file in completed work.' }
            (Read-Stage $dir.FullName -ForRetirement).record
        })
        if (!$stages.Count) { throw 'No completed stages.' }
        $original = Get-StageSnapshot $completed
        if ($destination.Length + $original.longest -gt 240) { throw 'Shorten the destination before retiring.' }
        $reason = if ($DeleteRequested) { 'deletion-requested' } else { 'work-finished' }
        $record = [ordered]@{ schema=1; project=$project; work=$Work; from=$completed; to=$destination
            reason=$reason; stages=$stages; before=$original; startedUtc=[DateTime]::UtcNow; status='planned' }
        Write-StageRecord "$proof.plan" $record
        Move-StageItem $completed $destination
        $record.after = Get-StageSnapshot $destination
        if ($record.after.sha256 -cne $original.sha256) { throw 'Retired files changed.' }
        $record.status = 'pending-deletion'
        $record.verifiedUtc = [DateTime]::UtcNow
        Write-StageRecord $proof $record
        return $destination
    }
    Assert-ArtifactName $Stage
    $working = Join-Path $active $Stage
    $done = Join-Path $completed $Stage
    $files = Join-Path $working 'files'
    Assert-ArtifactPath $files
    Assert-ArtifactPath $done
    if ($Action -eq 'Resolve') { return (Read-Stage $done).path }
    if (Test-Path -LiteralPath $done) { throw "Completed stage exists: $Stage" }
    if ($Action -eq 'Begin') {
        if (Test-Path -LiteralPath $working) { throw 'Stage already started.' }
        [void][IO.Directory]::CreateDirectory($files)
        Write-StageRecord (Join-Path $working 'started.json') ([ordered]@{
            project=$project; work=$Work; stage=$Stage; startedUtc=[DateTime]::UtcNow
        })
        return $files
    }
    if ($Action -eq 'Migrate') {
        $Legacy = Get-LegacyRelativePath $Legacy
        if (Test-Path -LiteralPath $working) { throw 'Stage already started.' }
        $old = Join-Path $outputs $Legacy
        $snapshot = Test-StageOutput $old
        Move-StageItem $old (Join-Path $files ([IO.Path]::GetFileName($Legacy)))
    } else {
        if ($Legacy -or !(Test-Path -LiteralPath $files -PathType Container) -or
            @(Get-ChildItem -LiteralPath $working -Force).Count -ne 2) { throw 'Begin the stage before completing it.' }
        Assert-StageOwner $working $Stage
        $snapshot = Test-StageOutput $files
    }
    $receiptData = [ordered]@{ schema=1; project=$project; work=$Work; stage=$Stage; legacy=$Legacy
        status='verified'; verifiedUtc=[DateTime]::UtcNow; snapshot=$snapshot }
    Write-StageRecord (Join-Path $working 'stage.json') $receiptData
    Move-StageItem $working $done
    (Read-Stage $done).path
} finally {
    if ($owned) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
