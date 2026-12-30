param(
    [string]$Version,
    [string]$RuntimeVersion,
    [string]$Source = "nuget.org",
    [string]$PackageDirectory = "nupkgs",
    [switch]$Pack,
    [switch]$NoSkipDuplicate,
    [ValidateSet("All", "Runtime", "Hosts", "Dsl")][string]$PackageSet = "All",
    [switch]$PackOnly,
    [switch]$VerifyOnly,
    [string]$GameRepository,
    [string]$GameRevision
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot

function Import-DotEnv {
    param([string]$Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        return
    }

    Get-Content -LiteralPath $Path | ForEach-Object {
        $line = $_.Trim()
        if ($line.Length -eq 0 -or $line.StartsWith("#")) {
            return
        }

        $equals = $line.IndexOf("=")
        if ($equals -le 0) {
            throw "Invalid .env line: expected KEY=VALUE."
        }

        $name = $line.Substring(0, $equals).Trim()
        $value = $line.Substring($equals + 1).Trim()
        if (($value.StartsWith('"') -and $value.EndsWith('"')) -or ($value.StartsWith("'") -and $value.EndsWith("'"))) {
            $value = $value.Substring(1, $value.Length - 2)
        }

        [Environment]::SetEnvironmentVariable($name, $value, "Process")
    }
}

function Get-PackageVersion {
    $projectPath = Join-Path $repoRoot "src\Duxel.App\Duxel.App.csproj"
    $version = & dotnet msbuild $projectPath -nologo -getProperty:PackageVersion
    if ($LASTEXITCODE -ne 0 -or ($version -join '').Trim() -notmatch '^\d+\.\d+\.\d+(?:[-+][\w.-]+)?$') {
        throw "Could not evaluate the package version for $projectPath."
    }

    return $version.Trim()
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    if ($PackageSet -eq "Dsl") {
        throw "Specify -Version for the independently versioned Duxel.Dsl package."
    }
    $Version = Get-PackageVersion
}
if ($Version -notmatch '^\d+\.\d+\.\d+(?:[-+][\w.-]+)?$') {
    throw "Invalid NuGet package version: $Version"
}
if ($RuntimeVersion -and ($PackageSet -ne "Dsl" -or $RuntimeVersion -notmatch '^\d+\.\d+\.\d+(?:[-+][\w.-]+)?$')) {
    throw "Use a valid -RuntimeVersion when packing Duxel.Dsl."
}
if ($VerifyOnly -and ($Pack -or $PackOnly)) {
    throw "Use -VerifyOnly on a prebuilt package directory."
}
if ($GameRevision -and !$GameRepository) {
    throw "Supply -GameRepository with -GameRevision."
}
if ($GameRepository) {
    if ($Pack -or $PackOnly -or $PackageSet -ne "All") {
        throw "Supply both projects' prebuilt packages with -PackageSet All for a coordinated release."
    }
    $GameRepository = (Resolve-Path -LiteralPath $GameRepository).Path
    if (-not (Test-Path -LiteralPath (Join-Path $GameRepository 'Duxel.Game.slnx') -PathType Leaf)) {
        throw "Expected the Duxel.Game repository root."
    }
    # The Game and UI patch numbers may advance independently. Each repository
    # must consume exactly the version being released from the other.
    $gameProps = [xml](Get-Content -LiteralPath (Join-Path $GameRepository 'Directory.Build.props') -Raw)
    $uiProps = [xml](Get-Content -LiteralPath (Join-Path $repoRoot 'Directory.Build.props') -Raw)
    $gameVersion = $gameProps.SelectSingleNode('/Project/PropertyGroup/DuxelVersion').InnerText
    $runtime = $gameProps.SelectSingleNode('/Project/PropertyGroup/DuxelRuntimeVersion').InnerText
    $galleryGameVersion = $uiProps.SelectSingleNode('/Project/PropertyGroup/DuxelGameVersion').InnerText
    if ($gameVersion -notmatch '^\d+\.\d+\.\d+(?:[-+][\w.-]+)?$' -or
        $galleryGameVersion -cne $gameVersion -or $runtime -cne $Version) {
        throw "Coordinated release mismatch. Gallery requires Game $galleryGameVersion (found $gameVersion), Game requires Duxel $runtime (found $Version)."
    }
}

$projects = [ordered]@{
    'Duxel.App' = 'src/Duxel.App/Duxel.App.csproj'
    'Duxel.Windows.App' = 'src/Duxel.Windows.App/Duxel.Windows.App.csproj'
    'Duxel.Linux.App' = 'src/Duxel.Linux.App/Duxel.Linux.App.csproj'
    'Duxel.MacOS.App' = 'src/Duxel.MacOS.App/Duxel.MacOS.App.csproj'
    'Duxel.Browser.App' = 'src/Duxel.Browser.App/Duxel.Browser.App.csproj'
}
if ($PackageSet -in @("All", "Runtime")) {
    $projects['Duxel.Speech'] = 'src/Duxel.Speech/Duxel.Speech.csproj'
    $projects['Duxel.Fluent2'] = 'src/Duxel.Fluent2/Duxel.Fluent2.csproj'
    $projects['Duxel.Material3'] = 'src/Duxel.Material3/Duxel.Material3.csproj'
    $projects['Duxel.LiquidGlass'] = 'src/Duxel.LiquidGlass/Duxel.LiquidGlass.csproj'
    if ($GameRepository) {
        # Both repositories opt in explicitly. Place the game libraries before Gallery consumers.
        foreach ($id in 'Duxel.Game','Duxel.Game.Content','Duxel.Game.Server','Duxel.Scenes','Duxel.GameHost','Duxel.GameStudio') {
            $projects[$id] = $null
        }
    }
    $projects['Duxel.Gallery'] = 'samples/Duxel.Gallery/Duxel.Gallery.csproj'
    $projects['Duxel.Gallery.Linux'] = 'samples/Duxel.Gallery.Linux/Duxel.Gallery.Linux.csproj'
}
if ($PackageSet -eq "Dsl") {
    $projects.Clear()
}
if ($PackageSet -in @("All", "Dsl")) {
    $projects['Duxel.Dsl'] = 'src/Duxel.Dsl.Generator/Duxel.Dsl.Generator.csproj'
}
$output = [IO.Path]::GetFullPath($PackageDirectory, $repoRoot)

function Assert-DistributionContent([IO.Compression.ZipArchive]$Archive) {
    # Include bundled dependencies and embedded sample source. The Studio editor
    # has its own project test runner and is not a distributed game player.
    $forbidden = @('DuxelVerificationOnly', 'InputLegacyReference', 'ParagraphRasterValidation',
        'ObserverPresentationVerificationScreen', 'ObserverControlProbe', 'NativeSemantics',
        'MacInputProbe', 'ObserverBenchmarkVerificationScreen', 'libDuxelMacTests',
        'DUXEL_SAMPLE_AUTO_EXIT_SECONDS', '--verify-pages', '--capture-pages', 'host.Semantics(')
    $forbidden += @('DUXEL_SAMPLE_AUTO_EXIT_SECONDS', '--verify-pages', '--capture-pages') | ForEach-Object {
        [Text.Encoding]::Latin1.GetString([Text.Encoding]::Unicode.GetBytes($_))
    }
    foreach ($entry in $Archive.Entries) {
        if ($entry.Name -notmatch '^Duxel[.].*[.]dll$|[.]js$') { continue }
        $reader = [IO.StreamReader]::new($entry.Open(), [Text.Encoding]::Latin1, $false)
        try { $content = $reader.ReadToEnd() }
        finally { $reader.Dispose() }
        foreach ($key in $forbidden) {
            if ($content.Contains($key, [StringComparison]::Ordinal)) {
                throw "Verification code in $($entry.FullName). Rebuild the production package without test settings."
            }
        }
    }
}

function Assert-ReleasePackage([string]$Path, [string]$Id, [hashtable]$Origin, [string]$ExpectedVersion) {
    $archive = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        Assert-DistributionContent $archive
        $manifest = @($archive.Entries | Where-Object { $_.FullName -like '*.nuspec' })
        if ($manifest.Count -ne 1) { throw "Expected one NuGet manifest in $Path" }
        $reader = [IO.StreamReader]::new($manifest[0].Open())
        try { $metadata = ([xml]$reader.ReadToEnd()).package.metadata }
        finally { $reader.Dispose() }
        if ($metadata.id -cne $Id -or $metadata.version -cne $ExpectedVersion) {
            throw "Package ID or version mismatch in $Path"
        }
        if ($Origin.Commit -and ($metadata.repository.commit -cne $Origin.Commit -or $metadata.repository.url -cne $Origin.Url)) {
            throw "Check the repository URL and source commit in $Path"
        }
        if ($metadata.license.type -cne 'expression' -or $metadata.license.InnerText -cne 'Apache-2.0' -or
            $metadata.copyright -cne $Origin.Copyright) {
            throw "Check the Apache-2.0 license and copyright in $Path"
        }

        if ($Id -eq 'Duxel.MacOS.App') {
            $required = @('buildTransitive/Duxel.MacOS.App.targets')
            foreach ($project in 'Duxel.MacOS.App', 'Duxel.Metal') {
                foreach ($framework in 'net8.0', 'net9.0', 'net10.0', 'net11.0') {
                    $required += "lib/$framework/$project.dll"
                }
                foreach ($file in Get-ChildItem -LiteralPath "$repoRoot/src/$project/Native" -File) {
                    if ($file.Extension -in '.m', '.h') { $required += "buildTransitive/Native/$($file.Name)" }
                }
            }
            foreach ($name in $required) {
                if (!$archive.GetEntry($name).Length) { throw "Missing $name in $Path" }
            }
        }
        if ($Id -eq 'Duxel.Speech') {
            foreach ($name in @('speech/moonshine.js','speech/speech-worker.js','speech/speech.js','speech/speech.wasm',
                    'buildTransitive/Duxel.Speech.targets') + @('net8.0','net9.0','net10.0','net11.0' |
                    ForEach-Object { "lib/$_/Duxel.Speech.dll" })) {
                if (!$archive.GetEntry($name).Length) { throw "Missing $name in $Path" }
            }
            if ($archive.Entries.Where({ $_.FullName -match '\.(dat|onnx|bin|safetensors)$' -or $_.Length -ge 8MB })) {
                throw "Model data must be served separately from $Path"
            }
        }
        if ($Id -eq 'Duxel.LiquidGlass') {
            foreach ($name in 'LiquidGlass-LICENSE.txt', 'DistortionWaves-LICENSE.txt', 'Glisse-LICENSE.txt') {
                $notice = $archive.GetEntry("third-party/$name")
                if (!$notice) { throw "Missing $name in $Path" }
                $stream = $notice.Open()
                try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
                finally { $stream.Dispose() }
                if ($hash -ne (Get-FileHash -LiteralPath "$repoRoot/src/Duxel.LiquidGlass/ThirdParty/$name").Hash) {
                    throw "Third-party notice mismatch for $name in $Path"
                }
            }
        }
        foreach ($name in 'LICENSE', 'NOTICE') {
            $entry = $archive.GetEntry($name)
            if (-not $entry) { throw "Missing $name in $Path" }
            $stream = $entry.Open()
            try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
            finally { $stream.Dispose() }
            if ($hash -ne $Origin[$name]) { throw "$name differs from the repository copy in $Path" }
        }
    }
    finally { $archive.Dispose() }
}

