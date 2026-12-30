# Games and Game Studio

[한국어](game.ko.md) · [Gallery navigation](gallery-navigation.md) · [Rendering](rendering.md) · [Duxel.Game](https://github.com/dimohy/Duxel.Game)

## Play the Gallery examples

1. [Launch Gallery](../README.md#run-the-gallery) on Windows or Linux.
2. Under **Combined examples**, open **Moonlake**. Watch a perfect run or start a race. Use the pointer or the left and right arrow keys to steer between the buoys. Switch cameras during a race and replay it after the last gate.
3. Under **Rendering experiments**, open **Windpost 3D**. Drag the sky to orbit the windmill. Turn off **Turn windmill** and toggle **Cast shadows**, **Point light** and **Post-processing** one at a time. Change **More islands** to compare instance and mesh batch counts. A shadow pass can draw the same batches again. Check the Studio **Profiler** for GPU draw counts. See [3D render scale](rendering.md#scale-3d-rendering-independently) to adjust scene resolution in Gallery 0.7.11.
4. Open the C# files below the preview. `WindpostPage.cs` belongs to Gallery. `WindpostScene.cs` and `MeshBatch.cs` come from the versions of the packages used to build it.

## Choose a dependency

The Windows and Linux Gallery projects reference both [Duxel.Game](https://www.nuget.org/packages/Duxel.Game/0.7.4) and [Duxel.Scenes](https://www.nuget.org/packages/Duxel.Scenes/0.7.4). NuGet restores both with the Gallery. The general desktop hosts have no dependency on the game packages. The editor is a separate .NET tool.

Duxel.Game 0.7.4 requires .NET 11. The .NET 8–10 desktop Gallery builds keep the 0.4.786 game packages. For a .NET 11 desktop app with a Duxel host, add the packages you use.

```sh
dotnet add package Duxel.Game --version 0.7.4
dotnet add package Duxel.Scenes --version 0.7.4
```

For your own game, see the [one-file Light Trail example](https://github.com/dimohy/Duxel.Game/blob/main/samples/fba/LightTrail.cs). Read input on each pass with `GameInputMap.Read`. Advance the simulation once on the presentation pass. Multiple cameras can draw the resulting state. [Moonlake in split view](https://github.com/dimohy/Duxel.Game/blob/main/samples/Duxel.Moonlake/Program.cs) follows this pattern.

## Draw meshes or capture a frame

[Camera3D](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Game/Graphics3D/Camera3D.cs) supplies the viewport, view and projection. [MeshBatch](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Game/Graphics3D/MeshBatch.cs) groups instances that share geometry, texture and skeletal pose. Its `End` method creates a depth-writing layer, clips the view to its parent and calls [`SubmitMeshBuffer`](../src/Duxel.Core/UiFrameStreams.cs). [UiMeshGeometry](../src/Duxel.Core/UiMesh.cs) is immutable. Reuse it across frames so the renderer can keep its vertices and indices on the GPU.

Add instances to a `UiMeshInstanceBuffer` and call `SubmitMeshBuffer`. A dynamic frame takes ownership of the filled storage and returns an empty buffer that you can refill immediately. Retained layers keep an independent snapshot.

From 0.7.1, the second argument of `Add` limits an instance to the passes that can show it. Use `UiMeshPasses.Shadow` for an object that only casts a shadow into the picture, and `UiMeshPasses.Camera` for one whose shadow stays out of sight. Submit near groups first and groups with a texture cutout last, so that the GPU skips surfaces that are covered. From Duxel.Game 0.7.2, `MeshBatch` picks the passes for you and sorts the groups with `NearestFirst = true`. When you fill new vertex and index arrays for one mesh, `UiMeshGeometry.Wrap` takes them without a copy. Do not change the arrays afterwards.

Meshes stay in GPU memory for up to 30 seconds after they leave the picture, so a camera that turns back finds them there. A new vertex color or shape needs a new `UiMeshGeometry`. In the version after 0.7.3, call `MarkReplaced()` on the old one, and renderers free its GPU copy soon after the last frame that draws it. The object stays usable. This keeps memory low in a world that repaints its meshes often, above all in browsers on phones.

`SubmitMesh` copies instances and joint matrices into the current frame, so you can reuse both input arrays immediately. Use `AddMesh` to draw an existing `UiMeshBatch` repeatedly. `Lighting3D.SunShadows` defines the region the light sees. Include objects just outside the camera view if they can cast shadows into it. `PointLight` lights only surfaces within its range. For many lamps, rooms and changing daylight, fill a [light grid](light-grid.md). Set it as `Lighting3D.LightGrid` from Duxel.Game 0.7.3.

With `PostEffects` enabled, the renderer draws the mesh layer into a separate target. Use the same view and clip for all its meshes. Exposure, saturation, vignette and glow affect only this layer. Close the layer before drawing scores or menus. See also [2D instancing and layer reuse](rendering.md).

To capture an app frame, assign a [DuxelFrameCapture](../src/Duxel.App/DuxelFrameCapture.cs) to `DuxelAppOptions.Frame.Capture`. Call `Request` with a callback and request a frame if the app is idle. Only one request can wait at a time. The callback receives RGBA pixels on the submission thread. Readback synchronizes with the GPU. Keep captures outside timing samples. The Windows host honors capture exclusion.

## Edit a scene

Run these commands with the .NET 11 SDK and a Vulkan driver in a writable directory.

```sh
dotnet tool install Duxel.GameStudio --version 0.7.4 --tool-path ./.tools
./.tools/duxel-studio --scene Windpost
```

Select a ring, move it and press F5 to test the route. Esc returns to the original scene. See the [Game Studio guide](https://github.com/dimohy/Duxel.Game/blob/main/docs/studio.md) for assets, animation and saving. The editor, shared scenes and game examples live in the [Duxel.Game repository](https://github.com/dimohy/Duxel.Game).
