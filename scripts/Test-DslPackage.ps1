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
        param([string]$Sample, [hashtable]$Expected, [string[]]$WidgetPackage)
        $assetsFile = Get-ChildItem -LiteralPath $env:ArtifactsPath -Filter project.assets.json -Recurse -File
        $assets = Get-Content -LiteralPath $assetsFile.FullName -Raw | ConvertFrom-Json -AsHashtable
        foreach ($theme in 'Duxel.Fluent2', 'Duxel.Material3', 'Duxel.LiquidGlass') {
            if ($theme -notin $WidgetPackage -and ($assets.libraries.Keys -like "$theme/*")) {
                throw "$Sample restored the unused $theme package."
            }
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
        if ($CandidateVersion -and (Test-Path -LiteralPath "$runtimeSource/Duxel.MacOS.App.$hostVersion.nupkg")) {
            $expectedPackages["duxel.macos.app/$hostVersion"] = $runtimeSource
        }
        Assert-ResolvedPackages $sample $expectedPackages 'Duxel.Fluent2'
        & dotnet build $app --no-restore
        if ($Run) {
            & dotnet run --file $app --no-build @appArguments
        }
        Write-Output "Verified $sample with $compilerPackage $version and Duxel runtime $hostVersion."
    }
    if ($CandidateVersion -and $runtimeSource -ne $publicSource) {
        $fixtures = @(
            @{ Theme = 'Material 3'; Package = 'Duxel.Material3'; Name = 'material'; Directory = 'MaterialTextPattern2' }
        )
        if ($RuntimeVersion -eq $sourceVersion -or (Test-Path -LiteralPath "$runtimeSource/Duxel.LiquidGlass.$RuntimeVersion.nupkg")) {
            $fixtures += @{ Theme = 'Liquid Glass'; Package = 'Duxel.LiquidGlass'; Name = 'glass'; Directory = 'LiquidGlass' }
        }
        if ([version]($RuntimeVersion.Split('-')[0]) -ge [version]'0.7.4' -and (Test-Path -LiteralPath "$runtimeSource/Duxel.LiquidGlass.$RuntimeVersion.nupkg")) {
            $fixtures += @{ Theme = 'macOS controls'; Package = 'Duxel.LiquidGlass'; Name = 'desktop'; Directory = 'GlassDesktop' }
        }
        foreach ($fixture in $fixtures) {
            $sample = "$($fixture.Name)-only"
            $directory = Join-Path $output $sample
            $fixtureDirectory = Join-Path $repoRoot "tests/Fixtures/$($fixture.Directory)"
            $null = New-Item -ItemType Directory -Path $directory
            foreach ($file in 'Probe.csproj', 'Program.cs', 'Fields.duxel') {
                Copy-Item -LiteralPath (Join-Path $fixtureDirectory $file) -Destination $directory
            }
            if ($Run) { Add-DslTestLifetime (Join-Path $directory 'Program.cs') }
            $env:ArtifactsPath = Join-Path $output "$sample-artifacts"
            $project = Join-Path $directory 'Probe.csproj'
            $properties = @("-p:DuxelVersion=$RuntimeVersion", "-p:DuxelDslVersion=$CandidateVersion")
            & dotnet restore $project --configfile $configPath --no-http-cache @properties
            $expected = @{
                "duxel.dsl/$CandidateVersion" = $expectedSource
                "$($fixture.Package.ToLowerInvariant())/$RuntimeVersion" = $runtimeSource
                "duxel.app/$RuntimeVersion" = $runtimeSource
                "duxel.windows.app/$RuntimeVersion" = $runtimeSource
                "duxel.linux.app/$RuntimeVersion" = $runtimeSource
            }
            if (Test-Path -LiteralPath "$runtimeSource/Duxel.MacOS.App.$RuntimeVersion.nupkg") {
                $expected["duxel.macos.app/$RuntimeVersion"] = $runtimeSource
            }
            Assert-ResolvedPackages $sample $expected $fixture.Package
            & dotnet build $project --no-restore @properties
            if ($Run) {
                $font = if ($IsLinux) { $appArguments[1] } else { Join-Path ([Environment]::GetFolderPath('Fonts')) 'segoeui.ttf' }
                $cjk = Join-Path $repoRoot 'samples/Duxel.Gallery/Assets/Fonts/NotoSansCJK/NotoSansCJKsc-Regular.otf'
                & dotnet run --project $project --no-build @properties -- $font $cjk
            }
            Write-Output "Verified independent $($fixture.Theme) C# and YAML with Duxel.Dsl $CandidateVersion."
        }
    }
    # Selecting the SDK imports the YAML analyzer at build time. Only the target host
    # and the requested themes should enter the application dependency graph.
    if ($CandidateVersion -and ($IsWindows -or $IsMacOS) -and
        [version]($RuntimeVersion.Split('-')[0]) -ge [version]'0.7.4' -and
        (Test-Path -LiteralPath "$runtimeSource/Duxel.LiquidGlass.$RuntimeVersion.nupkg")) {
        $rid = [Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
        $platform = if ($IsWindows) { 'Windows' } else { 'MacOS' }
        $primary = if ($IsWindows) { 'Duxel.Fluent2' } else { 'Duxel.LiquidGlass' }
        $names = [ordered]@{ 'Duxel.Fluent2' = 'Fluent 2'; 'Duxel.Material3' = 'Material 3'; 'Duxel.LiquidGlass' = 'Liquid Glass' }
        $other = @($names.Keys | Where-Object { $_ -ne $primary })
        $fixture = Join-Path $repoRoot 'tests/Fixtures/WidgetThemes'
        foreach ($case in 'default', 'pair1', 'pair2', 'all', 'CSharp') {
            $sample = "widgets-$case"
            $dir = Join-Path $output $sample
            $env:ArtifactsPath = Join-Path $output "$sample-artifacts"
            $null = New-Item -ItemType Directory -Path $dir
            Copy-Item -Path "$fixture/*" -Destination $dir
            $sdk = if ($case -eq 'CSharp') { 'Duxel.App' } else { 'Duxel.Dsl' }
            $version = if ($case -eq 'CSharp') { $RuntimeVersion } else { $CandidateVersion }
            $extra = @(switch ($case) { 'pair1' { $other[0] } 'pair2' { $other[1] } 'all' { $other } })
            $project = Join-Path $dir 'Probe.csproj'
            $xml = [xml](Get-Content -Raw -LiteralPath $project)
            $xml.Project.SelectSingleNode('Sdk').SetAttribute('Name', $sdk)
            $xml.Project.SelectSingleNode('Sdk').SetAttribute('Version', $version)
            $property = $xml.CreateElement('ExtraThemes')
            $property.InnerText = $extra -join ';'
            $null = $xml.Project.PropertyGroup.AppendChild($property)
            $xml.Save($project)
            $publish = Join-Path $env:ArtifactsPath 'delivered'
            Push-Location $dir
            try {
                & dotnet publish $project -r $rid --self-contained false -c Release -o $publish `
                    "-p:DuxelVersion=$RuntimeVersion" "-p:ProbeLanguage=$case"
            } finally { Pop-Location }
            $expected = @{
                "duxel.app/$RuntimeVersion" = $runtimeSource
                "duxel.$($platform.ToLowerInvariant()).app/$RuntimeVersion" = $runtimeSource
            }
            $themes = @($names.Keys | Where-Object { $_ -eq $primary -or $_ -in $extra })
            foreach ($theme in $themes) { $expected["$($theme.ToLowerInvariant())/$RuntimeVersion"] = $runtimeSource }
            Assert-ResolvedPackages $sample $expected $themes
            foreach ($package in @($names.Keys) + @('Duxel.Windows.App', 'Duxel.Linux.App', 'Duxel.MacOS.App')) {
                if ((Test-Path -LiteralPath "$publish/$package.dll") -ne ($package -in $themes -or $package -eq "Duxel.$platform.App")) {
                    throw "$sample published an unexpected set of runtime assemblies for $package."
                }
            }
            if ((Test-Path -LiteralPath "$publish/FluentSystemIcons-Regular.ttf") -ne ('Duxel.Fluent2' -in $themes) -or
                (Test-Path -LiteralPath "$publish/Duxel.Material3.Hyphenation/manifest.json") -ne ('Duxel.Material3' -in $themes)) {
                throw "$sample published unexpected theme assets."
            }
            $executable = Join-Path $publish $(if ($IsWindows) { 'Probe.exe' } else { 'Probe' })
            $expectedNames = ($themes | ForEach-Object { $names[$_] }) -join '|'
            $report = & $executable
            if ($report -cne "PASS default=$($names[$primary]) themes=$expectedNames clicks=$($themes.Count)") {
                throw "$sample failed to select or switch themes. $report"
            }
            if ($Run -and $case -eq 'default') { & $executable --host }
            $bytes = (Get-ChildItem -LiteralPath $publish -File -Recurse | Measure-Object -Property Length -Sum).Sum
            Write-Output "$sample $bytes bytes. $report"
        }
    }
} finally {
    Pop-Location
    foreach ($name in $previousEnvironment.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name])
    }
}
