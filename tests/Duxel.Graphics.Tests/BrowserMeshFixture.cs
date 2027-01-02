using System.Runtime.InteropServices;
using System.Text.Json;
using Duxel.Core;

// Replay the same meshes, an optional RGBA image, light cells, views and RGB samples in both browser renderers.
// The JSON lives beside the native captures only when DUXEL_MESH_REPLAY=1 is requested.
internal static class BrowserMeshFixture
{
    internal static void Write(string output, string name, int width, int height, UiColor clear,
        UiLightGridView light, byte[] expected, params UiMeshBatch[] batches)
        => Write(output, name, width, height, clear, light, expected, null, batches);

    internal static void Write(string output, string name, int width, int height, UiColor clear,
        UiLightGridView light, byte[] expected, byte[]? lowerLeftSamples, params UiMeshBatch[] batches)
        => Write(output, name, width, height, clear, light, expected, lowerLeftSamples, default, null, batches);

    internal static void Write(string output, string name, int width, int height, UiColor clear,
        UiLightGridView light, byte[] expected, byte[]? lowerLeftSamples, UiTextureId texture,
        UiImageData? image, params UiMeshBatch[] batches)
    {
        if (Environment.GetEnvironmentVariable("DUXEL_MESH_REPLAY") != "1") return;
        int[]? shape = null;
        byte[]? cells = null;
        byte[] header = new byte[464];
        var view = batches[0].View;
        MemoryMarshal.Write(header, in view);
        if (light.Enabled)
        {
            var grid = light.Grid;
            if (grid.LevelCount != 1) throw new ArgumentException("The fixture supports a single grid level.");
            var size = grid.Level(0);
            shape = [size.Width, size.Height, size.Depth];
            var region = new UiLightRegion(0, 0, 0, 0, size.Width, size.Height, size.Depth);
            int count = region.Cells;
            cells = new byte[count * 14];
            lock (grid.Sync)
            {
                var settings = grid.Pack(light, grid.Place);
                MemoryMarshal.Write(header.AsSpan(272), in settings);
                grid.CopyLight(region, MemoryMarshal.Cast<byte, ulong>(cells.AsSpan(0, count * 8)));
                grid.CopySides(region, MemoryMarshal.Cast<byte, uint>(cells.AsSpan(count * 8, count * 4)));
                grid.CopySteady(region, MemoryMarshal.Cast<byte, ushort>(cells.AsSpan(count * 12)));
            }
        }

        using var file = File.Create(Path.Combine(output, name + ".replay.json"));
        using var writer = new Utf8JsonWriter(file);
        writer.WriteStartObject();
        writer.WriteString("name", name);
        writer.WriteNumber("width", width);
        writer.WriteNumber("height", height);
        writer.WriteNumber("background", clear.Rgba);
        writer.WriteNumber("resolution", view.ShadowMap.Enabled ? view.ShadowMap.Resolution : 0);
        writer.WriteBase64String("header", header);
        if (image is { } source)
        {
            writer.WriteNumber("imageWidth", source.Width);
            writer.WriteNumber("imageHeight", source.Height);
            writer.WriteBase64String("image", source.RgbaPixels);
        }
        if (shape != null)
        {
            writer.WriteStartArray("shape");
            foreach (int n in shape) writer.WriteNumberValue(n);
            writer.WriteEndArray();
            writer.WriteBase64String("cells", cells);
        }
        writer.WriteStartArray("models");
        int joint = 0;
        foreach (var batch in batches)
        {
            if (batch.View != view || batch.Material != null)
                throw new ArgumentException("All draws need the same view and a plain material.");
            var data = batch.Instances.ToArray();
            var words = MemoryMarshal.Cast<UiMeshInstance, float>(data);
            for (int i = 0; i < data.Length; i++) words[24 * i + 23] = data[i].BrowserMode(joint);
            writer.WriteStartObject();
            writer.WriteBase64String("vertices", MemoryMarshal.AsBytes(batch.Geometry.Vertices));
            writer.WriteBase64String("indices", MemoryMarshal.AsBytes(batch.Geometry.Indices));
            writer.WriteBase64String("instances", MemoryMarshal.AsBytes(words));
            writer.WriteBase64String("joints", MemoryMarshal.AsBytes(batch.Joints));
            if (image != null && batch.Texture == texture) writer.WriteBoolean("textured", true);
            writer.WriteNumber("solid", batch.IsSolid(false) ? 2 : batch.IsSolid(true) ? 1 : 0);
            writer.WriteNumber("camera", batch.CameraCount);
            writer.WriteNumber("shadow", batch.ShadowStart);
            writer.WriteEndObject();
            joint += batch.Joints.Length;
        }
        writer.WriteEndArray();
        const int step = 4;
        writer.WriteNumber("step", step);
        WriteSamples("samples", expected, false);
        if (lowerLeftSamples != null) WriteSamples("lowerLeft", lowerLeftSamples, true);
        writer.WriteEndObject();

        void WriteSamples(string property, byte[] source, bool flip)
        {
            var samples = new List<byte>();
            for (int y = step / 2; y < height; y += step)
            for (int x = step / 2; x < width; x += step)
                samples.AddRange(source.AsSpan(((flip ? height - 1 - y : y) * width + x) * 4, 3));
            writer.WriteBase64String(property, CollectionsMarshal.AsSpan(samples));
        }
    }
}