function Get-ReleaseOrigin([string]$Root, [string]$Name) {
    $copyright = ([xml](Get-Content -LiteralPath (Join-Path $Root 'Directory.Build.props') -Raw)).SelectSingleNode('/Project/PropertyGroup/Copyright').InnerText
    if (-not $copyright -or -not ((Get-Content -LiteralPath (Join-Path $Root 'NOTICE')) -ccontains $copyright)) {
        throw "NOTICE must include the project copyright for $Name."
    }
    $origin = @{ Copyright = $copyright }
    foreach ($file in 'LICENSE', 'NOTICE') {
        $origin[$file] = (Get-FileHash -LiteralPath (Join-Path $Root $file) -Algorithm SHA256).Hash
    }
    if ($GameRepository) {
        $origin.Url = "https://github.com/dimohy/$Name"
        # A release archive under the Game repository may come from main while
        # another branch is checked out. Bind its metadata to the selected commit.
        $revision = if ($Name -eq 'Duxel.Game' -and $GameRevision) { $GameRevision } else { 'HEAD' }
        $origin.Commit = & git -C $Root rev-parse --verify --end-of-options "$revision^{commit}"
        if ($LASTEXITCODE -ne 0 -or $origin.Commit -notmatch '^[0-9a-f]{40}$') {
            throw "Cannot determine the release commit for $Name."
        }
        foreach ($file in 'Directory.Build.props', 'LICENSE', 'NOTICE') {
            $expected = & git -C $Root rev-parse --verify "$($origin.Commit):$file"
            if ($LASTEXITCODE) { throw "Missing $file in the release commit for $Name." }
            $actual = & git -C $Root hash-object "--path=$file" -- $file
            if ($LASTEXITCODE -or $expected -cne $actual) {
                throw "$file differs from the release commit for $Name."
            }
        }
    }
    return $origin
}

