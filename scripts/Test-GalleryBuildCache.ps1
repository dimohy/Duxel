[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ResolveGallerySource.ps1')
. (Join-Path $PSScriptRoot 'GalleryBuildCache.ps1')

$fixture = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $fixture) { throw "Use a fresh test directory: $fixture" }
$source = Join-Path $fixture 'source'
$null = [IO.Directory]::CreateDirectory((Join-Path $source 'src'))
git -C $source init --quiet
if ($LASTEXITCODE -ne 0) { throw 'Could not create test repository' }
$inputFile = Join-Path $source 'src/draw.cs'
[IO.File]::WriteAllText($inputFile, 'first')
git -C $source add -- src/draw.cs
if ($LASTEXITCODE -ne 0) { throw 'Could not track test input' }

$cache = Join-Path $fixture 'cache'
$output = Join-Path $cache 'publish'
$script:builds = 0
$script:launches = 0
$script:mode = 'initial SDK'
$script:behavior = 'normal'
$script:launched = ''
function Start-TestBuild {
    Copy-GalleryCachedBuild -MutexPath $cache -Output $output -Executable 'gallery.exe' -GetInputKey {
        Get-GallerySourceBuildKey -Source $source -Settings $script:mode
    } -Build {
        param($stage)
        $script:builds++
        $null = [IO.Directory]::CreateDirectory($stage)
        [IO.File]::WriteAllText((Join-Path $stage 'gallery.exe'), [IO.File]::ReadAllText($inputFile))
        [IO.File]::WriteAllText((Join-Path $stage 'asset.txt'), 'present')
        if ($script:behavior -eq 'fail') { throw 'Deliberate build failure' }
        if ($script:behavior -eq 'edit during build') {
            [IO.File]::WriteAllText($inputFile, 'latest')
            $script:behavior = 'normal'
        }
    } -CopyRuntime {
        param($built)
        $script:launches++
        $script:launched = [IO.File]::ReadAllText((Join-Path $built 'gallery.exe'))
    }
}
function Assert-State($expectedBuilds, $expectedLaunches, $expectedContents, $test) {
    if ($script:builds -ne $expectedBuilds -or $script:launches -ne $expectedLaunches -or
        $script:launched -cne $expectedContents) {
        throw "$test (builds=$script:builds, launches=$script:launches, contents=$script:launched)"
    }
    Write-Host "PASS $test"
}

Start-TestBuild
Start-TestBuild
Assert-State 1 2 'first' 'Unchanged source reuses a successful build'
$timestamp = [IO.File]::GetLastWriteTimeUtc($inputFile)
[IO.File]::WriteAllText($inputFile, 'other')
[IO.File]::SetLastWriteTimeUtc($inputFile, $timestamp)
Start-TestBuild
Assert-State 2 3 'other' 'Same-length edit with original timestamp is built'
Move-Item -LiteralPath (Join-Path $output 'asset.txt') -Destination (Join-Path $fixture 'removed-asset.txt')
Start-TestBuild
Assert-State 3 4 'other' 'Missing output asset invalidates build'
$script:mode = 'updated SDK'
Start-TestBuild
Assert-State 4 5 'other' 'Changed build settings invalidate build'
$script:behavior = 'edit during build'
[IO.File]::WriteAllText($inputFile, 'during')
Start-TestBuild
Assert-State 6 6 'latest' 'An edit during a build is rebuilt before launch'
$script:behavior = 'fail'
[IO.File]::WriteAllText($inputFile, 'failing')
try {
    Start-TestBuild
    throw 'Build failure was ignored'
}
catch {
    if ($_.Exception.Message -ne 'Deliberate build failure') { throw }
}
Assert-State 7 6 'latest' 'A failed build never launches the old result'

$script:behavior = 'normal'
[IO.File]::WriteAllText($inputFile, 'latest')
Start-TestBuild
Assert-State 7 7 'latest' 'Restoring the exact successful input can reuse its build'
[IO.File]::WriteAllText((Join-Path $source '.git/info/exclude'), "*.tmp.cs`n")
$ignored = Join-Path $source 'src/extra.tmp.cs'
[IO.File]::WriteAllText($ignored, 'ignored source')
Start-TestBuild
Assert-State 8 8 'latest' 'New ignored C# included by MSBuild invalidates build'
Move-Item -LiteralPath $ignored -Destination (Join-Path $fixture 'removed-source.tmp.cs')
Start-TestBuild
Assert-State 9 9 'latest' 'Removing an input also invalidates build'
