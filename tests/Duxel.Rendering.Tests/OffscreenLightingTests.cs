using Duxel.Core;
using System.Numerics;

internal static class OffscreenLightingTests
{
    internal static void Run()
    {
        SourceTriangles();
        static void Check(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException(reason);
        }

        var relief = new UiRelief();
        var sheet = new UiOffscreenSurface(267, 257);
        var paper = new UiColor(180, 140, 100, 196);
        int left = 16 + 19 * sheet.Width;
        sheet.Clear(paper);
        sheet.Depth[left] = 0;
        sheet.Depth[left + 1] = 0;
        sheet.Colors[left + 1] = default;
        relief.Shade(sheet, new(-3, 0), .5f, radius: 0);
        Check(sheet.Colors[left - 3] == new UiColor(90, 70, 50, 196) && sheet.Colors[left - 2] == paper &&
            sheet.Colors[left] == paper && sheet.Depth[left - 3] == 1 && sheet.Depth[left] == 0,
            "A visible near surface casts across a tile edge while transparent pixels, alpha and depth are preserved.");
        void ReliefPass(bool parallel)
        {
            sheet.Clear(paper);
            for (int i = 0; i < sheet.Depth.Length; i += 997) sheet.Depth[i] = .25f;
            relief.Shade(sheet, new(7.5f, -9.5f), radius: 8, parallel: parallel);
        }
        ReliefPass(false);
        var reference = sheet.View.Snapshot();
        ReliefPass(true);
        Check(sheet.RgbaPixels.SequenceEqual(reference.RgbaPixels),
            "Parallel filtered shadows match the serial output on odd dimensions and partial tiles.");
        sheet.Clear(paper);
        relief.Shade(sheet, new(7.5f, -9.5f), radius: 8);
        Check(sheet.Colors.IndexOfAnyExcept(paper) < 0, "Reusing the shadow map leaves no old silhouettes.");
        sheet.Depth[2] = float.NaN;
        try { relief.Shade(sheet, Vector2.UnitX); throw new InvalidOperationException("Accepted NaN relief depth."); }
        catch (ArgumentException) { }

        var up = new UiOffscreenSurface(5, 3);
        up.Clear(default, .1f);
        var pair = new UiImageData(2, 1, [255, 255, 255, 255, 0, 0, 0, 255]);
        up.Upscale(pair);
        Check(up.Colors[0] == new UiColor(255,255,255) && up.Colors[7] == new UiColor(188,188,188) &&
            up.Colors[14] == new UiColor(0,0,0) && up.Depth.ToArray().All(z => z == 1),
            "Upsampling must clamp to texel centers and average black and white in linear light.");
        var alphaPair = new UiImageData(1, 2, [255, 0, 0, 0, 0, 71, 229, 255]);
        up.Upscale(alphaPair);
        Check(up.Colors[0] == default && up.Colors[7] == new UiColor(0,71,229,128) &&
            up.Colors[14] == new UiColor(0,71,229), "Transparent red leaked into a blue edge.");
        var wide = new UiOffscreenSurface(287, 331);
        wide.Upscale(alphaPair, parallel: false);
        var serial = wide.View.Snapshot();
        wide.Upscale(alphaPair);
        Check(wide.RgbaPixels.SequenceEqual(serial.RgbaPixels), "Parallel upsampling changed the pixels.");
        wide.Upscale(serial);
        Check(wide.RgbaPixels.SequenceEqual(serial.RgbaPixels), "A 1:1 copy must preserve every byte.");
        foreach (var bad in new UiImageData[] { default, new(6,1,new byte[24]), new(1,2,new byte[7]), new(1,1,new byte[8]) })
        {
            try { up.Upscale(bad); throw new InvalidOperationException("Accepted a cropped or incomplete source."); }
            catch (ArgumentException) { }
        }

        // A single 4x emitter covers one of four samples. Average first, then apply the view transform.
        var bright = new UiOffscreenSurface(2, 2);
        bright.Clear(new(0, 0, 0), .8f);
        bright.Depth[0] = .24f;
        var flux = new Vector3[] { new(4, 0, 0), default, default, default };
        var output = new UiOffscreenSurface(1, 1);
        output.ResolveRadiance(bright, flux, x => x / (Vector3.One + x), UiPixelFilter.Box);
        Check(output.RgbaPixels[0] is 127 or 128 && output.RgbaPixels[1] == 0 && output.Depth[0] == .24f,
            "Averaged an emitter after clipping or tone mapping.");
        var scene = new Vector3[1];
        output.ResolveLinear(bright, flux, scene, UiPixelFilter.Box, 0);
        Check(scene[0] == Vector3.UnitX && output.Depth[0] == .24f && output.RgbaPixels[3] == 255,
            "Lost linear energy in a guide pass.");
        bright.Colors[0] = default;
        output.ResolveRadiance(bright, flux, x => x);
        Check(output.RgbaPixels[0] == 0 && output.RgbaPixels[3] is 191 or 192 && output.Depth[0] == .8f,
            "Invisible samples leaked energy or depth.");
        var hdrSamples = new UiOffscreenSurface(24, 324);
        var primary = new UiOffscreenSurface(8, 108);
        hdrSamples.Clear(new(0, 0, 0));
        var linear = Enumerable.Range(0, hdrSamples.Width * hdrSamples.Height).Select(i => new Vector3((i % 19) / 8f)).ToArray();
        foreach (var type in new[] { UiPixelFilter.Box, UiPixelFilter.Gaussian, UiPixelFilter.BlackmanHarris })
        {
            primary.ResolveRadiance(hdrSamples, linear, x => x * .25f, type, 1);
            var image = primary.RgbaPixels.ToArray();
            primary.ResolveRadiance(hdrSamples, linear, x => x * .25f, type, 1, false);
            Check(image.AsSpan().SequenceEqual(primary.RgbaPixels), "Parallel HDR reconstruction changed a scan line.");
        }
        foreach (var (width, height, radius) in new[] { (1, 1, 512), (13, 17, 1), (91, 81, 5), (801, 503, 19) })
        {
            var surface = new UiOffscreenSurface(width, height);
            var other = new UiOffscreenSurface(width, height);
            var black = new UiColor(0, 0, 0);
            var clear = new UiColor(255, 255, 255, 0);
            var dim = new UiColor(100, 87, 20, 127);
            int k = width * height / 2;
            var bloom = new UiBloom(.4f, radius, .8f);
            surface.Clear(dim, .3f);
            surface.Colors[k] = clear;
            var before = surface.RgbaPixels.ToArray();
            bloom.Apply(surface);
            Check(before.AsSpan().SequenceEqual(surface.RgbaPixels), "Dim pixels and invisible highlights emitted light.");
            surface.Clear(black, .4f);
            surface.Colors[k] = new(255, 158, 0);
            surface.RgbaPixels.CopyTo(other.RgbaPixels);
            bloom.Apply(surface);
            bloom.Apply(other, parallel: false);
            Check(surface.RgbaPixels.SequenceEqual(other.RgbaPixels), "Concurrent rows diverged.");
            Check(!surface.Depth.ContainsAnyExcept(.4f), "Bloom overwrote depth.");
            if (width > 1)
            {
                uint adjacent = surface.Colors[k - 1].Rgba;
                Check((adjacent & 255) > 0 && (adjacent >> 16) == 0xff00, "Expected red light and opaque alpha.");
            }
            surface.Clear(dim);
            bloom.Apply(surface);
            Check(surface.Colors.ToArray().All(c => c.Rgba == dim.Rgba), "Light leaked from a previous frame.");
        }

        // Check the last SIMD lane, the next block and the scalar tail at the same cutoff.
        var blocks = new UiOffscreenSurface(33, 5);
        foreach (int x in new[] { 15, 16, 31, 32 })
        {
            blocks.Clear(new UiColor(0, 0, 0));
            blocks.Colors[2 * 33 + x] = new UiColor(0, 0, 255);
            new UiBloom(.5f, 1, 1).Apply(blocks, parallel: false);
            Check((blocks.Colors[33 + x].Rgba & 0xff0000) != 0, $"Bloom skipped the blue channel at x={x}.");
        }

        var plane = new UiOffscreenSurface(31, 31);
        var view = new UiMeshView(Matrix4x4.Identity, Vector3.UnitZ, .4f, Vector3.UnitY, 1,
            Vector3.One, 0, Vector3.Zero, 0);
        var ink = new UiColor(255, 255, 255);
        UiMeshGeometry Triangle(float sign) => new([
            new(new(-1, -1, .6f), Vector3.UnitZ, new(0, 0), ink),
            new(new(1, -1, .6f), Vector3.UnitZ, new(sign, 0), ink),
            new(new(0, 1, .6f), Vector3.UnitZ, new(0, 1), ink)], [0, 1, 2]);
        UiMeshInstance[] pass = [new(Matrix4x4.Identity, Vector4.One, Shader: UiMeshShader.Normals)];
        int center = plane.Width * 15 + 15;
        // A close shot of a lid or lip can cover the viewport with sub-millimetre triangles.
        // FaceNormal determines the ray origin and must not depend on the scene's length unit.
        foreach (float side in new[] { 1f, .00012f, .000003f })
        {
            UiMeshGeometry small = new([
                new(new(-side, -side, .6f), Vector3.UnitZ, Vector2.Zero, ink),
                new(new(side, -side, .6f), Vector3.UnitZ, Vector2.Zero, ink),
                new(new(0, side, .6f), Vector3.UnitZ, Vector2.Zero, ink)], [0, 1, 2]);
            Vector3 actual = default;
            Vector4 Capture(in UiMeshFragment hit, in UiMeshInstance instance, in UiMeshView camera)
            {
                actual = hit.FaceNormal;
                return Vector4.One;
            }
            plane.Clear(default);
            plane.DrawMesh(small, view with { ViewProjection = Matrix4x4.CreateScale(1 / side, 1 / side, 1) },
                pass, shader: Capture);
            Check(Vector3.Distance(actual, Vector3.UnitZ) < 1e-5f,
                $"Shadow direction changed at scale {side} to {actual}.");
        }
        var normalMap = new UiNormalMap(new(1, 1, [255,128,128,255]));
        foreach (float sign in new[] { 1f, -1, 0 })
        {
            plane.Clear(default);
            plane.DrawMappedMesh(Triangle(sign), view, pass, normalMap);
            int red = (byte)plane.Colors[center].Rgba;
            Check(Math.Abs(red - (sign + 1) * 127.5f) <= 1, "Tangent handedness or degenerate UV mismatch.");
            Check(Math.Abs(plane.Depth[center] - .6f) < .0001f, "A normal map changed depth.");
        }
        try
        {
            plane.DrawMappedMesh(Triangle(1), view, pass, normalMap with { Strength = float.NaN });
            throw new InvalidOperationException("Invalid strength accepted.");
        }
        catch (ArgumentException) { }
        var tri = Triangle(1);
        var reversed = new UiMeshGeometry(tri.Vertices, [2, 1, 0]);
        plane.Clear(default);
        plane.DrawMappedMesh(reversed, view, pass, null, faces: UiMeshFaces.Front);
        Check(plane.Depth[center] == 1, "Single-sided back face blocked the camera.");
        plane.DrawMappedMesh(reversed, view, pass, null, faces: UiMeshFaces.DoubleSided);
        Check((plane.Colors[center].Rgba >> 16 & 255) == 0, "Back face retained the front-facing normal.");
        plane.Clear(default);
        plane.DrawMappedMesh(tri, view, [pass[0] with { World = Matrix4x4.CreateScale(-1, 1, 1) }], null,
            faces: UiMeshFaces.Front);
        Check((plane.Colors[center].Rgba >> 16 & 255) == 255, "Mirrored front face was culled.");
        UiImageData strip = new(1, 2, [255, 0, 0, 255, 0, 0, 255, 255]);
        var lit = pass[0] with { Shader = UiMeshShader.Unlit };
        // The same camera-facing layer must still pass an equal-depth test after lateral motion.
        var flat = new UiOffscreenSurface(101, 117);
        var moved = lit with { World = Matrix4x4.CreateTranslation(.053f, 0, 0) };
        flat.DrawMesh(tri, view, [moved]);
        Check(flat.Depth[57 * 101 + 50] < 1 && flat.Depth.ToArray().All(z => z == .6f || z == 1f),
            "The depth of a flat triangle varied with pixel position.");
        var covered = flat.RgbaPixels.ToArray();
        flat.Clear(default, .6f);
        flat.DrawMesh(tri, view, [moved], parallelRows: true);
        Check(flat.RgbaPixels.SequenceEqual(covered), "A coplanar overlay lost pixels.");
        flat.Clear(default, MathF.BitDecrement(.6f));
        flat.DrawMesh(tri, view, [moved]);
        Check(flat.Colors.ToArray().All(pixel => pixel == default), "A layer behind the nearest depth leaked through.");
        plane.Clear(default);
        Check(strip.SampleClamped(new(-1, -.5f)) == new Vector4(1, 0, 0, 1) &&
            strip.SampleClamped(new(2, .5f)) == new Vector4(.5f, 0, .5f, 1) &&
            strip.SampleClamped(new(.5f, .5f), false) == new Vector4(0, 0, 1, 1), "Shared RGBA lookup, clamping and half-texel centers");
        try { _ = new UiImageData(2, 2, [0]).SampleClamped(Vector2.Zero); throw new Exception("Truncated map accepted."); }
        catch (InvalidOperationException) { }
        try { _ = strip.SampleClamped(new(float.NaN, 0)); throw new Exception("Invalid coordinate accepted."); }
        catch (ArgumentOutOfRangeException) { }
        plane.DrawMappedMesh(Triangle(1), view, [lit], null, texture: strip, bilinear: true);
        var mid = plane.Colors[center];
        Check((mid.Rgba & 255) is 127 or 128 && (mid.Rgba >> 16 & 255) is 127 or 128, "Bilinear center.");
        plane.Clear(ink);
        plane.DrawMappedMesh(Triangle(1), view, [lit], null, depthOnly: true);
        Check(plane.Colors[center].Rgba == ink.Rgba && MathF.Abs(plane.Depth[center] - .6f) < .00001f,
            "Depth-only pass modified color or missed a caster.");
        plane.Clear(default);
        plane.DrawMappedMesh(Triangle(1), view, [lit with { AlphaCutoff = .5f }], null,
            texture: new(1, 1, [255, 255, 255, 0]), depthOnly: true);
        Check(plane.Depth[center] == 1, "Alpha-tested holes incorrectly cast shadows.");
        var target = new UiOffscreenSurface(257, 256);
        var input = new UiOffscreenSurface(514, 512);
        input.Clear(new UiColor(255, 0, 0, 0), .015f);
        input.Colors[0] = new(0, 0, 0);
        input.Colors[1] = new(255, 255, 255);
        input.Depth[0] = .4f;
        input.Depth[1] = .7f;
        target.Resolve(input);
        Check(target.Colors[0].Rgba == new UiColor(188, 188, 188, 128).Rgba, "Linear-light coverage resolve failed.");
        Check(target.Depth[0] == .4f && target.Depth[1] == 1 && target.Colors[1].Rgba == 0,
            "A transparent sample covered the foreground.");
        var copy = target.View.Snapshot();
        target.Resolve(input, parallel: false);
        Check(target.RgbaPixels.SequenceEqual(copy.RgbaPixels), "Sample order differs across workers.");
        foreach (int scale in new[] { 2, 3, 4, 8 })
        {
            var patch = new UiOffscreenSurface(3 * scale, scale);
            patch.Clear(new UiColor(221, 4, 128, 73), .23f);
            var resolved = new UiOffscreenSurface(3, 1);
            resolved.Resolve(patch);
            Check(resolved.Colors[2].Rgba == patch.Colors[0].Rgba && resolved.Depth[2] == .23f, "Constant color changed.");
        }
        foreach (int width in new[] { 1, 3, 4, 6, 9, 18, 19, 27 })
        {
            try { new UiOffscreenSurface(3, 2).Resolve(new(width, 8)); }
            catch (ArgumentException) { continue; }
            throw new InvalidOperationException("Mismatched source dimensions accepted.");
        }
        foreach (int scale in new[] { 2, 3, 4, 8 })
        {
            var filtered = new UiOffscreenSurface(13, 100);
            var samples = new UiOffscreenSurface(13 * scale, 100 * scale);
            samples.Clear(new UiColor(53, 81, 247, 164), .7f);
            filtered.ResolveFiltered(samples);
            Check(filtered.Colors.ToArray().All(pixel => pixel.Rgba == samples.Colors[0].Rgba), "Edge energy changed.");
            samples.Clear(new UiColor(0, 0, 255, 0), .2f);
            samples.Colors[32 * scale * samples.Width + scale * 7] = ink;
            samples.Depth[32 * scale * samples.Width + scale * 7] = .53f;
            filtered.ResolveFiltered(samples);
            var before = filtered.View.Snapshot();
            int k = 32 * 13 + 7;
            Check(filtered.Depth[k] == .53f && filtered.Depth[k - 1] == 1 &&
                (filtered.Colors[k - 1].Rgba & 0xffffff) == 0xffffff, "Filter bled hidden color or depth.");
            filtered.ResolveFiltered(samples, parallel: false);
            Check(filtered.RgbaPixels.SequenceEqual(before.RgbaPixels), "Resolve differs at band boundaries.");
        }
        var gradient = new UiOffscreenSurface(256, 1);
        for (int i = 0; i < 256; i++) gradient.Colors[i] = new((byte)i, 240, (byte)(255 - i), (byte)i);
        byte[] original = gradient.RgbaPixels.ToArray();
        new UiBloom(strength: 0).Apply(gradient);
        Check(gradient.RgbaPixels.SequenceEqual(original), "A zero-gain pass must be an identity.");
        new UiBloom(.2f, 20, .1f).Apply(gradient);
        for (int i = 0; i < 256; i++)
            Check(gradient.RgbaPixels[i * 4 + 3] == i, "Bloom changed coverage.");
        foreach (Func<UiBloom> invalid in new Func<UiBloom>[] {
            () => new(float.NaN), () => new(1.01f), () => new(radius: 0), () => new(radius: 513),
            () => new(strength: float.PositiveInfinity), () => new(strength: -.1f)
        })
        {
            try { _ = invalid(); }
            catch (ArgumentOutOfRangeException) { continue; }
            throw new InvalidOperationException("Invalid bloom parameters accepted.");
        }
    }

