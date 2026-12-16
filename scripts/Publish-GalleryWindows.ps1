#Requires -Version 7.4
<#
.SYNOPSIS
    Publish the trimmed Windows x64 Gallery as a ready-to-extract NativeAOT ZIP.
.DESCRIPTION
    Use a fresh output directory. The build subdirectory is disposable after
    verification. Only the archive and its checksum are distribution files.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (!$IsWindows) { throw 'Build the Windows NativeAOT executable on Windows.' }
$repo = Split-Path -Parent $PSScriptRoot
$target = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $target) { throw 'Choose a new gallery output directory.' }

Push-Location -LiteralPath $repo
try {
    $project = 'samples/Duxel.Gallery/Duxel.Gallery.csproj'
    $version = & dotnet msbuild $project -nologo -getProperty:Version
    if ($LASTEXITCODE -ne 0 -or $version -notmatch '^\d+\.\d+\.\d+(-[\w.-]+)?$') { throw 'Missing Gallery version.' }
    $build = Join-Path $target 'build'
    $publish = Join-Path $build 'app'
    $name = "Duxel.Gallery-$version-win-x64-nativeaot.zip"
    $zip = Join-Path $target $name
    $arguments = @(
        'publish', $project, '-c', 'Release', '-f', 'net11.0-windows', '-r', 'win-x64',
        '--self-contained', 'true', '--artifacts-path', $build, '-o', $publish,
        "-p:DuxelGallerySourceRoot=$repo", "-p:DirectoryBuildTargetsPath=$repo/scripts/GalleryBuild.targets",
        '-p:DuxelGalleryVerification=false', '-p:DuxelSampleVerification=false', '-p:DuxelValidationHooks=false',
        '-p:PublishAot=true', '-p:PublishTrimmed=true', '-p:TrimMode=full',
        '-p:OptimizationPreference=Size', '-p:StripSymbols=true', '-p:ContinuousIntegrationBuild=true',
        '-warnaserror', '-tl:off', '-nr:false', '-m:4'
    )
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Gallery publish failed.' }

    $exe = Get-Item -LiteralPath "$publish/Duxel.Gallery.exe"
    if ($exe.VersionInfo.ProductVersion.Split('+')[0] -ne $version -or
        (Test-Path -LiteralPath "$publish/Duxel.Gallery.dll")) { throw 'Unexpected Gallery executable or version.' }
    foreach ($file in 'Duxel.LICENSE.txt','Duxel.NOTICE.txt','Duxel.Core.ThirdPartyNotices.txt',
        'Duxel.Game.LICENSE.txt','Duxel.Game.NOTICE.txt',
        'ThirdParty/LiquidGlass/LiquidGlass-LICENSE.txt','ThirdParty/LiquidGlass/DistortionWaves-LICENSE.txt',
        'ThirdParty/LiquidGlass/Glisse-LICENSE.txt',
        'FluentSystemIcons-LICENSE.txt','freetype.dll','Duxel.Material3.Hyphenation/manifest.json',
        'Assets/Fonts/NotoSansCJK/LICENSE.txt','Assets/Fonts/NotoSansThai/OFL.txt','Assets/Image/alpine-lake.jpg') {
        if (!(Test-Path -LiteralPath "$publish/$file" -PathType Leaf)) { throw "Missing published file $file" }
    }

    # Use the notices belonging to the restored package versions, including the
    # runtime pack linked into the native executable.
    $assets = Get-Content -LiteralPath "$build/obj/Duxel.Gallery/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
    $runtime = $assets.project.frameworks.'net11.0-windows'.downloadDependencies |
        Where-Object name -eq 'Microsoft.NETCore.App.Runtime.NativeAOT.win-x64'
    $runtimeVersion = $runtime.version.Trim('[',']').Split(',')[0]
    function Copy-GalleryNotice([string]$Package, [string]$File, [string]$Name) {
        foreach ($folder in $assets.packageFolders.Keys) {
            $path = Join-Path $folder "$Package/$File"
            if (Test-Path -LiteralPath $path -PathType Leaf) {
                Copy-Item -LiteralPath $path -Destination "$publish/ThirdParty/$Name"
                return
            }
        }
        throw "Missing notice $Package/$File"
    }
    [void](New-Item -ItemType Directory -Path "$publish/ThirdParty" -Force)
    Copy-Item -Path 'samples/Duxel.Gallery/ThirdParty/*.txt' -Destination "$publish/ThirdParty"
    Copy-Item -LiteralPath 'src/Duxel.Dsl.Generator/YamlDotNet.LICENSE.txt' -Destination "$publish/ThirdParty"
    $material = New-Item -ItemType Directory -Path "$publish/ThirdParty/Material3"
    Copy-Item -LiteralPath 'src/Duxel.Material3/ThirdParty/AndroidX-LICENSE.txt' -Destination $material
    $sources = New-Item -ItemType Directory -Path "$material/Hyphenation"
    Get-ChildItem -LiteralPath 'src/Duxel.Material3/ThirdParty/Hyphenation' |
        Where-Object Name -ne 'Dictionaries' | Copy-Item -Destination $sources -Recurse
    $packages = $assets.libraries.Keys
    Copy-GalleryNotice ($packages -like 'Clipper2/*') 'License.txt' 'Clipper2-LICENSE.txt'
    Copy-GalleryNotice ($packages -like 'System.IO.Hashing/*') 'THIRD-PARTY-NOTICES.TXT' 'System.IO.Hashing-NOTICES.txt'
    Copy-GalleryNotice "$($runtime.name)/$runtimeVersion" 'LICENSE.TXT' 'DotNet-LICENSE.txt'
    Copy-GalleryNotice "$($runtime.name)/$runtimeVersion" 'THIRD-PARTY-NOTICES.TXT' 'DotNet-NOTICES.txt'

    $archive = [IO.Compression.ZipFile]::Open("$zip.partial", [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in (Get-ChildItem -LiteralPath $publish -Recurse -File | Sort-Object FullName)) {
            if ($file.Extension -eq '.pdb') { continue }
            $path = [IO.Path]::GetRelativePath($publish, $file.FullName).Replace('\','/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, $file.FullName, $path, [IO.Compression.CompressionLevel]::SmallestSize)
        }
    } finally {
        $archive.Dispose()
    }
    Rename-Item -LiteralPath "$zip.partial" -NewName $name
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
    Get-Item -LiteralPath $zip, "$zip.sha256"
} finally {
    Pop-Location
}
