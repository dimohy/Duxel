#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$GraphicsBinary,
    [string]$BrowserRoot,
    [switch]$SkipVulkan,
    [switch]$RequireAll
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repo = Split-Path $PSScriptRoot -Parent
$out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if ((Test-Path -LiteralPath $out) -and (Get-ChildItem -LiteralPath $out -Force)) {
    throw 'Use an empty directory for rendering results.'
}
[void][IO.Directory]::CreateDirectory($out)
$results = [Collections.Generic.List[object]]::new()

function Test-RenderCase([string]$Name, [scriptblock]$Run, [string]$Skip) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $status = 'passed'
    $count = $null
    $reason = $Skip
    if ($Skip) { $status = 'skipped' }
    else {
        try {
            $count = & $Run
            if ($count -isnot [int] -or $count -lt 1) { throw "Missing results for $Name." }
        }
        catch { $status = 'failed'; $reason = $_.Exception.Message; $count = $null }
    }
    $results.Add([ordered]@{ name=$Name; status=$status; checks=$count; reason=$reason; elapsedMs=$watch.ElapsedMilliseconds })
    Write-Host "$Name $status $count $reason"
}

Test-RenderCase 'browser' {
    $cases = @(Get-ChildItem "$repo/tests/Duxel.Browser.Tests" -Filter '*.Tests.mjs' -File | Sort-Object Name)
    foreach ($name in 'FrameRate','GeometryStreams','MeshScenes','WebGlErrors','WebGlStreams','WebGpuTargets') {
        if ($cases.Name -cnotcontains "$name.Tests.mjs") { throw "Missing browser suite $name." }
    }
    $paths = $cases.FullName
    node --test --test-reporter=tap @paths *> "$out/browser.log"
    $tap = Get-Content "$out/browser.log" -Raw
    if ($tap -notmatch '(?m)^# fail 0\s*$' -or $tap -notmatch '(?m)^# skipped 0\s*$' -or
        $tap -notmatch '(?m)^# pass (\d+)\s*$') { throw 'Incomplete browser test run. See browser.log.' }
    [int]$Matches[1]
}

$graphicsUnavailable = if (!$GraphicsBinary) { 'Pass -GraphicsBinary with the Release Duxel.Graphics.Tests.dll.' }
Test-RenderCase 'scheduling' {
    dotnet $GraphicsBinary "$out/scheduling" scheduling-only *> "$out/scheduling.log"
    $r = Get-Content "$out/scheduling/result.json" -Raw | ConvertFrom-Json
    if ($r.Order -ne 'scheduling-only' -or $r.Passed -ne $r.Checks.Count) { throw 'Incomplete scheduling results.' }
    [int]$r.Passed
} $graphicsUnavailable

$skipPixels = if ($SkipVulkan) { 'Vulkan disabled by -SkipVulkan.' } else { $graphicsUnavailable }
Test-RenderCase 'vulkan-pixels' {
    dotnet $GraphicsBinary "$out/pixels" presentation-reuse 3 *> "$out/pixels.log"
    $r = Get-Content "$out/pixels/result.json" -Raw | ConvertFrom-Json
    if (!$r.Completed -or $r.Failure -or $r.FrameSlots -ne 3 -or $r.Passed -ne $r.Checks.Count) {
        throw 'Presentation reuse did not complete.'
    }
    foreach ($msaa in 1,4) {
        $pairs = @($r.Pairs | Where-Object { $_.Name -match "^msaa$msaa-async-\d+$" })
        $cadence = @($r.Checks -match "^msaa$msaa-async-\d+ reference pixels visibly follow the independent16/3 cadence$")
        if ($pairs.Count -ne 64 -or $cadence.Count -ne 63 -or
            @(0..63 | Where-Object { "msaa$msaa-async-$_" -notin $pairs.Name }).Count -or
            ($pairs | Where-Object { $_.ControlSha256 -notmatch '^[0-9a-f]{64}$' -or $_.ControlSha256 -ne $_.CandidateSha256 })) {
            throw "Missing or different 16/3 cadence pixels for MSAA $msaa."
        }
    }
    [int]$r.Passed
} $skipPixels

$skipBrowser = if (!$BrowserRoot) { 'Pass -BrowserRoot with the published browser memory test wwwroot.' }
Test-RenderCase 'mesh-deadline' {
    node "$repo/tests/Duxel.Browser.Memory.Tests/Test-BrowserMemory.cjs" $BrowserRoot --deadline *> "$out/deadline.log"
    $log = Get-Content "$out/deadline.log" -Raw
    foreach ($api in 'webgl2','webgpu') {
        if ($log -notmatch "(?m)^pass $api deadline ") { throw "No mesh release evidence for $api." }
    }
    2
} $skipBrowser

$results | ConvertTo-Json -Depth 4 | Set-Content "$out/results.json" -Encoding utf8NoBOM
if ($results.status -contains 'failed' -or ($RequireAll -and $results.status -contains 'skipped')) {
    throw "Rendering checks incomplete. See $out/results.json."
}
