#requires -Version 7.4
param(
    [ValidateSet('Focused','Full','Applied')][string]$Suite = 'Full',
    [Parameter(Mandatory)][string]$RecordRoot
)
$ErrorActionPreference = 'Stop'
$tool = Join-Path (Split-Path $PSScriptRoot -Parent) 'scripts/WorkArtifacts.ps1'
function Assert-WorkCondition([bool]$Pass, [string]$Name) {
    if (!$Pass) { throw "Check failed: $Name" }
    Write-Host "Passed $Name"
}
function Assert-WorkRejected([scriptblock]$Run, [string]$Expected) {
    try { $null = & $Run }
    catch {
        if ($_.Exception.Message -notmatch $Expected) { throw }
        Write-Host "Blocked $Expected"
        return
    }
    throw "Expected rejection: $Expected"
}

$RecordRoot = (Get-Item -LiteralPath $RecordRoot).FullName
if ($Suite -eq 'Applied') {
    $record = Get-Content -LiteralPath (Join-Path $RecordRoot 'migration.json') -Raw | ConvertFrom-Json
    $project = Split-Path $PSScriptRoot -Parent
    Assert-WorkCondition ($record.status -eq 'checked' -and $record.projects.Count -eq 1 -and
        $record.projects[0].root -eq $project) 'only the current project selected'
    $before = Test-Path -LiteralPath (Join-Path $project 'artifacts')
    $state = & $tool Inspect -ProjectRoot $project
    Assert-WorkCondition ($state.project -eq $project -and
        $state.legacy.Count -eq $record.projects[0].remaining -and
        (Test-Path -LiteralPath (Join-Path $project 'artifacts')) -eq $before) 'read-only project inspection'
    foreach ($held in $record.held) {
        Assert-WorkCondition ($held.name -in $state.legacy) 'protected item retained'
        foreach ($processId in $held.observedPids) {
            if (Get-Process -Id $processId -ErrorAction SilentlyContinue) {
                Assert-WorkCondition (@($state.inUse | Where-Object {
                    $_.pid -eq $processId -and $_.name -eq $held.name
                }).Count -eq 1) 'running process reported'
            }
        }
    }
    $instructions = [IO.File]::ReadAllText($record.activationFile).Replace('\','/')
    foreach ($term in $tool.Replace('\','/'), 'Inspect', 'Migrate', 'artifacts/complete', 'Resolve',
             'Retire', '-DeleteRequested', '-WorkFinished', '-ReferencesClosed') {
        Assert-WorkCondition ($instructions.Contains($term)) "startup guidance includes $term"
    }
    # Examine only this test run's receipts, never walk other project roots.
    $testProject = Join-Path $RecordRoot 'Duxel.ArtifactTests'
    $pending = Join-Path ([IO.Path]::GetPathRoot($RecordRoot)) 'must_delete/Duxel.ArtifactTests'
    foreach ($reason in 'work-finished','deletion-requested') {
        $name = $record.testReceipts.$reason
        Assert-WorkCondition ($name -match '^check-[a-f0-9]{12}\.json$') 'test receipt name'
        $report = Get-Content -LiteralPath (Join-Path $RecordRoot $name) -Raw | ConvertFrom-Json
        $id = [IO.Path]::GetFileNameWithoutExtension($name)
        Assert-WorkCondition ($report.project -eq $testProject -and $report.work -ceq $id -and
            $report.from -eq (Join-Path $testProject "artifacts/complete/$id") -and
            $report.to -eq (Join-Path $pending $id) -and $report.reason -ceq $reason -and
            $report.status -eq 'pending-deletion' -and $report.before.sha256 -match '^[A-F0-9]{64}$' -and
            $report.before.sha256 -ceq $report.after.sha256 -and !(Test-Path -LiteralPath $report.from) -and
            "old-$id" -in $report.stages.legacy -and !(Test-Path -LiteralPath (Join-Path $testProject "artifacts/old-$id")) -and
            [IO.File]::ReadAllText((Join-Path $report.to "archive/files/old-$id/value.txt")) -ceq '42' -and
            [IO.File]::ReadAllText((Join-Path $report.to 'read/files/value.txt')) -ceq '42') "verified $reason"
    }
    return
}

$work = 'check-' + [guid]::NewGuid().ToString('N').Substring(0,12)
$project = Join-Path $RecordRoot 'Duxel.ArtifactTests'
[void][IO.Directory]::CreateDirectory($project)
$argsForWork = @{ ProjectRoot=$project; Work=$work }
$receiptPath = Join-Path $RecordRoot "$work.json"
$close = @{ ReferencesClosed=$true; Receipt=$receiptPath }
if ($Suite -eq 'Full') { $close.DeleteRequested=$true; $reason='deletion-requested' }
else { $close.WorkFinished=$true; $reason='work-finished' }
$verify = { param($dir) [IO.File]::ReadAllText((Join-Path $dir 'value.txt')) -eq '42' }

$first = & $tool Begin @argsForWork -Stage 'prepare'
Assert-WorkCondition (@(Get-ChildItem -LiteralPath $first -Force).Count -eq 0) 'new output is empty'
[IO.File]::WriteAllText((Join-Path $first 'value.txt'),'42')
$kept = & $tool Complete @argsForWork -Stage 'prepare' -Check $verify
Assert-WorkCondition (!(Test-Path -LiteralPath $first) -and (Test-Path -LiteralPath $kept)) 'published a verified stage'
$second = & $tool Begin @argsForWork -Stage 'read'
$resolved = & $tool Resolve @argsForWork -Stage 'prepare'
Assert-WorkCondition ($kept -ceq $resolved -and (& $verify $resolved)) 'downstream read'
$inspect = & $tool Inspect -ProjectRoot $project
Assert-WorkCondition ($work -in $inspect.activeWork -and $work -in $inspect.completeWork) 'active work sees the completed stage'
Assert-WorkRejected { & $tool Retire @argsForWork @close } 'unfinished stages'
Assert-WorkRejected { & $tool Complete @argsForWork -Stage 'read' -Check $verify } 'No generated files'
Copy-Item -LiteralPath (Join-Path $resolved 'value.txt') -Destination $second
Assert-WorkRejected { & $tool Complete @argsForWork -Stage 'read' -Check { $false } } 'verification failed'
Assert-WorkCondition ((Test-Path -LiteralPath $second) -and (Test-Path -LiteralPath $kept)) 'failed stage retained'
$null = & $tool Complete @argsForWork -Stage 'read' -Check $verify
Assert-WorkRejected { & $tool Retire @argsForWork -WorkFinished -Receipt $receiptPath } 'close references'
Assert-WorkRejected { & $tool Retire @argsForWork -DeleteRequested -Receipt $receiptPath } 'close references'
Assert-WorkRejected { & $tool Retire @argsForWork -ReferencesClosed -Receipt $receiptPath } 'one retirement reason'
Assert-WorkRejected { & $tool Retire @argsForWork -DeleteRequested -WorkFinished -ReferencesClosed -Receipt $receiptPath } 'one retirement reason'
Assert-WorkRejected { & $tool Retire @argsForWork @close -Stage prepare } 'whole work item'

$legacy = Join-Path $project "artifacts\old-$work"
[void][IO.Directory]::CreateDirectory($legacy)
Copy-Item -LiteralPath (Join-Path $kept 'value.txt') -Destination $legacy
Assert-WorkRejected { & $tool Migrate @argsForWork -Stage 'archive' -Legacy "old-$work" -Check { $false } } 'verification failed'
Assert-WorkCondition (Test-Path -LiteralPath $legacy) 'legacy path intact after failed verification'
if ($Suite -eq 'Full') {
    # Hold only the synthetic folder as the child's working directory. No file lock
    # is needed to exercise process discovery before the verification block runs.
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $PSHOME 'pwsh.exe'))
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    foreach ($arg in '-NoProfile','-NonInteractive','-WorkingDirectory',$legacy,
        '-Command','[Console]::WriteLine("ready"); [void][Console]::ReadLine()') {
        $start.ArgumentList.Add($arg)
    }
    $consumer = [Diagnostics.Process]::Start($start)
    try {
        $line = $consumer.StandardOutput.ReadLineAsync()
        if (!$line.Wait(10000) -or $line.Result -ne 'ready') { throw 'Test process failed to start.' }
        $view = & $tool Inspect -ProjectRoot $project
        Assert-WorkCondition (@($view.inUse | Where-Object {
            $_.pid -eq $consumer.Id -and $_.name -ceq "old-$work"
        }).Count -eq 1) 'active consumer visible at startup'
        Assert-WorkRejected {
            & $tool Migrate @argsForWork -Stage 'busy' -Legacy "old-$work" -Check { throw 'Reached a busy stage' }
        } 'Process \d+ uses'
    } finally {
        $consumer.StandardInput.Close()
        if (!$consumer.WaitForExit(10000)) { throw 'Test process did not exit.' }
        $consumer.Dispose()
    }
    $aliasPath = Join-Path $project "artifacts\alias-$work"
    $null = New-Item -ItemType Junction -Path $aliasPath -Target $legacy
    try {
        Assert-WorkRejected { & $tool Migrate @argsForWork -Stage 'linked' -Legacy "alias-$work/value.txt" -Check { $true } } 'Linked path'
    } finally {
        $link = Get-Item -LiteralPath $aliasPath -Force
        if ($link.FullName -cne $aliasPath -or $link.LinkType -ne 'Junction' -or $link.LinkTarget -ne $legacy) {
            throw 'Unexpected fixture junction.'
        }
        Remove-Item -LiteralPath $aliasPath
    }
    Assert-WorkCondition (& $verify $legacy) 'junction target intact'
}
$archived = & $tool Migrate @argsForWork -Stage 'archive' -Legacy "old-$work" -Check $verify
Assert-WorkCondition (!(Test-Path -LiteralPath $legacy) -and (& $verify $archived)) 'migrated through complete'

