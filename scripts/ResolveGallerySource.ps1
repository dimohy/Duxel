function Get-GallerySourceInputs {
    @('samples/Duxel.Gallery', 'samples/Duxel.Gallery.Linux', 'samples/Duxel.Scenes', 'src',
      'tests/Duxel.Svg.Managed.Tests/Fixtures/Browser', 'tests/Duxel.Rendering.Tests',
      'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props', 'global.json', '.editorconfig')
}

function Find-LatestGallerySource {
    param([string]$LauncherRoot, [string[]]$GalleryInputs)

    $launcherDrive = [IO.Path]::GetPathRoot($LauncherRoot)
    $worktrees = & git -C $LauncherRoot worktree list --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'Cannot list the Duxel worktrees.' }
    $candidates = foreach ($line in $worktrees) {
        if ($line.StartsWith('worktree ')) {
            $root = [IO.Path]::GetFullPath($line.Substring(9))
        }
        if (!$line.StartsWith('branch refs/heads/') -or [IO.Path]::GetPathRoot($root) -ne $launcherDrive -or
            !(Test-Path -LiteralPath (Join-Path $root 'samples/Duxel.Gallery/Duxel.Gallery.csproj') -PathType Leaf) -or
            !(Test-Path -LiteralPath (Join-Path $root 'samples/Duxel.Gallery.Linux/Duxel.Gallery.Linux.csproj') -PathType Leaf)) { continue }

        $stamp = & git -C $root log -1 --format=%ct HEAD -- @galleryInputs
        if ($LASTEXITCODE -ne 0 -or !$stamp) { throw "Cannot determine the latest Gallery commit in $root" }
        $updated = [DateTimeOffset]::FromUnixTimeSeconds([long]$stamp).UtcDateTime
        $changed = & git -C $root -c core.quotePath=false -c core.safecrlf=false diff --name-only --no-renames HEAD -- @galleryInputs
        if ($LASTEXITCODE -ne 0) { throw "Cannot check local Gallery changes in $root" }
        $untracked = & git -C $root -c core.quotePath=false ls-files --others --exclude-standard -- @galleryInputs
        if ($LASTEXITCODE -ne 0) { throw "Cannot check new Gallery sources in $root" }
        foreach ($file in @($changed | Where-Object { $_ }) + @($untracked | Where-Object { $_ })) {
            # Source builds can refresh a lock file without changing the Gallery source.
            if ([IO.Path]::GetFileName($file) -eq 'packages.lock.json') { continue }
            $item = Get-Item -LiteralPath (Join-Path $root $file) -ErrorAction SilentlyContinue
            if ($item -and $item.LastWriteTimeUtc -gt $updated) { $updated = $item.LastWriteTimeUtc }
        }
        [pscustomobject]@{ Root = $root; Updated = $updated; Current = ($root -eq $LauncherRoot) }
    }
    $latest = $candidates | Sort-Object Updated, Current -Descending | Select-Object -First 1
    if (!$latest) { throw 'No active Gallery worktree found on the launcher drive. Specify -SourceRoot.' }
    $latest.Root
}


function Resolve-GallerySource {
    param([string]$LauncherRoot, [string]$SourceRoot)

    $galleryInputs = @(Get-GallerySourceInputs)
    if (!$PSBoundParameters.ContainsKey('SourceRoot')) {
        $SourceRoot = Find-LatestGallerySource $LauncherRoot $galleryInputs
    }
    if ([string]::IsNullOrWhiteSpace($SourceRoot)) { throw 'Gallery source path is empty.' }
    $source = (Resolve-Path -LiteralPath ([IO.Path]::GetFullPath($SourceRoot, $LauncherRoot))).ProviderPath
    if ([IO.Path]::GetPathRoot($source) -ne [IO.Path]::GetPathRoot($LauncherRoot)) {
        throw "Gallery source must use the launcher drive: $source"
    }
    $revision = & git -C $source rev-parse --short HEAD
    if ($LASTEXITCODE -ne 0) { throw "Cannot identify the Gallery source revision in $source" }
    $inputs = & git -C $source status --porcelain --untracked-files=all -- @galleryInputs
    if ($LASTEXITCODE -ne 0) { throw "Cannot check local Gallery changes in $source" }
    if ($inputs | Where-Object { $_ -notmatch '(?:/|\\)packages\.lock\.json"?$' } | Select-Object -First 1) {
        $revision += ' (includes uncommitted Gallery inputs)'
    }
    [pscustomobject]@{ Path = $source; Revision = $revision }
}