# Check the complete set before uploading the first package.
$duxel = Get-ReleaseOrigin $repoRoot 'Duxel'
if ($GameRepository) { $game = Get-ReleaseOrigin $GameRepository 'Duxel.Game' }
$packages = @()
foreach ($project in $projects.GetEnumerator()) {
    if ($Pack -or $PackOnly) {
        $versionProperty = if ($project.Key -eq 'Duxel.Dsl') { "DuxelDslVersion" } else { "DuxelVersion" }
        $packArgs = @('pack', (Join-Path $repoRoot $project.Value), '-c', 'Release', '-o', $output,
            '--disable-build-servers', '-warnaserror', "-p:$versionProperty=$Version")
        if ($PackageSet -eq "All" -and $project.Key -eq 'Duxel.Dsl') { $packArgs += "-p:DuxelVersion=$Version" }
        if ($RuntimeVersion) { $packArgs += "-p:DuxelVersion=$RuntimeVersion" }
        & dotnet @packArgs
        if ($LASTEXITCODE -ne 0) { throw "Could not pack $($project.Key)." }
    }

    $expected = if ($null -eq $project.Value) { $gameVersion } else { $Version }
    $package = Join-Path $output "$($project.Key).$expected.nupkg"
    if (-not (Test-Path -LiteralPath $package -PathType Leaf)) {
        throw "Package not found: $package"
    }
    $origin = if ($null -eq $project.Value) { $game } else { $duxel }
    Assert-ReleasePackage $package $project.Key $origin $expected
    $packages += $package
}

if ($PackOnly -or $VerifyOnly) {
    $label = if ($GameRepository) { "Duxel $Version and Duxel.Game $gameVersion" } else { "Duxel $Version" }
    Write-Output "Verified $($packages.Count) packages for $label."
    return
}

Import-DotEnv (Join-Path $repoRoot ".env")
if ([string]::IsNullOrWhiteSpace($env:NUGET_API_KEY)) {
    throw "NUGET_API_KEY is missing. Add it to .env or set it in the current environment."
}

foreach ($package in $packages) {
    $pushArgs = @('nuget', 'push', $package, '--source', $Source)
    if (-not $NoSkipDuplicate) {
        $pushArgs += '--skip-duplicate'
    }

    & dotnet @pushArgs
    if ($LASTEXITCODE -ne 0) { throw "NuGet push failed: $([IO.Path]::GetFileName($package))." }
}
