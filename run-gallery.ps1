[CmdletBinding(DefaultParameterSetName = 'Gallery')]
param(
    [Parameter(ParameterSetName = 'FullVerification')]
    [switch]$Verify,
    [Parameter(ParameterSetName = 'LiveHolidayVerification')]
    [switch]$VerifyLiveHolidays,
    [string]$VerificationOutput,
    [string]$SourceRoot,
    [ValidateSet('net8.0-windows', 'net9.0-windows', 'net10.0-windows', 'net11.0-windows')]
    [string]$TargetFramework = 'net11.0-windows',
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$verificationMode = if ($VerifyLiveHolidays) { '--verify-live-holidays' } elseif ($Verify) { '--verify' }
if ($VerificationOutput -and -not $verificationMode) { throw 'VerificationOutput requires Verify or VerifyLiveHolidays.' }
if ($VerificationOutput) {
    $VerificationOutput = [IO.Path]::GetFullPath($VerificationOutput)
    if (Test-Path -LiteralPath $VerificationOutput) { throw 'Use a fresh verification output directory.' }
}
function Find-LatestGallerySource {
    param([string]$LauncherRoot)

    $launcherDrive = [IO.Path]::GetPathRoot($LauncherRoot)
    $galleryInputs = @('samples/Duxel.Gallery', 'samples/Duxel.Scenes', 'src', 'Directory.Build.props', 'Directory.Build.targets', 'global.json')
    $worktrees = & git -C $LauncherRoot worktree list --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'Cannot list the Duxel worktrees.' }
    $candidates = foreach ($line in $worktrees) {
        if ($line.StartsWith('worktree ')) {
            $root = [IO.Path]::GetFullPath($line.Substring(9))
        }
        if (!$line.StartsWith('branch refs/heads/') -or [IO.Path]::GetPathRoot($root) -ne $launcherDrive -or
            !(Test-Path -LiteralPath (Join-Path $root 'samples/Duxel.Gallery/Duxel.Gallery.csproj') -PathType Leaf)) { continue }

        $stamp = & git -C $root log -1 --format=%ct HEAD -- @galleryInputs
        if ($LASTEXITCODE -ne 0 -or !$stamp) { throw "Cannot determine the latest Gallery commit in $root" }
        $updated = [DateTimeOffset]::FromUnixTimeSeconds([long]$stamp).UtcDateTime
        $changed = & git -C $root -c core.quotePath=false -c core.safecrlf=false diff --name-only --no-renames HEAD -- @galleryInputs
        if ($LASTEXITCODE -ne 0) { throw "Cannot check local Gallery changes in $root" }
        $untracked = & git -C $root -c core.quotePath=false ls-files --others --exclude-standard -- @galleryInputs
        if ($LASTEXITCODE -ne 0) { throw "Cannot check new Gallery sources in $root" }
        foreach ($file in @($changed | Where-Object { $_ }) + @($untracked | Where-Object { $_ })) {
            $item = Get-Item -LiteralPath (Join-Path $root $file) -ErrorAction SilentlyContinue
            if ($item -and $item.LastWriteTimeUtc -gt $updated) { $updated = $item.LastWriteTimeUtc }
        }
        [pscustomobject]@{ Root = $root; Updated = $updated; Current = ($root -eq $LauncherRoot) }
    }
    $latest = $candidates | Sort-Object Updated, Current -Descending | Select-Object -First 1
    if (!$latest) { throw 'No active Gallery worktree found on the launcher drive. Specify -SourceRoot.' }
    $latest.Root
}

