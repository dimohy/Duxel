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
# Probe consumers must see only the packages, even when the output is below a source checkout.
foreach ($name in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props') {
    [IO.File]::WriteAllText((Join-Path $output $name), '<Project />')
}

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
}
$previousEnvironment = @{}
foreach ($name in $environment.Keys) {
    $previousEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
    [Environment]::SetEnvironmentVariable($name, $environment[$name])
}

Push-Location $repoRoot
try {
    $runtimeProject = Join-Path $repoRoot 'src/Duxel.App/Duxel.App.csproj'
    $runtimeSource = $publicSource
    if ($CandidateVersion) {
        $sourceVersion = (& dotnet msbuild $runtimeProject -nologo -getProperty:DuxelVersion).Trim()
        if (-not $RuntimeVersion) { $RuntimeVersion = $sourceVersion }
        $expectedSource = $CandidateFeed
        if (-not $expectedSource) {
            $expectedSource = Join-Path $output 'candidate-feed'
            if ($RuntimeVersion -eq $sourceVersion) {
                $build = Join-Path $output 'package-build'
                & dotnet pack (Join-Path $repoRoot 'Duxel.slnx') -c Release --artifacts-path $build `
                    -o $expectedSource "-p:DuxelDslVersion=$CandidateVersion"
                $runtimeSource = $expectedSource
            } else {
                & (Join-Path $PSScriptRoot 'Publish-NuGet.ps1') -PackageSet Dsl -Version $CandidateVersion `
                    -RuntimeVersion $RuntimeVersion -PackOnly -PackageDirectory $expectedSource
            }
        } else {
            $runtimeSource = $CandidateFeed
        }
        $localFeed = $config.CreateElement('add')
        $localFeed.SetAttribute('key', 'candidate')
        $localFeed.SetAttribute('value', $expectedSource)
        $null = $sources.AppendChild($localFeed)
    }

    $configPath = Join-Path $output 'NuGet.Config'
    $config.Save($configPath)
    function Assert-ResolvedPackages {
        param([string]$Sample, [hashtable]$Expected, [string]$Excluded)
        $assetsFile = Get-ChildItem -LiteralPath $env:ArtifactsPath -Filter project.assets.json -Recurse -File
        $assets = Get-Content -LiteralPath $assetsFile.FullName -Raw | ConvertFrom-Json -AsHashtable
        if ($assets.libraries.Keys -like "$Excluded/*") {
            throw "$Sample restored the unused $Excluded package."
        }
        foreach ($package in $Expected.Keys) {
            if ($package -notin $assets.libraries.Keys) { throw "$Sample did not restore $package." }
            $metadataPath = Join-Path $env:NUGET_PACKAGES "$package/.nupkg.metadata"
            $metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
            if ($metadata.source -ne $Expected[$package]) {
                throw "$package came from '$($metadata.source)' instead of '$($Expected[$package])'."
            }
        }
    }
    function Add-DslTestLifetime([string] $Path) {
        # Only the disposable test copy requests shutdown. Runtime packages have no timed-exit hook.
        $text = [IO.File]::ReadAllText($Path)
        $entry = [regex]::Matches($text, '(?m)^(?:Fluent)?DslHost\.Run\(')
        if ($entry.Count -ne 1) { throw "Expected one DSL entry point in $Path." }
        $timer = 'using var closeTimer = new System.Threading.Timer(_ => Duxel.App.DuxelApp.Exit(), null, 3000, System.Threading.Timeout.Infinite);'
        [IO.File]::WriteAllText($Path, $text.Insert($entry[0].Index, $timer + [Environment]::NewLine))
    }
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
        $compilerReference = [regex]::Match($source, '(?m)^#:package (Duxel\.(?:FluentDsl|Dsl))@([^\s]+)')
        $widgetReference = [regex]::Match($source, '(?m)^#:package Duxel\.Fluent2@([^\s]+)')
        if (-not $compilerReference.Success -or -not $widgetReference.Success) {
            throw "Missing the YAML compiler or Fluent 2 reference in $app"
        }
        $compilerPackage = $compilerReference.Groups[1].Value
        $version = $compilerReference.Groups[2].Value
        $widgetVersion = $widgetReference.Groups[1].Value
        $hostVersion = $widgetVersion
        if ($CandidateVersion) {
            $compilerPackage = 'Duxel.Dsl'
            $version = $CandidateVersion
            $hostVersion = $RuntimeVersion
            $widgetVersion = $RuntimeVersion
            $source = $source.Replace($compilerReference.Value, "#:package $compilerPackage@$version").
                Replace($widgetReference.Value, "#:package Duxel.Fluent2@$widgetVersion").
                Replace('FluentDslHost.Run', 'DslHost.Run')
            [IO.File]::WriteAllText($app, $source)
        }

        if ($Run) { Add-DslTestLifetime $app }
        & dotnet restore $app --configfile $configPath --no-http-cache
        $expectedPackages = @{
            "$($compilerPackage.ToLowerInvariant())/$version" = $expectedSource
            "duxel.fluent2/$widgetVersion" = $runtimeSource
            "duxel.app/$hostVersion" = $runtimeSource
            "duxel.windows.app/$hostVersion" = $runtimeSource
            "duxel.linux.app/$hostVersion" = $runtimeSource
        }
        Assert-ResolvedPackages $sample $expectedPackages 'Duxel.Material3'
        & dotnet build $app --no-restore
        if ($Run) {
            & dotnet run --file $app --no-build @appArguments
        }
        Write-Output "Verified $sample with $compilerPackage $version and Duxel runtime $hostVersion."
    }
    if ($CandidateVersion -and $runtimeSource -ne $publicSource) {
        $materialDirectory = Join-Path $output 'material-only'
        $fixtureDirectory = Join-Path $repoRoot 'tests/Fixtures/MaterialTextPattern2'
        $null = New-Item -ItemType Directory -Path $materialDirectory
        foreach ($file in 'Probe.csproj', 'Program.cs', 'Fields.duxel') {
            Copy-Item -LiteralPath (Join-Path $fixtureDirectory $file) -Destination $materialDirectory
        }
        if ($Run) { Add-DslTestLifetime (Join-Path $materialDirectory 'Program.cs') }
        $env:ArtifactsPath = Join-Path $output 'material-only-artifacts'
        $project = Join-Path $materialDirectory 'Probe.csproj'
        $properties = @("-p:DuxelVersion=$RuntimeVersion", "-p:DuxelDslVersion=$CandidateVersion")
        & dotnet restore $project --configfile $configPath --no-http-cache @properties
        $expected = @{
            "duxel.dsl/$CandidateVersion" = $expectedSource
            "duxel.material3/$RuntimeVersion" = $runtimeSource
            "duxel.app/$RuntimeVersion" = $runtimeSource
            "duxel.windows.app/$RuntimeVersion" = $runtimeSource
            "duxel.linux.app/$RuntimeVersion" = $runtimeSource
        }
        Assert-ResolvedPackages 'Material 3 fixture' $expected 'Duxel.Fluent2'
        & dotnet build $project --no-restore @properties
        if ($Run) {
            $font = if ($IsLinux) { $appArguments[1] } else { Join-Path ([Environment]::GetFolderPath('Fonts')) 'segoeui.ttf' }
            $cjk = Join-Path $repoRoot 'samples/Duxel.Gallery/Assets/Fonts/NotoSansCJK/NotoSansCJKsc-Regular.otf'
            & dotnet run --project $project --no-build @properties -- $font $cjk
        }
        Write-Output "Verified independent Material 3 C# and YAML with Duxel.Dsl $CandidateVersion."
    }
} finally {
    Pop-Location
    foreach ($name in $previousEnvironment.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name])
    }
}
