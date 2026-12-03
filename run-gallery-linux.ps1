[CmdletBinding()]
param(
    [string]$Distribution = 'Ubuntu',
    [ValidateCount(5, 5)]
    [string[]]$Fonts,
    [switch]$PrivateAccessibilityBus,
    [ValidateNotNullOrEmpty()]
    [string]$PublishedExecutable,
    [string]$LinuxDotnet,
    [string]$SourceRoot,
    [ValidateSet('net8.0', 'net9.0', 'net10.0', 'net11.0')]
    [string]$TargetFramework = 'net11.0',
    [switch]$Managed,
    [ValidateNotNull()]
    [ValidateRange(1, 32)]
    [Nullable[int]]$SoftwareRasterThreads,
    [string[]]$SampleArguments = @()
)

$ErrorActionPreference = 'Stop'
$wsl = (Get-Command wsl.exe -CommandType Application | Select-Object -First 1).Source
$distributionArgs = @('-d', $Distribution)
if ($PSBoundParameters.ContainsKey('PublishedExecutable') -and $PSBoundParameters.ContainsKey('SourceRoot')) {
    throw 'SourceRoot and PublishedExecutable select different launch modes.'
}

foreach ($font in $Fonts) {
    & $wsl @distributionArgs --exec test -r $font
    if ($LASTEXITCODE -ne 0) { throw "Linux Gallery font is not readable: $font" }
}
if (-not $Fonts) {
    & $wsl @distributionArgs --exec fc-match --version *> $null
    if ($LASTEXITCODE -ne 0) { throw 'Automatic Linux Gallery fonts require fc-match. Install fontconfig or pass five Linux paths with -Fonts.' }
}
$display = & $wsl @distributionArgs --exec printenv DISPLAY
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($display)) {
    throw 'Linux Gallery requires an X11 DISPLAY, such as WSLg.'
}

if (-not $PSBoundParameters.ContainsKey('PublishedExecutable')) {
    . (Join-Path $PSScriptRoot 'scripts/ResolveGallerySource.ps1')
    $sourceOptions = @{ LauncherRoot = $PSScriptRoot }
    if ($PSBoundParameters.ContainsKey('SourceRoot')) { $sourceOptions.SourceRoot = $SourceRoot }
    $selection = Resolve-GallerySource @sourceOptions
    $source = $selection.Path
    Write-Host "Gallery source : $source"
    Write-Host "Gallery source commit : $($selection.Revision)"
    $sdkVersion = (Get-Content -LiteralPath (Join-Path $source 'global.json') -Raw | ConvertFrom-Json).sdk.version
    $linuxHome = & $wsl @distributionArgs --exec printenv HOME
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($linuxHome)) { throw 'Could not resolve the WSL user home.' }
    $linuxHome = $linuxHome.Trim()
    $linuxRepository = & $wsl @distributionArgs --exec wslpath -u $source
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($linuxRepository)) { throw 'Could not resolve the repository inside WSL.' }
    $linuxRepository = $linuxRepository.Trim()

    $buildTargets = & $wsl @distributionArgs --exec wslpath -u (Join-Path $PSScriptRoot 'scripts/LinuxGalleryBuild.targets')
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($buildTargets)) {
        throw 'Could not resolve the temporary Linux restore configuration inside WSL.'
    }

    if (-not $PSBoundParameters.ContainsKey('LinuxDotnet')) {
        $LinuxDotnet = "$linuxHome/.cache/duxel/toolchains/dotnet-$sdkVersion/dotnet"
    }
    if ([string]::IsNullOrWhiteSpace($LinuxDotnet)) { throw 'LinuxDotnet requires an explicit executable path.' }
    & $wsl @distributionArgs --exec test -x $LinuxDotnet
    if ($LASTEXITCODE -ne 0) {
        throw "Pinned Linux SDK is unavailable: $LinuxDotnet. Specify -LinuxDotnet with SDK $sdkVersion."
    }
    $actualSdk = & $wsl @distributionArgs --cd $linuxRepository --exec $LinuxDotnet --version
    if ($LASTEXITCODE -ne 0 -or "$actualSdk".Trim() -ne $sdkVersion) {
        throw "LinuxDotnet must provide SDK $sdkVersion; found: $actualSdk"
    }

    $machine = & $wsl @distributionArgs --exec uname -m
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($machine)) {
        throw 'Could not determine the WSL machine architecture.'
    }
    $runtimeIdentifier = switch ($machine.Trim()) {
        'x86_64' { 'linux-x64' }
        'aarch64' { 'linux-arm64' }
        default { throw "Unsupported Linux Gallery architecture: $machine" }
    }

    $publishAot = if ($Managed) { 'false' } else { 'true' }
    $publishArgs = @(
        $LinuxDotnet,
        'publish', 'samples/Duxel.Gallery.Linux/Duxel.Gallery.Linux.csproj',
        '-c', 'Release', '-f', $TargetFramework, '-r', $runtimeIdentifier, '--self-contained', 'true',
        '--disable-build-servers', '-warnaserror', '-m:1', '-v:minimal',
        "-p:PublishAot=$publishAot", '-p:BuildInParallel=false',
        "-p:DuxelGallerySourceRoot=$linuxRepository", "-p:DirectoryBuildTargetsPath=$($buildTargets.Trim())"
    )
}