if (!$PSBoundParameters.ContainsKey('SourceRoot')) {
    $SourceRoot = Find-LatestGallerySource $PSScriptRoot
}
if ([string]::IsNullOrWhiteSpace($SourceRoot)) { throw 'Gallery source path is empty.' }
$source = (Resolve-Path -LiteralPath ([IO.Path]::GetFullPath($SourceRoot, $PSScriptRoot))).ProviderPath
if ([IO.Path]::GetPathRoot($source) -ne [IO.Path]::GetPathRoot($PSScriptRoot)) {
    throw "Gallery source must use the launcher drive: $source"
}
$project = Join-Path $source 'samples/Duxel.Gallery/Duxel.Gallery.csproj'
$buildScript = Join-Path $source 'scripts/InvokeGalleryBuild.ps1'
foreach ($requiredPath in @($project, $buildScript)) {
    if (!(Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        throw "Gallery source is missing $requiredPath"
    }
}
Write-Host "Gallery source : $source"
$revision = & git -C $source rev-parse --short HEAD
if ($LASTEXITCODE -ne 0) { throw "Cannot identify the Gallery source revision in $source" }
Write-Host "Gallery source commit : $revision"
$cacheRoot = Join-Path $source 'artifacts/gallery-launcher'
$artifacts = Join-Path $cacheRoot 'source-build'
$buildOutput = Join-Path $artifacts "gallery/$TargetFramework"
$buildArgs = @(
    'build', $project, '--configuration', 'Release', '--framework', $TargetFramework, '--output', $buildOutput,
    '-p:UseArtifactsOutput=true',
    "-p:ArtifactsPath=$artifacts", '-m:1', '-nr:false', '-warnaserror', '-v:minimal'
)
if ($NoRestore) { $buildArgs += '--no-restore' }
$runId = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$runs = Join-Path $cacheRoot 'runs'
New-Item -ItemType Directory -Path $runs -Force | Out-Null
$runtime = Join-Path $runs $runId
$executable = Join-Path $runtime 'Duxel.Gallery.exe'
$logs = Join-Path $cacheRoot ('logs/' + $runId)
New-Item -ItemType Directory -Path $logs | Out-Null
$stdoutPath = Join-Path $logs 'stdout.log'
$stderrPath = Join-Path $logs 'stderr.log'
$start = [Diagnostics.ProcessStartInfo]::new()
$start.FileName = $executable
$start.WorkingDirectory = $source
$start.UseShellExecute = $false
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.WindowStyle = if ($verificationMode) { [Diagnostics.ProcessWindowStyle]::Hidden } else { [Diagnostics.ProcessWindowStyle]::Normal }
$start.CreateNoWindow = [bool]$verificationMode
if ($verificationMode) {
    if (-not $VerificationOutput) { $VerificationOutput = Join-Path $logs 'verification' }
    $VerificationOutput = [IO.Path]::GetFullPath($VerificationOutput)
    if (Test-Path -LiteralPath $VerificationOutput) { throw 'Use a fresh verification output directory.' }
    $start.ArgumentList.Add($verificationMode)
    $start.ArgumentList.Add($VerificationOutput)
}
# Each live window needs its own DLLs so another build can replace its output.
$runtimeDirectory = New-Item -ItemType Directory -Path $runtime
$stdout = $null
$stderr = $null
$process = [Diagnostics.Process]::new()
$started = $false
try {
    $buildKey = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($artifacts.ToUpperInvariant())))
    $buildMutex = [Threading.Mutex]::new($false, "Local\DuxelGalleryBuild-$buildKey")
    $ownsBuildMutex = $false
    try {
        try { $ownsBuildMutex = $buildMutex.WaitOne() }
        catch [Threading.AbandonedMutexException] { $ownsBuildMutex = $true }
        & $buildScript -Arguments $buildArgs -WorkingDirectory $source
        Get-ChildItem -LiteralPath $buildOutput -Force | Copy-Item -Destination $runtime -Recurse
    }
    finally {
        if ($ownsBuildMutex) { $buildMutex.ReleaseMutex() }
        $buildMutex.Dispose()
    }
    $stdout = [IO.File]::Open($stdoutPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::Read)
    $stderr = [IO.File]::Open($stderrPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::Read)
    $process.StartInfo = $start
    $started = $process.Start()
    if (-not $started) { throw 'Duxel Gallery process did not start.' }
    Write-Host "Gallery runtime : $runtime"
    Write-Host "Gallery logs : $logs"
    $stdoutCopy = $process.StandardOutput.BaseStream.CopyToAsync($stdout)
    $stderrCopy = $process.StandardError.BaseStream.CopyToAsync($stderr)
    $process.WaitForExit()
    $null = $stdoutCopy.GetAwaiter().GetResult()
    $null = $stderrCopy.GetAwaiter().GetResult()
    $exitCode = $process.ExitCode
}
finally {
    if ($stdout) { $stdout.Dispose() }
    if ($stderr) { $stderr.Dispose() }
    $canRemoveRuntime = -not $started -or $process.HasExited
    $process.Dispose()
    if ($canRemoveRuntime -and $runtimeDirectory.Parent.FullName -eq [IO.Path]::GetFullPath($runs)) {
        Remove-Item -LiteralPath $runtimeDirectory.FullName -Recurse -Force
    }
}
if ($exitCode -ne 0) {
    $errorDetails = (Get-Content -LiteralPath $stderrPath -Tail 20 -Encoding utf8) -join [Environment]::NewLine
    throw "Duxel Gallery exited with code : $exitCode`nError log : $stderrPath`n$errorDetails"
}
if ($verificationMode) { Write-Host "Gallery verification : $VerificationOutput" }

