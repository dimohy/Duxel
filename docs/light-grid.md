# Light a 3D world with a grid of cells

[한국어](light-grid.ko.md) · [Draw meshes](game.md#draw-meshes-or-capture-a-frame) · [Rendering](rendering.md) · [Guide index](README.md)

A world built from blocks often keeps the light of lamps and rooms in its vertex colors. A new lamp then repaints every mesh around it, and dusk repaints all of them. From 0.7.2, a [UiLightGrid](../src/Duxel.Core/UiLightGrid.cs) holds this light in cells around the viewer instead. Vulkan, WebGPU and WebGL 2 read the cells for every lit pixel. A new lamp changes only the cells near it. Dusk, weather and the strength of the lamps are settings of the frame and change no cell.

Duxel stores, uploads and applies the light. Your app decides how the light of a lamp spreads through the cells, for example with a search through neighboring blocks.

![A yard at dusk with lanterns that light the ground, the house and the trees](images/gallery-light-grid.png)

To try it, open **Rendering APIs → Rendering experiments → Light grid** in the Gallery. Place lanterns in the yard and change the time of day. The line below the scene shows how much light a new lantern sends to the GPU, and that the time of day sends none. [LanternYard.cs](../samples/Shared/LanternYard.cs) is the complete scene, including the spread of the light.

## Give a scene a grid

1. Create one `UiLightGrid` for the world and keep it. The default grid has two levels. The near one covers the surroundings with 96 × 32 × 96 cells of 0.5 units, the far one continues with as many cells of 2 units.
2. When the viewer moves, call `Follow` for both levels. It returns up to three boxes of cells that have just come into reach. Write their light.
3. When a lamp or a wall changes, write the cells that it reaches.
4. Set `LightGrid` on the layer of the scene in every frame.

```csharp
private readonly UiLightGrid _light = new();
private readonly UiCellBox3D[] _entered = new UiCellBox3D[3];
private UiLightCell[] _cells = [];

private void Follow(Vector3 viewer)
{
    for (int level = 0; level < _light.LevelCount; level++)
    {
        var cell = viewer / _light.Level(level).CellSize;
        var center = new UiCell3D((int)MathF.Floor(cell.X), (int)MathF.Floor(cell.Y), (int)MathF.Floor(cell.Z));
        int count = _light.Follow(level, center, _entered);
        for (int i = 0; i < count; i++) Write(level, _entered[i]);
    }
}

private void Write(int level, UiCellBox3D box)
{
    float size = _light.Level(level).CellSize;
    int count = box.Size.X * box.Size.Y * box.Size.Z, i = 0;
    if (_cells.Length < count) _cells = new UiLightCell[count];
    for (int z = 0; z < box.Size.Z; z++)
    for (int y = 0; y < box.Size.Y; y++)
    for (int x = 0; x < box.Size.X; x++)
        _cells[i++] = LightAt(new Vector3(box.First.X + x + .5f, box.First.Y + y + .5f, box.First.Z + z + .5f) * size);
    _light.Write(level, box, _cells.AsSpan(0, count));
}

// One warm lamp in the open. A real world also asks which walls stand between the lamp and the cell.
private UiLightCell LightAt(Vector3 place)
{
    if (IsWall(place)) return default;
    var toLamp = _lamp - place;
    float distance = MathF.Max(toLamp.Length(), .01f);
    float level = 2.2f / (1 + .55f * distance * distance);
    return new(new Vector3(1, .7f, .4f) * level, Open: 1, toLamp / distance, Sky: 1);
}
```

Then pass the grid to the layer that draws the meshes. With Duxel.Game 0.7.3, set `Lighting3D.LightGrid` instead and `MeshBatch` does the rest.

```csharp
var light = new UiLightGridView(_light)
{
    Center = viewer,
    Strength = evening,
    SkyColor = new(.8f, .92f, 1.25f),
    IndoorColor = new(.07f, .075f, .09f)
};
var scene = new UiLayer3D(Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1, LightGrid = light };
```

A layer without a grid looks exactly as before and uses the same shaders. `UiMeshShader.Unlit` instances keep their own color, so use them for the glass of a lamp.

## Fill a cell

| Value | Meaning |
| --- | --- |
| `Light` | The light of all lamps at full strength, as a color. A white surface that faces the lamps shows this color up to about 0.6. The renderer bends brighter light towards `Ceiling`, so 1 shows as 0.87. Sums above 1 are welcome. |
| `Open` | 1 for air and 0 for a wall. `default` is a wall, and also a cell without a value. |
| `Direction` | The mean direction towards the light. Length 1 for one lamp, 0 for light from all sides. |
| `Sky` | The visible share of the sky, 0 to 1. The sun shines in full from a quarter upwards and not at all below a sixteenth. |
| `Steady` | The part of the largest channel of `Light` that does not wait for the evening, such as a hearth or a cave lamp. |

Multiply `Light`, `Direction`, `Sky` and `Steady` by `Open` before you store them. The mean of 4 × 4 × 4 near cells is then the right value for the far cell around them.

- **Several lamps in one cell.** Let `L` be the light of each lamp and `d` the direction towards it. Add up `P = Σ L` and take the mean direction `D = Σ (brightness of L · d) / Σ brightness of L`. Between two lamps `D` gets short, and both sides of a wall there would show the whole sum `P`. Scale the light with `s = m + (1 − m)(1 − 0.75 · Shape)`, where `m` is the length of `D`, and store `P · s`. Scale `Steady` with the same `s`.
- **Walls thinner than a cell.** A cell that such a wall cuts belongs to both sides and would carry light through it. Store the values of its open part times 1/16, including `Open`.
- **Rooms.** Store a small `Sky` in rooms and tunnels and set `IndoorColor` for their basic light. Near a door or window, let `Sky` fall off over a few cells.
- **Large sums of light.** Store the plain sum. Do not limit it yourself, because the renderer applies `Strength` first.

## Settings of a frame

| Setting | Use |
| --- | --- |
| `Strength`, `SteadyStrength` | Factors of the stored light and of its steady part. Raise `Strength` in the evening. |
| `SkyColor`, `IndoorColor` | `SkyColor` multiplies the ambient light of the view where the sky is visible. `IndoorColor` replaces it where it is not. |
| `Center` | The point that `Follow` gets, in the space of the instance transforms. The levels then blend around it and the steps of the windows stay invisible. |
| `Origin`, `OriginCell` | Where the lowest corner of one near cell lies in the space of the instance transforms. Set them if the world moves around the camera or starts far from zero. |
| `Offset` | How far in front of a surface its light is read, in cells. More than 0.5 can reach through a thin wall. |
| `Shape` | How much darker a surface is that faces away from the light. |
| `Ceiling`, `Dimming` | Lamps fill up to about `Ceiling`. `Dimming` lets strong lamps push back the light of the sky instead of adding to it. |

Colored evening light belongs in `SkyColor` and in the light color of the view. The meshes keep the plain colors of their materials.

## Move and change

- `Follow` moves a window in whole cells. With `slack: 3`, small steps back and forth change nothing. A low level follows sooner, because `slack` counts along each axis only up to an eighth of the cells minus one: 3 of 32 cells, 1 of 16. Cells that stay in the window keep their values and are not uploaded again.
- A level fades out over its outer cells and the next one takes over. The border takes up to four cells, and `slack + 1` more if you set `Center`. With the default slack, a level that is 32 cells high keeps its full light up to 9 cells above and below the viewer. Choose the size so that floors and ceilings lie inside.
- Write the nearest boxes first after a jump. Cells without a value count as walls, and a surface without any value near it reads the far level or open country.
- `Write` and `Fill` may run on another thread. They ignore cells that have left the window by then. Your app has to put its own writes in order.
- Equal values are not uploaded again. To change only the lamps of a box, `Read` it, replace the light and write it back.
- Read `UiRendererFrameMetrics.MeshLightUploadBytes` to see what a frame uploaded. An unchanged grid uploads nothing.
- Call `Dispose` when you leave a world. The renderers then free their copies.

## Reflect light once in a small room

Duxel 0.7.17 includes [`UiLightGrid.Bounce`](../src/Duxel.Core/UiLightGrid.Bounce.cs). Supply a box of direct cells and a separate output buffer in the same order as `Write`. Each `UiDiffusePatch` describes a wall cell, its inward normal, the direct light reaching it, its matte color in linear RGB and its area in square cells. Include incidence and any shadowing in the incoming light. Apply the wall color only through the patch's albedo.

```csharp
UiDiffusePatch wall = new(wallCell, Vector3.UnitX, incoming, new(1, .2f, .1f));
UiLightGrid.Bounce(room, direct, [wall], 6, output);
grid.Write(0, room, output);
```

The radius is in cells. A cell with `Open <= 1f / 16` blocks a ray, including at a shared edge. Rebuild from direct light after moving the lamp or closing a door. Feeding the previous output back in would accumulate light. Include blockers and sources within the radius when calculating a tile. A brightness change alone can use `UiLightGridView`. The existing cell format combines the contributions into one color and one steady fraction. See the [doorway checks](../tests/Duxel.Graphics.Tests/MeshLightGridTests.cs).

## Cost and limits

A cell takes 14 bytes, once in main memory and once on the GPU. Both default levels together need 8.3 MB. When the near level moves by one cell, it uploads 172 KB for a step to the side and 516 KB for a step up or down, because changes travel in blocks of 4 × 4 × 4 cells. A larger `slack` avoids these uploads for small jumps. On stairs it only delays them, because the window then follows every further cell.

On an Intel Core Ultra 9 275HX, `Write` took 0.14 ms for a slab of 4 × 32 × 96 cells, 0.22 ms for the 29 × 29 × 29 cells around a lamp and up to 6 ms for the whole near level. It allocates no memory.

This is the GPU time that a grid adds to a frame. A village of blocks filled a window of 1920 × 1080 pixels with 4x MSAA.

| | GeForce RTX 5070 Ti Laptop | Integrated Intel graphics |
| --- | --- | --- |
| Vulkan on Windows | 0.04–0.08 ms | 0.2–0.35 ms |
| WebGPU in Chrome | 0.03–0.06 ms | 0.4–0.8 ms |

The time depends on the number of lit pixels, not on the number of lamps, so a lower [3D resolution](rendering.md#scale-3d-rendering-independently) saves it too. Frames that upload new cells took up to 0.05 ms longer on the GeForce card and showed no difference on the Intel graphics. Integrated graphics lower their clock while there is little to do, and the same work then takes longer. Compare frames with and without a grid in turns.

- Light keeps the resolution of its cells. A grid shows the glow around a lamp, but not the shadow of a chair. Combine it with the [sun's shadow map](game.md#draw-meshes-or-capture-a-frame), and use `PointLight` for one lamp that moves in every frame.
- A figure in the scene reads the grid like any other mesh and throws no shadow into it.
- Each layer uses one grid. Several layers can share it, each with its own settings. If one `UiMeshBatch` appears in several layers of a frame, give all of them the same settings.
- `UiOffscreenSurface.LightGrid` draws the same light [without a window](offscreen.md) on the CPU. A custom fragment shader gets it in `Color`.
