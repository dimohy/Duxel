# Requires a Vulkan SDK with GL_NV_cooperative_vector (tested with SDK 1.4.363.0). The ordinary mesh pipeline never executes the material decoder.
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '../src/Duxel.Vulkan/Shaders')
try {
    function Build-DuxelMeshShader([string]$Source, [string]$Target, [string[]]$Defines = @()) {
        glslangValidator -V --target-env vulkan1.2 @Defines $Source -o $Target
        if ($LASTEXITCODE) { throw "Compilation failed for $Target" }
        spirv-val --target-env vulkan1.2 $Target
        if ($LASTEXITCODE) { throw "Invalid SPIR-V in $Target" }
    }
    foreach ($source in 'mesh.vert','mesh.frag','mesh_shadow.vert','mesh_shadow.frag','mesh_post.vert','mesh_post.frag') {
        Build-DuxelMeshShader $source "$source.spv"
    }
    Build-DuxelMeshShader mesh.frag mesh_light.frag.spv -Defines '-DDUXEL_LIGHT_GRID'
    foreach ($light in $false,$true) {
        $name = $light ? '_light' : ''
        $defines = $light ? @('-DDUXEL_MATERIAL','-DDUXEL_LIGHT_GRID') : @('-DDUXEL_MATERIAL')
        Build-DuxelMeshShader mesh.frag "mesh_maps$name.frag.spv" -Defines $defines
        foreach ($width in 16,32) {
            Build-DuxelMeshShader mesh.frag "mesh_tsnc$width$name.frag.spv" -Defines ($defines + "-DTSNC_WIDTH=$width")
            Build-DuxelMeshShader mesh.frag "mesh_tsnc$($width)_nv$name.frag.spv" -Defines ($defines + "-DTSNC_WIDTH=$width" + '-DTSNC_COOPERATIVE')
        }
    }
} finally {
    Pop-Location
}
