#Requires -Version 7.4
<#
.SYNOPSIS
    Stage the Duxel homepage and its WebAssembly Gallery from a published wwwroot.
    Serve the result at the root of a site. Ship preview.html separately for offline use.
.PARAMETER Preview
    Check the homepage link against both public Gallery launchers when staging an unpublished build locally.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Gallery,
    [Parameter(Mandatory)][string] $OutputDirectory,
    [switch] $Preview
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$project = Split-Path -Parent $PSScriptRoot
$root = (Resolve-Path -LiteralPath $Gallery).Path
$site = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $site) { throw 'Choose a new site directory.' }

foreach ($file in 'index.html','_framework/dotnet.js','_framework/dotnet.native.wasm','_framework/duxel.assets','duxel/webgpu.js','duxel/webgl.js','fonts/NotoSansCJKsc-Regular.otf') {
    if (!(Get-Item -LiteralPath "$root/$file").Length) { throw "Missing Gallery asset $file" }
}
$boot = [IO.File]::ReadAllText("$root/index.html").Replace("`r`n","`n")
$exports = [IO.File]::ReadAllText("$root/_framework/dotnet.js")
if ($exports -notmatch '"GallerySite":\["Weather"\]' -or $exports -match '"(?:Pages|Select|Selection|Semantics)"' -or
    $boot.Contains('window.gallery') -or [IO.File]::ReadAllText("$root/duxel/duxel.js").Contains('host.Semantics(')) {
    throw 'Use a production Gallery publish without verification controls.'
}

# Serve the same startup module as a same-origin file under the site CSP.
# Keep the inline module in the original standalone preview for local use.
$modules = [regex]::Matches($boot, '<script type="module">([\s\S]+?)</script>')
if ($modules.Count -ne 1) { throw 'Expected a single Gallery startup module.' }
$script = $modules[0].Groups[1].Value
$hash = [Convert]::ToBase64String([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($script)))
$boot = $boot.Replace($modules[0].Value, '<script type="module" src="./launch.js"></script>')

$version = ([xml](Get-Content -Raw -LiteralPath "$project/Directory.Build.props")).SelectSingleNode('//DuxelVersion').InnerText
$packageVersion = $version
if ($Preview) {
    $windows = [IO.File]::ReadAllText("$project/samples/fba/duxel_gallery.cs")
    $linux = [IO.File]::ReadAllText("$project/samples/fba/duxel_gallery_linux.cs")
    if ($windows -cnotmatch '(?m)^#:package Duxel\.Gallery@(\d+\.\d+\.\d+)\r?$') {
        throw 'Check the public Windows Gallery launcher.'
    }
    $packageVersion = $Matches[1]
    if ($linux -cnotmatch ('(?m)^#:package Duxel\.Gallery\.Linux@' + [regex]::Escape($packageVersion) + '\r?$')) {
        throw 'The two public Gallery launchers must reference the same package version.'
    }
}
$landing = [IO.File]::ReadAllText("$project/Website/index.html")
if (!$landing.Contains("https://www.nuget.org/packages/Duxel.Gallery/$packageVersion`">Duxel v$packageVersion ")) {
    throw 'Check the Gallery package link and version on the homepage.'
}

# Mirror Gallery.Materials.targets. Each GPU selects its own file on demand.
$textures = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($source in Get-ChildItem -LiteralPath "$project/samples/Duxel.Gallery/Materials" -File -Filter '*.ktx2') {
    $name = "resources/Materials.$($source.Name)"
    [void]$textures.Add($name)
    if (!$source.Length -or !(Test-Path -LiteralPath "$root/$name" -PathType Leaf) -or
        (Get-FileHash -LiteralPath "$root/$name").Hash -ne (Get-FileHash -LiteralPath $source.FullName).Hash) {
        throw "Missing or stale Gallery texture: $name"
    }
}
foreach ($file in Get-ChildItem -LiteralPath "$root/resources" -File -Recurse) {
    $name = [IO.Path]::GetRelativePath($root, $file.FullName).Replace('\','/')
    if (!$textures.Contains($name)) { throw "Unexpected Gallery resource: $name" }
}
[void][IO.Directory]::CreateDirectory($site)
foreach ($file in 'index.html','site.js','site.css','mark.svg','windmill.png','windmill-poster.js','wind.png','inbox.ko.png','inbox.en.png','cafe.ko.png','cafe.en.png') {
    Copy-Item -LiteralPath "$project/Website/$file" -Destination $site
}
Copy-Item -LiteralPath "$project/LICENSE","$project/NOTICE" -Destination $site
Get-ChildItem -LiteralPath $root -File -Recurse | ForEach-Object {
    $name = [IO.Path]::GetRelativePath($root, $_.FullName).Replace('\','/')
    if ($name -match '^index\.html(?:\.br|\.gz)?$') { return }
    if ($textures.Contains($name) -or $name -match '^(?:(?:duxel|_framework|fonts|ThirdParty)/[\w./-]+\.(?:css|js|wasm|otf|dat|assets|txt))(?:\.br|\.gz)?$') {
        $target = "$site/gallery/$name"
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        Copy-Item -LiteralPath $_.FullName -Destination $target
    } elseif ($name -ne 'preview.html') { throw "Unexpected browser output: $name" }
}
[IO.File]::WriteAllText("$site/gallery/index.html", $boot)
[IO.File]::WriteAllText("$site/gallery/launch.js", $script)
[pscustomobject]@{ Path = $site; Version = $version; PackageVersion = $packageVersion; LauncherHash = $hash }
