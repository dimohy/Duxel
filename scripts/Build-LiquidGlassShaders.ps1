# Rebuild the checked-in translations only when editing the GLSL.
# Requires Vulkan SDK (glslangValidator + spirv-val) and naga or naga-wasi-cli 0.1.0.
[CmdletBinding()]
param([string]$Naga = "naga", [switch]$Check)
$ErrorActionPreference = "Stop"
$directory = Join-Path $PSScriptRoot "../src/Duxel.LiquidGlass/Shaders"
$stage = Join-Path $directory "../obj/glass-shaders"
New-Item -ItemType Directory -Path $stage -Force | Out-Null
$shared = Get-Content -LiteralPath "$directory/backdrop.glsl" -Raw
$utf8 = [Text.UTF8Encoding]::new($false)
Push-Location $stage
try {
    foreach ($name in "glass", "wave") {
        $source = $shared + "`n" + (Get-Content -LiteralPath "$directory/$name.glsl" -Raw)
        foreach ($api in "VK", "WGSL", "GL") {
            $prefix = if ($api -eq "GL") {
                "#version 300 es`nprecision highp float;`nprecision highp int;"
            } else { "#version 460`n#define DUXEL_$api" }
            [IO.File]::WriteAllText((Join-Path $PWD "$api.frag"), "$prefix`n$source", $utf8)
            if ($api -eq "GL") {
                glslangValidator "$api.frag"
                if ($LASTEXITCODE) { throw "WebGL 2 shader validation failed" }
            } else {
                glslangValidator -V --target-env vulkan1.2 -o "$api.spv" "$api.frag"
                if ($LASTEXITCODE) { throw "$api compilation failed" }
                spirv-val --target-env vulkan1.2 "$api.spv"
                if ($LASTEXITCODE) { throw "$api validation failed" }
            }
        }
        if ($Naga -match '\.m?js$') { node $Naga WGSL.spv glass.wgsl } else { & $Naga WGSL.spv glass.wgsl }
        if ($LASTEXITCODE) { throw "WebGPU translation failed" }
        $wgsl = ((Get-Content -LiteralPath glass.wgsl | ForEach-Object { $_.TrimEnd() }) -join "`n").TrimEnd() + "`n"
        [IO.File]::WriteAllText((Join-Path $PWD "glass.wgsl"),$wgsl,$utf8)
        if ($Check) {
            if ((Get-FileHash VK.spv).Hash -ne (Get-FileHash "$directory/$name.spv").Hash -or
                $wgsl -cne (Get-Content -LiteralPath "$directory/$name.wgsl" -Raw).ReplaceLineEndings("`n")) {
                throw "Regenerate the Liquid Glass $name shader."
            }
        } else {
            Copy-Item -LiteralPath VK.spv -Destination "$directory/$name.spv"
            Copy-Item -LiteralPath glass.wgsl -Destination "$directory/$name.wgsl"
        }
    }
} finally { Pop-Location }
