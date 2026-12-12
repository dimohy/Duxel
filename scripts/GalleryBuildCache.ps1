function Get-GalleryContentKey {
    param([string]$Root, [string[]]$Files, [string[]]$Settings = @())

    $digest = [Security.Cryptography.IncrementalHash]::CreateHash([Security.Cryptography.HashAlgorithmName]::SHA256)
    try {
        foreach ($setting in $Settings) {
            $digest.AppendData([Text.Encoding]::UTF8.GetBytes($setting + [char]0))
        }
        foreach ($file in ($Files | Sort-Object -Unique -CaseSensitive)) {
            $relative = [IO.Path]::GetRelativePath($Root, $file)
            $digest.AppendData([Text.Encoding]::UTF8.GetBytes($relative + [char]0))
            if (![IO.File]::Exists($file)) {
                $digest.AppendData([byte[]]@(0))
                continue
            }
            $digest.AppendData([byte[]]@(1))
            $stream = [IO.File]::OpenRead($file)
            try { $digest.AppendData([Security.Cryptography.SHA256]::HashData($stream)) }
            finally { $stream.Dispose() }
        }
        [Convert]::ToHexString($digest.GetHashAndReset())
    }
    finally { $digest.Dispose() }
}

function Get-GallerySourceBuildKey {
    param([string]$Source, [string[]]$Settings, [string[]]$ExtraFiles = @())

    $inputs = @(Get-GallerySourceInputs)
    $entries = @(& git -C $Source ls-files -z --cached --others --exclude-standard -- @inputs)
    if ($LASTEXITCODE -ne 0) { throw "Cannot read Gallery build inputs in $Source" }
    $files = @(foreach ($entry in ($entries -join "`n").Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)) {
        [IO.Path]::GetFullPath($entry, $Source)
    })

    # Run ignored-file queries inside the input directories. Git otherwise walks unrelated ignored trees.
    $ignoredPatterns = @{
        'src' = @(':(glob)**/*.cs')
        'samples/Duxel.Gallery' = @(':(glob)**/*.cs', ':(glob)YamlExamples/*.duxel', ':(glob)Assets/**')
        'samples/Duxel.Gallery.ReferenceGenerator' = @(':(glob)**/*.cs')
        'samples/Duxel.Gallery.Linux' = @(':(glob)**/*.cs', ':(glob)Assets/**')
        'samples/Duxel.Scenes' = @(':(glob)**/*.cs')
        'tests/Duxel.Svg.Managed.Tests/Fixtures/Browser' = @('.')
    }
    $ignoredExclusions = @(':(exclude,glob)**/obj/**', ':(exclude,glob)**/bin/**', ':(exclude,glob)**/artifacts/**')
    $files += @(foreach ($inputDirectory in $ignoredPatterns.GetEnumerator()) {
        $path = Join-Path $Source $inputDirectory.Key
        if (!(Test-Path -LiteralPath $path -PathType Container)) { continue }
        $patterns = $inputDirectory.Value
        $ignored = @(& git -C $path ls-files -z --full-name --others --ignored --exclude-standard -- @patterns @ignoredExclusions)
        if ($LASTEXITCODE -ne 0) { throw "Cannot read ignored Gallery build inputs in $path" }
        foreach ($entry in ($ignored -join "`n").Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)) {
            [IO.Path]::GetFullPath($entry, $Source)
        }
    })
    # Repository-wide configuration can also come from outside the worktree.
    for ($parent = [IO.DirectoryInfo]::new($Source); $parent; $parent = $parent.Parent) {
        foreach ($name in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props', 'NuGet.Config') {
            $path = Join-Path $parent.FullName $name
            if ([IO.File]::Exists($path)) { $files += $path }
        }
    }
    Get-GalleryContentKey -Root $Source -Files ($files + $ExtraFiles) -Settings (@('GalleryBuildCache/1') + $Settings)
}

function Get-GalleryOutputKey {
    param([string]$Directory)
    $files = @(Get-ChildItem -LiteralPath $Directory -Recurse -File -Force | ForEach-Object FullName)
    Get-GalleryContentKey -Root $Directory -Files $files
}

function Remove-GalleryBuildDirectory {
    param([string]$Directory, [string]$Parent)

    if (!(Test-Path -LiteralPath $Directory)) { return }
    $item = Get-Item -LiteralPath $Directory -Force
    if (!$item.PSIsContainer -or $item.Parent.FullName -ne [IO.Path]::GetFullPath($Parent) -or
        ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-ChildItem -LiteralPath $Directory -Recurse -Force -Attributes ReparsePoint | Select-Object -First 1)) {
        throw "Unexpected Gallery cache path: $Directory"
    }
    for ($ancestor = $item.Parent; $ancestor; $ancestor = $ancestor.Parent) {
        if ($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Gallery cache parent is a link: $($ancestor.FullName)"
        }
    }
    Remove-Item -LiteralPath $item.FullName -Recurse -Force
}

function Copy-GalleryCachedBuild {
    param([string]$MutexPath, [string]$Output, [string]$Executable, [scriptblock]$GetInputKey,
          [scriptblock]$Build, [scriptblock]$CopyRuntime, [string]$DisplayName = 'Gallery')

    $mutexKey = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($MutexPath.ToUpperInvariant())))
    $mutex = [Threading.Mutex]::new($false, "Local\DuxelGalleryBuild-$mutexKey")
    $ownsMutex = $false
    try {
        try { $ownsMutex = $mutex.WaitOne() }
        catch [Threading.AbandonedMutexException] { $ownsMutex = $true }

        $stamp = "$Output.cache"
        $record = @(if ([IO.File]::Exists($stamp)) { [IO.File]::ReadAllLines($stamp) })
        $inputKey = & $GetInputKey
        if ($record.Count -eq 2 -and $record[0] -ceq $inputKey -and
            [IO.File]::Exists((Join-Path $Output $Executable)) -and
            $record[1] -ceq (Get-GalleryOutputKey $Output)) {
            $verifiedInputKey = & $GetInputKey
            if ($verifiedInputKey -ceq $inputKey) {
                & $CopyRuntime $Output
                Write-Host "$DisplayName - reusing build"
                return
            }
            $inputKey = $verifiedInputKey
        }

        Write-Host "$DisplayName - building"
        $parent = Split-Path -Parent $Output
        $null = [IO.Directory]::CreateDirectory($parent)
        for ($attempt = 0; $attempt -lt 2; $attempt++) {
            $stage = Join-Path $parent ('.gallery-' + [Guid]::NewGuid().ToString('N'))
            try {
                & $Build $stage
                if (![IO.File]::Exists((Join-Path $stage $Executable))) {
                    throw "Gallery build did not produce $Executable"
                }
                $outputKey = Get-GalleryOutputKey $stage
                $afterBuild = & $GetInputKey
                if ($afterBuild -cne $inputKey) {
                    $inputKey = $afterBuild
                    continue
                }
                if ([IO.File]::Exists($stamp)) { [IO.File]::Delete($stamp) }
                Remove-GalleryBuildDirectory -Directory $Output -Parent $parent
                [IO.Directory]::Move($stage, $Output)
                [IO.File]::WriteAllLines($stamp, [string[]]@($inputKey, $outputKey))

                & $CopyRuntime $Output
                return
            }
            finally {
                Remove-GalleryBuildDirectory -Directory $stage -Parent $parent
            }
        }
        throw 'Gallery inputs changed during both build attempts. Re-run after the changes finish.'
    }
    finally {
        if ($ownsMutex) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}