    private static void SourceTriangles()
    {
        // Original UVs are the two independent corner weights. Clip the front face on several
        // planes and cover it with a farther triangle submitted last. Both paths must agree.
        var white = new UiColor(255, 255, 255);
        UiMeshVertex V(float x, float y, float z, Vector2 uv) => new(new(x, y, z), Vector3.UnitZ, uv, white);
        var mesh = new UiMeshGeometry([
            V(-.4f, -.6f, -4, default), V(.6f, -.6f, -4, Vector2.UnitX), V(0, .8f, -4, Vector2.UnitY),
            V(-3, -2, -.7f, default), V(1.5f, -1, -2, Vector2.UnitX), V(0, 3, -3, Vector2.UnitY),
            V(-4, -4, -5, default), V(4, -4, -5, Vector2.UnitX), V(0, 4, -5, Vector2.UnitY)
        ], [0, 1, 2, 3, 4, 5, 6, 7, 8]);
        var view = new UiMeshView(Matrix4x4.CreatePerspectiveFieldOfView(1.2f, 1, 1, 8), default, .4f,
            Vector3.UnitY, 1, Vector3.One, 0, default, 0);
        foreach (float sign in new[] { 1f, -1f })
        {
            var world = Matrix4x4.CreateScale(sign, 1, 1);
            var target = new UiOffscreenSurface(97, 97);
            var winners = new int[97 * 97];
            int seen = 0;
            Vector4 Capture(in UiMeshFragment hit, in UiMeshInstance instance, in UiMeshView camera)
            {
                var (first, st) = hit.Triangle;
                if (first is not (0 or 3 or 6) || Vector2.Distance(st, hit.UV) > 2e-5f || hit.SurfaceIndex != 42)
                    throw new InvalidOperationException("The shader received the clipped fan instead of the source corners.");
                var p = mesh.Vertices[first].Position * (1 - st.X - st.Y)
                    + mesh.Vertices[first + 1].Position * st.X + mesh.Vertices[first + 2].Position * st.Y;
                if (Vector3.Distance(Vector3.Transform(p, world), hit.Position) > 2e-5f)
                    throw new InvalidOperationException("Source coordinates do not reconstruct the visible point.");
                if (first == 0) Interlocked.Increment(ref seen);
                winners[hit.Y * 97 + hit.X] = first;
                return Vector4.One;
            }
            int[]? serial = null;
            foreach (bool parallel in new[] { false, true })
            {
                target.Clear(default);
                Array.Fill(winners, -1);
                seen = 0;
                target.DrawMappedMesh(mesh, view, [new(world, Vector4.One)], null, shader: Capture,
                    parallelRows: parallel, surfaceIndex: 42);
                if (seen == 0 || winners[48 * 97 + 48] != 3 || winners.Count(i => i == 3) < 3000 ||
                    serial != null && !winners.AsSpan().SequenceEqual(serial))
                    throw new InvalidOperationException($"Incorrect source triangle (scale={sign}, parallel={parallel}, " +
                        $"initial={seen}, center={winners[48 * 97 + 48]}, clipped={winners.Count(i => i == 3)}).");
                serial ??= (int[])winners.Clone();
            }
        }
    }
}
