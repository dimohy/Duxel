# Regenerate shared programs on a development machine with the Vulkan SDK.
# The macOS host compiles the packaged Metal source and needs no shader tools.
[CmdletBinding()]
param([switch]$Check)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../src')).Path
$metal = Join-Path $root 'Duxel.Metal/Shaders'
$glass = Join-Path $root 'Duxel.LiquidGlass/Shaders'
$stage = Join-Path $root 'Duxel.Metal/obj/metal-shaders'
$null = New-Item -ItemType Directory -Force -Path $stage
$utf8 = [Text.UTF8Encoding]::new($false)

function ConvertTo-DuxelMetal([string]$SourcePath, [string]$OutputPath, [string]$Label) {
    $result = Join-Path $stage 'result.metal'
    $options = @()
    if ($Label -like '*.vert.spv') { $options += '--flip-vert-y' }
    if ($Label -like 'mesh*.frag') { $options += '--msl-decoration-binding' }
    spirv-cross $SourcePath --msl --msl-version 30000 --output $result @options
    if ($LASTEXITCODE) { throw "Metal translation failed for $Label" }
    $body = ((Get-Content -LiteralPath $result | ForEach-Object { $_.TrimEnd() }) -join "`n").TrimEnd()
    if ($Label -like 'mesh*.frag' -and (!$body.Contains('textures [[texture(0)]]') -or
        ($body.Contains('volumes [[') -and !$body.Contains('volumes [[texture(5)]]')))) {
        throw "Unexpected mesh texture layout in $OutputPath"
    }
    $text = "// Generated from $Label by scripts/Build-MetalShaders.ps1.`n$body`n"
    if ($Check) {
        if ($text -cne [IO.File]::ReadAllText($OutputPath).ReplaceLineEndings("`n")) {
            throw "Regenerate $OutputPath"
        }
    } else {
        [IO.File]::WriteAllText($OutputPath, $text, $utf8)
    }
}

$programs = [ordered]@{
    Vector = 'vector_scene.comp.spv'
    Stroke = 'vector_stroke.comp.spv'
    Blur = 'vector_blur.comp.spv'
    Particles = 'particles.comp.spv'
    MeshVertex = 'mesh.vert.spv'
    ShadowVertex = 'mesh_shadow.vert.spv'
    PostVertex = 'mesh_post.vert.spv'
}
foreach ($entry in $programs.GetEnumerator()) {
    $source = Join-Path "$root/Duxel.Vulkan/Shaders" $entry.Value
    ConvertTo-DuxelMetal $source "$metal/$($entry.Key).metal" $entry.Value
}

# Metal binds a batch's four material textures, one shadow map and six light
# volumes directly. Compile the shared GLSL with those fixed descriptor counts.
$vk = "$root/Duxel.Vulkan/Shaders"
$light = [IO.File]::ReadAllText("$vk/mesh_light.glsl").Replace('binding = 0) uniform sampler3D volumes[]',
    'binding = 5) uniform sampler3D volumes[6]')
[IO.File]::WriteAllText("$stage/mesh_light.glsl", $light, $utf8)
foreach ($file in 'mesh', 'mesh_shadow', 'mesh_post') {
    $body = [IO.File]::ReadAllText("$vk/$file.frag").Replace('sampler2D textures[]', 'sampler2D textures[5]')
    if ($file -eq 'mesh_shadow') {
        # A color attachment makes the unfiltered depth available to the shared
        # sampler2D shadow comparison code. Depth testing still uses Depth32Float.
        $body = $body.Replace('void main()', "layout(location=0) out float depth;`nvoid main()")
        $body = $body.TrimEnd().TrimEnd('}') + "    depth = gl_FragCoord.z;`n}"
    }
    [IO.File]::WriteAllText("$stage/$file.frag", $body, $utf8)
}
$variants = [ordered]@{
    ShadowFragment = @('mesh_shadow')
    PostFragment = @('mesh_post')
    Mesh = @('mesh')
    MeshMaps = @('mesh', '-DDUXEL_MATERIAL')
    MeshTsnc16 = @('mesh', '-DDUXEL_MATERIAL', '-DTSNC_WIDTH=16')
    MeshTsnc32 = @('mesh', '-DDUXEL_MATERIAL', '-DTSNC_WIDTH=32')
}
foreach ($entry in $variants.GetEnumerator()) {
    $file = $entry.Value[0]
    foreach ($lights in $false,$true) {
        if ($lights -and $file -ne 'mesh') { continue }
        $defines = @($entry.Value | Select-Object -Skip 1)
        $name = $entry.Key
        if ($lights) { $defines += '-DDUXEL_LIGHT_GRID'; $name += 'Light' }
        glslangValidator -V --target-env vulkan1.2 "-I$vk" @defines -o "$stage/$name.spv" "$stage/$file.frag"
        if ($LASTEXITCODE) { throw "Failed to compile $name" }
        spirv-val --target-env vulkan1.2 "$stage/$name.spv"
        if ($LASTEXITCODE) { throw "Invalid shader for $name" }
        ConvertTo-DuxelMetal "$stage/$name.spv" "$metal/$name.metal" "$file.frag"
    }
}
# Use the same binding layout as WebGPU (one texture, one sampler and the uniform block).
$header = [IO.File]::ReadAllText("$glass/backdrop.glsl")
foreach ($name in 'glass', 'wave') {
    $body = [IO.File]::ReadAllText("$glass/$name.glsl")
    $source = Join-Path $stage "$name.frag"
    [IO.File]::WriteAllText($source, "#version 460`n#define DUXEL_WGSL`n$header`n$body", $utf8)
    glslangValidator -V --target-env vulkan1.2 -o "$source.spv" $source
    if ($LASTEXITCODE) { throw "Failed to compile $name" }
    spirv-val --target-env vulkan1.2 "$source.spv"
    if ($LASTEXITCODE) { throw "Invalid shader for $name" }
    ConvertTo-DuxelMetal "$source.spv" "$glass/$name.metal" "backdrop.glsl and $name.glsl"
}
