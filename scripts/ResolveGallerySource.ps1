function Get-GallerySourceInputs {
    @('samples/Duxel.Gallery', 'samples/Duxel.Gallery.Linux', 'samples/Duxel.Gallery.ReferenceGenerator',
      'src', 'samples/Shared/Demo*.cs', 'samples/Shared/MaterialSphere.cs',
      'samples/Duxel.Material3.Sample/DemoWidgetSet.cs', 'samples/Duxel.Material3.Sample/Custom*Viewport.duxel',
      'tests/Duxel.Svg.Managed.Tests/Fixtures/Browser', 'tests/Duxel.Rendering.Tests', 'tests/GalleryMessageBarVerification.cs',
      'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props', 'global.json', '.editorconfig')
}

function Get-GalleryCacheRoot {
    param([string]$Source, [string]$BuildId)
    if (!$BuildId) { return Join-Path $Source 'artifacts/gallery-launcher' }
    if ($BuildId -notmatch '^[a-zA-Z0-9][a-zA-Z0-9_-]{0,47}\z') { throw 'Invalid Gallery build ID.' }
    Join-Path $Source "artifacts/gallery-launcher-$BuildId"
}

function Resolve-GallerySource {
    param([string]$LauncherRoot, [string]$SourceRoot)

    $galleryInputs = @(Get-GallerySourceInputs)
    if (!$PSBoundParameters.ContainsKey('SourceRoot')) {
        $SourceRoot = $LauncherRoot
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
        $revision += ' + local edits'
    }
    [pscustomobject]@{ Path = $source; Revision = $revision }
}