if ($Suite -eq 'Full') {
    Assert-WorkRejected { & $tool Begin @argsForWork -Stage '..\escape' } 'Invalid work'
    Assert-WorkRejected { & $tool Migrate @argsForWork -Stage 'x' -Legacy '..' -Check { $true } } 'Invalid work'
    Assert-WorkRejected { & $tool Migrate @argsForWork -Stage 'x' -Legacy 'complete' -Check { $true } } 'Reserved name'
    Assert-WorkRejected { & $tool Begin @argsForWork -Stage 'prepare' } 'Completed stage exists'
    $interrupted = & $tool Begin @argsForWork -Stage 'cancelled'
    Copy-Item -LiteralPath (Join-Path $kept 'value.txt') -Destination $interrupted
    Assert-WorkRejected { & $tool Complete @argsForWork -Stage 'cancelled' -Check { throw [OperationCanceledException]::new('cancelled') } } 'cancelled'
    Assert-WorkRejected { & $tool Resolve @argsForWork -Stage 'cancelled' } 'Missing verified stage'
    Assert-WorkRejected { & $tool Retire @argsForWork @close } 'unfinished stages'
    Assert-WorkRejected { & $tool Complete @argsForWork -Stage 'cancelled' -Check {
        param($dir) [IO.File]::WriteAllText((Join-Path $dir 'value.txt'),'43'); $true
    }} 'changed during verification'
    [IO.File]::WriteAllText((Join-Path $interrupted 'value.txt'),'42')
    Assert-WorkRejected { & $tool Complete @argsForWork -Stage 'cancelled' -Check {
        & (Join-Path $PSHOME 'pwsh.exe') -NoProfile -NonInteractive -Command 'exit 3'
        $true
    }} 'verification failed|exit code'
    $ownerPath = Join-Path (Split-Path $interrupted -Parent) 'started.json'
    $savedOwner = [IO.File]::ReadAllText($ownerPath)
    [IO.File]::WriteAllText($ownerPath, $savedOwner.Replace($work, 'other-work'))
    Assert-WorkRejected { & $tool Complete @argsForWork -Stage 'cancelled' -Check $verify } 'Wrong stage owner'
    [IO.File]::WriteAllText($ownerPath, $savedOwner)
    $null = & $tool Complete @argsForWork -Stage 'cancelled' -Check $verify
    $file = Join-Path $kept 'value.txt'
    [IO.File]::WriteAllText($file,'00')
    Assert-WorkRejected { & $tool Retire @argsForWork @close } 'Changed stage'
    Assert-WorkRejected { & $tool Resolve @argsForWork -Stage 'prepare' } 'Changed stage'
    [IO.File]::WriteAllText($file,'42')
    $reader = [IO.File]::Open($file,'Open','Read','Read')
    try {
        Assert-WorkCondition ((& $tool Resolve @argsForWork -Stage 'prepare') -ceq $kept) 'parallel read'
        Assert-WorkRejected { & $tool Retire @argsForWork @close } 'Open|access|사용'
    } finally { $reader.Dispose() }
    $legacyFile = Join-Path $project "artifacts\mixed-$work\render.txt"
    [void][IO.Directory]::CreateDirectory((Split-Path $legacyFile -Parent))
    $sourceFile = Join-Path (Split-Path $legacyFile -Parent) 'source.txt'
    [IO.File]::WriteAllText($sourceFile,'unrelated')
    [IO.File]::WriteAllText($legacyFile,'one file')
    $movedFile = & $tool Migrate @argsForWork -Stage 'file' -Legacy "mixed-$work/render.txt" -Check {
        param($p) [IO.File]::ReadAllText($p) -ceq 'one file'
    }
    Assert-WorkCondition ([IO.File]::ReadAllText($movedFile) -ceq 'one file') 'single legacy file'
    Assert-WorkCondition ([IO.File]::ReadAllText($sourceFile) -ceq 'unrelated') 'sibling preserved'
    Assert-WorkRejected { & $tool Migrate @argsForWork -Stage 'escape' -Legacy "mixed-$work/../complete" -Check { $true } } 'Invalid work'
    $markerPath = Join-Path (Split-Path $sourceFile -Parent) '.git'
    $marker = [IO.FileStream]::new($markerPath, 'CreateNew','Write','None', 4096, [IO.FileOptions]::DeleteOnClose)
    try {
        Assert-WorkRejected { & $tool Migrate @argsForWork -Stage 'inside' -Legacy "mixed-$work/source.txt" -Check { $true } } 'Nested repository'
    } finally { $marker.Dispose() }
    # The sibling is test data. Keep it with the other test records.
    $null = & $tool Migrate @argsForWork -Stage 'sibling' -Legacy "mixed-$work" -Check {
        param($p) [IO.File]::ReadAllText((Join-Path $p 'source.txt')) -ceq 'unrelated'
    }
    Assert-WorkRejected { & $tool Retire @argsForWork -WorkFinished -ReferencesClosed -Receipt (Join-Path $kept 'receipt.json') } 'outside artifacts'
}

$pending = & $tool Retire @argsForWork @close
$receipt = Get-Content -LiteralPath $receiptPath -Raw | ConvertFrom-Json
Assert-WorkCondition ($receipt.reason -ceq $reason -and $receipt.before.sha256 -ceq $receipt.after.sha256 -and $receipt.to -ceq $pending -and
    $receipt.status -eq 'pending-deletion' -and !(Test-Path -LiteralPath $kept) -and
    (Test-Path -LiteralPath (Join-Path $pending 'prepare/files/value.txt'))) "retired after references closed ($reason)"
Assert-WorkRejected { & $tool Retire @argsForWork @close } 'already retired'
Assert-WorkRejected { & $tool Begin @argsForWork -Stage 'prepare' } 'already retired'
