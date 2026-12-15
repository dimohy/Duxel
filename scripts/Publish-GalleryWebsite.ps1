#Requires -Version 7.4
<#
.SYNOPSIS
    Stage the Duxel homepage and its WebAssembly Gallery from a published wwwroot.
    Serve the result at the root of a site. Ship preview.html separately for offline use.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Gallery,
    [Parameter(Mandatory)][string] $OutputDirectory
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
$script = [regex]::Match($boot, '<script type="module">([\s\S]+?)</script>').Groups[1].Value
$hash = [Convert]::ToBase64String([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($script)))
if (!$script -or ![IO.File]::ReadAllText("$project/ops/Caddyfile").Contains("'sha256-$hash'")) {
    throw "Review the Gallery launcher and update the script-src hash in ops/Caddyfile (sha256-$hash)."
}

$version = ([xml](Get-Content -Raw -LiteralPath "$project/Directory.Build.props")).SelectSingleNode('//DuxelVersion').InnerText
$landing = [IO.File]::ReadAllText("$project/Website/index.html")
if (!$landing.Contains("releases/tag/v$version")) { throw 'Check the homepage release link.' }
[void][IO.Directory]::CreateDirectory($site)
foreach ($file in 'index.html','site.js','site.css','mark.svg','windmill.png','wind.png','inbox.ko.png','inbox.en.png','cafe.ko.png','cafe.en.png') {
    Copy-Item -LiteralPath "$project/Website/$file" -Destination $site
}
Copy-Item -LiteralPath "$project/LICENSE","$project/NOTICE" -Destination $site
Get-ChildItem -LiteralPath $root -File -Recurse | ForEach-Object {
    $name = [IO.Path]::GetRelativePath($root, $_.FullName).Replace('\','/')
    if ($name -match '^(?:index\.html|(?:duxel|_framework|fonts|ThirdParty)/[\w./-]+\.(?:css|js|wasm|otf|dat|assets|txt))(?:\.br|\.gz)?$') {
        $target = "$site/gallery/$name"
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        Copy-Item -LiteralPath $_.FullName -Destination $target
    } elseif ($name -ne 'preview.html') { throw "Unexpected browser output: $name" }
}
[pscustomobject]@{ Path = $site; Version = $version; LauncherHash = $hash }
