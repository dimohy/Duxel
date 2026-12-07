param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$CandidateVersion,
    [string]$CandidateFeed,
    [string]$RuntimeVersion,
    [switch]$Run
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repoRoot = Split-Path -Parent $PSScriptRoot
$output = [IO.Path]::GetFullPath($OutputDirectory)
if ($CandidateFeed -and -not $CandidateVersion) {
    throw 'Specify -CandidateVersion to test packages from -CandidateFeed.'
}
if ($RuntimeVersion -and -not $CandidateVersion) {
    throw 'Specify -CandidateVersion when selecting a different runtime version.'
}
if ($CandidateFeed) {
    $CandidateFeed = (Resolve-Path -LiteralPath $CandidateFeed).Path
}
if (Test-Path -LiteralPath $output) {
    throw "Use a new output directory so the package cache starts empty: $output"
}
$null = New-Item -ItemType Directory -Path $output

$publicSource = 'https://api.nuget.org/v3/index.json'
$expectedSource = $publicSource
$config = [xml]'<configuration><packageSources><clear/></packageSources><fallbackPackageFolders><clear/></fallbackPackageFolders></configuration>'
$sources = $config.configuration.packageSources
$publicFeed = $config.CreateElement('add')
$publicFeed.SetAttribute('key', 'nuget.org')
$publicFeed.SetAttribute('value', $publicSource)
$null = $sources.AppendChild($publicFeed)

$environment = @{
    NUGET_PACKAGES = Join-Path $output 'packages'
    NUGET_HTTP_CACHE_PATH = Join-Path $output 'http-cache'
    ArtifactsPath = Join-Path $output 'artifacts'
    UseSharedCompilation = 'false'
    DUXEL_SAMPLE_AUTO_EXIT_SECONDS = '3'
}
$previousEnvironment = @{}
foreach ($name in $environment.Keys) {
    $previousEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
    [Environment]::SetEnvironmentVariable($name, $environment[$name])
}

Push-Location $repoRoot
try {
    $runtimeProject = Join-Path $repoRoot 'src/Duxel.App/Duxel.App.csproj'
    if (-not $RuntimeVersion) {
        $RuntimeVersion = (& dotnet msbuild $runtimeProject -nologo -getProperty:DuxelVersion).Trim()
    }
    $runtimeSource = if ($CandidateFeed) { $CandidateFeed } else { $publicSource }
    $separateFluent = $CandidateFeed -and
        (Test-Path -LiteralPath (Join-Path $CandidateFeed "Duxel.Fluent2.$RuntimeVersion.nupkg") -PathType Leaf)
    if ($CandidateVersion) {
        $expectedSource = $CandidateFeed
        if (-not $expectedSource) {
            $expectedSource = Join-Path $output 'candidate-feed'
            & (Join-Path $PSScriptRoot 'Publish-NuGet.ps1') -PackageSet FluentDsl -Version $CandidateVersion `
                -RuntimeVersion $RuntimeVersion -PackOnly -PackageDirectory $expectedSource
        }
        $localFeed = $config.CreateElement('add')
        $localFeed.SetAttribute('key', 'candidate')
        $localFeed.SetAttribute('value', $expectedSource)
        $null = $sources.AppendChild($localFeed)
    }

    $configPath = Join-Path $output 'NuGet.Config'
    $config.Save($configPath)
    $appArguments = @()
    if ($Run -and $IsLinux) {
        $font = & fc-match -f '%{file}' sans-serif
        if (-not (Test-Path -LiteralPath $font -PathType Leaf)) {
            throw 'An installed font is required to run the Linux examples.'
        }
        $appArguments = @('--', $font)
    }

    foreach ($sample in @('fluent_dsl_quickstart', 'fluent_dsl')) {
        $sampleSource = Join-Path $repoRoot "samples/fba/$sample"
        $sampleDirectory = Join-Path $output $sample
        $env:ArtifactsPath = Join-Path $output "$sample-artifacts"
        $null = New-Item -ItemType Directory -Path $sampleDirectory
        Copy-Item -LiteralPath (Join-Path $sampleSource 'app.cs') -Destination $sampleDirectory
        if ($sample -eq 'fluent_dsl_quickstart') {
            Copy-Item -LiteralPath (Join-Path $sampleSource 'QuickNote.duxel') -Destination $sampleDirectory
        } else {
            Copy-Item -LiteralPath (Join-Path $sampleSource 'Views'), (Join-Path $sampleSource 'Actions') `
                -Destination $sampleDirectory -Recurse
        }

        $app = Join-Path $sampleDirectory 'app.cs'
        $source = Get-Content -LiteralPath $app -Raw
        $reference = [regex]::Match($source, '(?m)^#:package Duxel\.FluentDsl@([^\s]+)')
        if (-not $reference.Success) { throw "Missing Duxel.FluentDsl reference in $app" }
        $version = $reference.Groups[1].Value
        if ($CandidateVersion) {
            $version = $CandidateVersion
            $packages = "#:package Duxel.FluentDsl@$version"
            if ($separateFluent) { $packages += [Environment]::NewLine + "#:package Duxel.Fluent2@$RuntimeVersion" }
            $source = $source.Replace($reference.Value, $packages)
            [IO.File]::WriteAllText($app, $source)
        }

        & dotnet restore $app --configfile $configPath --no-http-cache
        $assetsFile = Get-ChildItem -LiteralPath $env:ArtifactsPath -Filter project.assets.json -Recurse -File
        $assets = Get-Content -LiteralPath $assetsFile.FullName -Raw | ConvertFrom-Json -AsHashtable
        $expectedPackages = @{
            "duxel.fluentdsl/$version" = $expectedSource
            "duxel.app/$RuntimeVersion" = $runtimeSource
            "duxel.windows.app/$RuntimeVersion" = $runtimeSource
            "duxel.linux.app/$RuntimeVersion" = $runtimeSource
        }
        if ($separateFluent) { $expectedPackages["duxel.fluent2/$RuntimeVersion"] = $runtimeSource }
        foreach ($package in $expectedPackages.Keys) {
            if ($package -notin $assets.libraries.Keys) {
                throw "$sample did not restore $package."
            }
            $metadataPath = Join-Path $env:NUGET_PACKAGES "$package/.nupkg.metadata"
            $metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
            if ($metadata.source -ne $expectedPackages[$package]) {
                throw "$package came from '$($metadata.source)' instead of '$($expectedPackages[$package])'."
            }
        }
        & dotnet build $app --no-restore
        if ($Run) {
            & dotnet run --file $app --no-build @appArguments
        }
        Write-Output "Verified $sample with Duxel.FluentDsl $version and Duxel runtime $RuntimeVersion."
    }
} finally {
    Pop-Location
    foreach ($name in $previousEnvironment.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name])
    }
}
