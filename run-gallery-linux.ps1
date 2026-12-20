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
    [string]$BuildId,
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
    . (Join-Path $PSScriptRoot 'scripts/GalleryBuildCache.ps1')
    $sourceOptions = @{ LauncherRoot = $PSScriptRoot }
    if ($PSBoundParameters.ContainsKey('SourceRoot')) { $sourceOptions.SourceRoot = $SourceRoot }
    $selection = Resolve-GallerySource @sourceOptions
    $source = $selection.Path
    Write-Verbose "Gallery source: $source"
    $sdkVersion = (Get-Content -LiteralPath (Join-Path $source 'global.json') -Raw | ConvertFrom-Json).sdk.version
    $linuxHome = & $wsl @distributionArgs --exec printenv HOME
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($linuxHome)) { throw 'Could not resolve the WSL user home.' }
    $linuxHome = $linuxHome.Trim()
    $linuxRepository = & $wsl @distributionArgs --exec wslpath -u $source
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($linuxRepository)) { throw 'Could not resolve the repository inside WSL.' }
    $linuxRepository = $linuxRepository.Trim()

    $buildTargetsFile = Join-Path $PSScriptRoot 'scripts/GalleryBuild.targets'
    $buildTargets = & $wsl @distributionArgs --exec wslpath -u $buildTargetsFile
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
        '--disable-build-servers', '-warnaserror', '-tl:off', '-m:1', '-v:minimal',
        "-p:PublishAot=$publishAot", '-p:BuildInParallel=false',
        "-p:DuxelGallerySourceRoot=$linuxRepository", "-p:DirectoryBuildTargetsPath=$($buildTargets.Trim())"
    )
    if ($SampleArguments -match '^--(verify|capture-pages)') { $publishArgs += '-p:DuxelGalleryVerification=true' }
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
    $publishOnly = @'
set -eu
output=$1
shift
"$@" "-p:ArtifactsPath=$DUXEL_TEST_CACHE/build" -o "$output"
'@
    $copyOnly = @'
set -eu
cp -a -- "$1/." "$2/"
'@
    $distroKey = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($Distribution))).Substring(0, 12)
    $publishMode = if ($Managed) { 'managed' } else { 'aot' }
    $cacheRoot = Get-GalleryCacheRoot -Source $source -BuildId $BuildId
    $cache = Join-Path $cacheRoot "linux-build/$distroKey"
    if ($SampleArguments -match '^--(verify|capture-pages)') { $publishMode += '-verification' }
    $output = Join-Path $cache "$TargetFramework-$runtimeIdentifier-$publishMode"
    $runs = Join-Path $cacheRoot 'linux-runs'
    $runtime = Join-Path $runs ('run-' + [Guid]::NewGuid().ToString('N'))
    $linuxPath = {
        param($path)
        $linuxRepository + '/' + [IO.Path]::GetRelativePath($source, $path).Replace('\', '/')
    }
    $linuxRuntime = & $linuxPath $runtime
    $buildSettings = @($Distribution, $actualSdk) + $publishArgs
    try {
        $null = [IO.Directory]::CreateDirectory($runtime)
        Copy-GalleryCachedBuild -MutexPath $cache -Output $output -Executable 'Duxel.Gallery.Linux' -DisplayName "Gallery $($selection.Revision)" -GetInputKey {
            Get-GallerySourceBuildKey -Source $source -Settings $buildSettings -ExtraFiles @(
                $buildTargetsFile, (Join-Path $source 'scripts/with-linux-test-cache.sh'))
        } -Build {
            param($stage)
            $linuxStage = & $linuxPath $stage
            & $wsl @distributionArgs --cd $linuxRepository --exec bash scripts/with-linux-test-cache.sh `
                bash -c $publishOnly.Replace("`r", '') gallery $linuxStage @publishArgs | Out-Host
            if ($LASTEXITCODE -ne 0) { throw "Linux Gallery build failed with code $LASTEXITCODE." }
        } -CopyRuntime {
            param($built)
            $linuxOutput = & $linuxPath $built
            & $wsl @distributionArgs --exec bash -c $copyOnly.Replace("`r", '') gallery $linuxOutput $linuxRuntime
            if ($LASTEXITCODE -ne 0) { throw "Could not stage Linux Gallery with code $LASTEXITCODE." }
        }
        $runArgs = @('--cd', $linuxRepository, '--exec', 'bash', 'scripts/with-linux-test-cache.sh') +
            $launchPrefix + @("$linuxRuntime/Duxel.Gallery.Linux") + $galleryArgs
        Write-Verbose "Gallery runtime: $linuxRuntime"
        & $wsl @distributionArgs @runArgs | ForEach-Object {
            if ($SampleArguments.Count) { $_ }
            else { Write-Verbose $_ }
        }
        if ($LASTEXITCODE -ne 0) { throw "Linux Gallery execution failed with code $LASTEXITCODE." }
    }
    finally {
        Remove-GalleryBuildDirectory -Directory $runtime -Parent $runs
    }
    return
}
& $wsl @distributionArgs @runArgs
if ($LASTEXITCODE -ne 0) { throw "Linux Gallery execution failed with code $LASTEXITCODE." }
