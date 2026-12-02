using Duxel.Core;

internal static class StartupTextureUploadTests
{
    internal static void Run()
    {
        const int width = 512, height = 256;
        var texture = new UiTextureId(79);
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var i = 4 * (y * width + x);
            pixels[i] = (byte)x;
            pixels[i + 1] = (byte)y;
            pixels[i + 2] = (byte)(x ^ y);
            pixels[i + 3] = 255;
        }

        var early = Render(true);
        var later = Render(false);
        if (!early.Initial.AsSpan().SequenceEqual(later.Initial)
            || !early.Patched.AsSpan().SequenceEqual(later.Patched)
            || early.Initial.AsSpan().SequenceEqual(early.Patched))
            throw new InvalidOperationException("Startup upload or subsequent region update changed the rendered pixels.");
        Console.WriteLine("PASS startup texture and subsequent region update match ordinary staging pixel for pixel.");

        (byte[] Initial, byte[] Patched) Render(bool startup)
        {
            using var fixture = new PresentationReuseTests.Fixture(2, false);
            if (!startup)
                fixture.Capture(_ => { });
            fixture.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, texture, UiTextureFormat.Rgba8Unorm,
                width, height, pixels) { IsColorImage = true, PreserveColorChannels = true });
            var initial = fixture.Capture(Paint);
            var patch = new byte[64 * 64 * 4];
            Array.Fill(patch, (byte)255);
            fixture.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Update, texture, UiTextureFormat.Rgba8Unorm,
                width, height, patch, 96, 80, 64, 64) { IsColorImage = true, PreserveColorChannels = true });
            return (initial, fixture.Capture(Paint));
        }

        void Paint(UiImmediateContext ui) => ui.GetWindowDrawList().AddImage(texture, new(8, 8),
            new(264, 136), default, new(1, 1), new(255, 255, 255));
    }
}
