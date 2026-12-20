[CmdletBinding(DefaultParameterSetName = 'Gallery')]
param(
    [Parameter(ParameterSetName = 'FullVerification')]
    [switch]$Verify,
    [Parameter(ParameterSetName = 'LiveHolidayVerification')]
    [switch]$VerifyLiveHolidays,
    [Parameter(Mandatory, ParameterSetName = 'PageVerification')]
    [ValidateNotNullOrEmpty()]
    [string[]]$VerifyPages,
    [string]$VerificationOutput,
    [string]$SourceRoot,
    [string]$BuildId,
    [ValidateSet('net8.0-windows', 'net9.0-windows', 'net10.0-windows', 'net11.0-windows')]
    [string]$TargetFramework = 'net11.0-windows',
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$verificationMode = if ($VerifyLiveHolidays) { '--verify-live-holidays' } elseif ($Verify) { '--verify' } elseif ($VerifyPages) { '--verify-pages' }
if ($VerificationOutput -and -not $verificationMode) { throw 'VerificationOutput requires Verify, VerifyLiveHolidays or VerifyPages.' }
if ($VerificationOutput) {
    $VerificationOutput = [IO.Path]::GetFullPath($VerificationOutput)
    if (Test-Path -LiteralPath $VerificationOutput) { throw 'Use a fresh verification output directory.' }
}
. (Join-Path $PSScriptRoot 'scripts/ResolveGallerySource.ps1')
. (Join-Path $PSScriptRoot 'scripts/GalleryBuildCache.ps1')
$sourceOptions = @{ LauncherRoot = $PSScriptRoot }
if ($PSBoundParameters.ContainsKey('SourceRoot')) { $sourceOptions.SourceRoot = $SourceRoot }
$selection = Resolve-GallerySource @sourceOptions
$source = $selection.Path
Write-Verbose "Gallery source: $source"
$project = Join-Path $source 'samples/Duxel.Gallery/Duxel.Gallery.csproj'
$buildScript = Join-Path $source 'scripts/InvokeGalleryBuild.ps1'
foreach ($requiredPath in @($project, $buildScript)) {
    if (!(Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        throw "Gallery source is missing $requiredPath"
    }
}
$cacheRoot = Get-GalleryCacheRoot -Source $source -BuildId $BuildId
$artifacts = Join-Path $cacheRoot 'source-build'
if ($verificationMode -or $env:DUXEL_SAMPLE_AUTO_EXIT_SECONDS) { $artifacts = Join-Path $cacheRoot 'verification-build' }
$buildOutput = Join-Path $artifacts "gallery/$TargetFramework"
$buildArgs = @(
    'build', $project, '--configuration', 'Release', '--framework', $TargetFramework, '--no-incremental',
    '-p:UseArtifactsOutput=true',
    "-p:ArtifactsPath=$artifacts", '-m:1', '-nr:false', '-warnaserror', '-tl:off', '-v:minimal'
)
if ($verificationMode) { $buildArgs += '-p:DuxelGalleryVerification=true' }
if ($env:DUXEL_SAMPLE_AUTO_EXIT_SECONDS) { $buildArgs += '-p:DuxelSampleVerification=true' }
if ($NoRestore) { $buildArgs += '--no-restore' }
$dotnet = (Get-Command dotnet -CommandType Application).Source
Push-Location -LiteralPath $source
try {
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0) { throw "Cannot determine the .NET SDK in $source" }
}
finally { Pop-Location }
$buildEnvironment = @(Get-ChildItem Env: | Where-Object { $_.Name -match '^(DUXEL[A-Z]|DOTNET|MSBUILD|NUGET|RESTORE)' } |
    Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" })
$buildSettings = @($dotnet, $sdk) + $buildArgs + $buildEnvironment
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
    foreach ($page in $VerifyPages) { $start.ArgumentList.Add($page) }
}
# Each live window needs its own DLLs so another build can replace its output.
$runtimeDirectory = New-Item -ItemType Directory -Path $runtime
$stdout = $null
$stderr = $null
$process = [Diagnostics.Process]::new()
$started = $false
try {
    Copy-GalleryCachedBuild -MutexPath $artifacts -Output $buildOutput -Executable 'Duxel.Gallery.exe' -DisplayName "Gallery $($selection.Revision)" -GetInputKey {
        Get-GallerySourceBuildKey -Source $source -Settings $buildSettings -ExtraFiles @($buildScript)
    } -Build {
        param($stage)
        & $buildScript -Arguments ($buildArgs + @('--output', $stage)) -WorkingDirectory $source
    } -CopyRuntime {
        param($built)
        Get-ChildItem -LiteralPath $built -Force | Copy-Item -Destination $runtime -Recurse
    }
    $stdout = [IO.File]::Open($stdoutPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::Read)
    $stderr = [IO.File]::Open($stderrPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::Read)
    $process.StartInfo = $start
    $started = $process.Start()
    if (-not $started) { throw 'Duxel Gallery process did not start.' }
    Write-Verbose "Gallery runtime: $runtime"
    Write-Verbose "Gallery logs: $logs"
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
    if ($canRemoveRuntime) {
        Remove-GalleryBuildDirectory -Directory $runtimeDirectory.FullName -Parent $runs
    }
}
if ($exitCode -ne 0) {
    $errorLines = @(Get-Content -LiteralPath $stderrPath -Encoding utf8)
    $exceptionStart = $errorLines | Select-String -Pattern '^(?:Unhandled exception\.|[\w.]+Exception:)' | Select-Object -First 1
    $errorDetails = if ($exceptionStart) {
        ($errorLines | Select-Object -Skip ($exceptionStart.LineNumber - 1) -First 12) -join [Environment]::NewLine
    } else {
        ($errorLines | Select-Object -Last 12) -join [Environment]::NewLine
    }
    throw "Duxel Gallery exited with code : $exitCode`nError log : $stderrPath`n$errorDetails"
}
if ($verificationMode) { Write-Host "Gallery verification : $VerificationOutput" }

