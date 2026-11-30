param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$CandidateVersion,
    [switch]$Run
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repoRoot = Split-Path -Parent $PSScriptRoot
$output = [IO.Path]::GetFullPath($OutputDirectory)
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
    if ($CandidateVersion) {
        $expectedSource = Join-Path $output 'candidate-feed'
        & (Join-Path $PSScriptRoot 'Publish-NuGet.ps1') -PackageSet FluentDsl -Version $CandidateVersion `
            -PackOnly -PackageDirectory $expectedSource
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
            $source = $source.Replace($reference.Value, "#:package Duxel.FluentDsl@$version")
            [IO.File]::WriteAllText($app, $source)
        }

        & dotnet restore $app --configfile $configPath --no-http-cache
        $metadataPath = Join-Path $env:NUGET_PACKAGES "duxel.fluentdsl/$version/.nupkg.metadata"
        $metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
        if ($metadata.source -ne $expectedSource) {
            throw "Duxel.FluentDsl $version came from '$($metadata.source)' instead of '$expectedSource'."
        }
        & dotnet build $app --no-restore
        if ($Run) {
            & dotnet run --file $app --no-build @appArguments
        }
        Write-Output "Verified $sample with Duxel.FluentDsl $version from $expectedSource."
    }
} finally {
    Pop-Location
    foreach ($name in $previousEnvironment.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name])
    }
}
