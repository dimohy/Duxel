# Games and Game Studio

[한국어](game.ko.md) · [Gallery navigation](gallery-navigation.md) · [Rendering](rendering.md) · [Duxel.Game](https://github.com/dimohy/Duxel.Game)

## Play the Gallery examples

1. [Launch Gallery](../README.md#run-the-gallery) on Windows or Linux.
2. Under **Combined examples**, open **Moonlake**. Watch a perfect run or start a race. Use the pointer or the left and right arrow keys to steer between the buoys. Switch cameras during a race and replay it after the last gate.
3. Under **Rendering experiments**, open **Windpost 3D**. Drag the preview to orbit the windmill. Turn off **Turn windmill** to inspect a still frame. Change **More islands** and compare the number of instances and batches. Toggle **Cast shadows** and **Show normals**.
4. Open the C# files below the preview. `WindpostPage.cs` belongs to Gallery. `WindpostScene.cs` and `MeshBatch.cs` come from the versions of the packages used to build it.

## Choose a dependency

The Windows and Linux Gallery projects reference both [Duxel.Game](https://www.nuget.org/packages/Duxel.Game/0.4.782) and [Duxel.Scenes](https://www.nuget.org/packages/Duxel.Scenes/0.4.782). NuGet restores both with the Gallery. The general desktop hosts have no dependency on the game packages. The editor is a separate .NET tool.

To start from a desktop project with a Duxel host, add the packages you use.

```sh
dotnet add package Duxel.Game --version 0.4.782
dotnet add package Duxel.Scenes --version 0.4.782
```

For your own game, see the [one-file Light Trail example](https://github.com/dimohy/Duxel.Game/blob/main/samples/fba/LightTrail.cs). Read input on each pass with `GameInputMap.Read`. Advance the simulation once on the presentation pass. Multiple cameras can draw the resulting state. [Moonlake in split view](https://github.com/dimohy/Duxel.Game/blob/main/samples/Duxel.Moonlake/Program.cs) follows this pattern.

## Draw meshes or capture a frame

[Camera3D](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Game/Graphics3D/Camera3D.cs) supplies the viewport, view and projection. [MeshBatch](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Game/Graphics3D/MeshBatch.cs) groups instances that share geometry, texture and skeletal pose. Its `End` method creates a depth-writing layer, clips the view to its parent and calls `AddMesh`. [UiMeshGeometry](../src/Duxel.Core/UiMesh.cs) is immutable. Reuse it across frames so the renderer can keep its vertices and indices on the GPU.

To capture an app frame, assign a [DuxelFrameCapture](../src/Duxel.App/DuxelFrameCapture.cs) to `DuxelAppOptions.Frame.Capture`. Call `Request` with a callback and request a frame if the app is idle. Only one request can wait at a time. The callback receives RGBA pixels on the submission thread. Readback synchronizes with the GPU. Keep captures outside timing samples. The Windows host honors capture exclusion.

## Edit a scene

Run these commands with the .NET 11 SDK and a Vulkan driver in a writable directory.

```sh
dotnet tool install Duxel.GameStudio --version 0.4.782 --tool-path ./.tools
./.tools/duxel-studio --scene Windpost
```

Select a ring, move it and press F5 to test the route. Esc returns to the original scene. See the [Game Studio guide](https://github.com/dimohy/Duxel.Game/blob/main/docs/studio.md) for assets, animation and saving. The editor, shared scenes and game examples live in the [Duxel.Game repository](https://github.com/dimohy/Duxel.Game).