$launchEnvironment = @()
if ($env:DUXEL_GALLERY_CONTINUOUS -eq '1') { $launchEnvironment += 'DUXEL_GALLERY_CONTINUOUS=1' }
if ($env:DUXEL_VK_PRESENT_REUSE -eq '0') { $launchEnvironment += 'DUXEL_VK_PRESENT_REUSE=0' }
if ($PSBoundParameters.ContainsKey('SoftwareRasterThreads')) {
    $launchEnvironment += "LP_NUM_THREADS=$SoftwareRasterThreads"
}
$launchPrefix = @()
if ($launchEnvironment.Count) { $launchPrefix = @('env') + $launchEnvironment }
if ($PrivateAccessibilityBus) { $launchPrefix += @('dbus-run-session', '--') }
$galleryArgs = @($Fonts | Where-Object { $_ }) + $SampleArguments

if ($PSBoundParameters.ContainsKey('PublishedExecutable')) {
    Write-Host "Gallery published executable : $PublishedExecutable"
    & $wsl @distributionArgs --exec test -x $PublishedExecutable
    if ($LASTEXITCODE -ne 0) { throw "Linux Gallery executable is unavailable: $PublishedExecutable" }
    $runArgs = @('--exec') + $launchPrefix + @($PublishedExecutable) + $galleryArgs
} else {
    # Keep the build and the process that consumes it inside one cache lifetime.
    $publishAndRun = @'
set -eu
publish_count=$1
prefix_count=$2
shift 2
publish=("${@:1:publish_count}")
shift "$publish_count"
prefix=("${@:1:prefix_count}")
shift "$prefix_count"
"${publish[@]}" "-p:ArtifactsPath=$DUXEL_TEST_CACHE/build" -o "$DUXEL_TEST_CACHE/publish"
exec "${prefix[@]}" "$DUXEL_TEST_CACHE/publish/Duxel.Gallery.Linux" "$@"
'@
    $runArgs = @('--cd', $linuxRepository, '--exec', 'bash', 'scripts/with-linux-test-cache.sh',
        'bash', '-c', $publishAndRun.Replace("`r", ''), 'gallery', $publishArgs.Count, $launchPrefix.Count) +
        $publishArgs + $launchPrefix + $galleryArgs
}
& $wsl @distributionArgs @runArgs
if ($LASTEXITCODE -ne 0) { throw "Linux Gallery build or execution failed with code $LASTEXITCODE." }
