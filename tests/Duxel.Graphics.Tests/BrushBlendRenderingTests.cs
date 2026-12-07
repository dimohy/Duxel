using Duxel.Core;

internal static class BrushBlendRenderingTests
{
    // Reference RGB pixels in UiBrushBlendMode order. W3C compositing equations evaluated
    // with the brush colors below and the opaque (39, 73, 129) backdrop.
    private static readonly uint[][] Expected =
    [
        [
            0x746C86, 0x274981, 0x74458D, 0x289175, 0x438F79, 0x594689,
            0x27697B, 0x424885, 0x27707A, 0x596E82, 0x436880, 0x436F7F,
            0x79948E, 0x25416F, 0x779593, 0x4A8580, 0x436C79, 0x748F86,
            0x79A1A3, 0x375A5E, 0x6B7582, 0x4E887D, 0x697D66, 0x6D877F,
            0x41676D, 0x78718B, 0x429079, 0x79718B, 0x3F8B75,
        ],
        [
            0xDE18DC, 0x274981, 0xE10AE1, 0x12AD5D, 0x669189, 0x8D26B6,
            0x159F62, 0x7B2DAC, 0x24577C, 0x8A34B1, 0x69838D, 0x783AA7,
            0xDC8CF2, 0x152660, 0xDE91DE, 0x6691A3, 0x661889, 0xDE91DC,
            0x6691E3, 0x669183, 0xDE18D8, 0x6691A3, 0xDE91BE, 0xDE91C1,
            0x661887, 0xDE43DE, 0x669189, 0xDE43DE, 0x66677E,
        ],
        [
            0x12AD5D, 0x274981, 0x274981, 0x12AD5D, 0x12AD5D, 0x274981,
            0x274981, 0x274981, 0x12AD5D, 0x12AD5D, 0x274981, 0x12AD5D,
            0x12AD5D, 0x274981, 0x12AD5D, 0x12AD5D, 0x12AD5D, 0x12AD5D,
            0x12AD5D, 0x12AD5D, 0x12AD5D, 0x12AD5D, 0x12AD5D, 0x12AD5D,
            0x12AD5D, 0x12AD5D, 0x12AD5D, 0x12AD5D, 0x12AD5D,
        ],
    ];

    internal static void Run(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        const int width = 400;
        var cases = new (UiColor Destination, UiColor Source)[]
        {
            (new(40, 184, 110, 165), new(210, 64, 156, 115)),
            (new(0, 255, 64, 140), new(255, 0, 240, 220)),
            (new(0, 255, 64, 140), new(255, 0, 240, 0))
        };
        var modes = Enum.GetValues<UiBrushBlendMode>();
        check(Expected.All(test => test.Length == modes.Length), "Reference pixels cover every brush blend mode");
        var canvas = new UiRect(0, 0, width, 220);
        var pixels = fixture.Capture(ui =>
        {
            var list = ui.GetWindowDrawList();
            list.AddRectFilled(canvas, new(39, 73, 129), ui.WhiteTextureId, canvas);
            var layers = new UiBrushStackLayer[2];
            for (var bank = 0; bank < cases.Length; bank++)
            {
                layers[0] = new(cases[bank].Destination, default, default, UiBrushBlendMode.SrcOver);
                for (var index = 0; index < modes.Length; index++)
                {
                    layers[1] = new(cases[bank].Source, default, default, modes[index]);
                    list.AddBrushStack(Bounds(bank, index), layers, ui.WhiteTextureId, canvas, 0);
                }
            }
        });

        for (var bank = 0; bank < cases.Length; bank++)
        for (var index = 0; index < modes.Length; index++)
        {
            var bounds = Bounds(bank, index);
            var offset = ((int)(bounds.Y + bounds.Height / 2) * width + (int)(bounds.X + bounds.Width / 2)) * 4;
            var rgb = (uint)(pixels[offset] << 16 | pixels[offset + 1] << 8 | pixels[offset + 2]);
            var expected = Expected[bank][index];
            bool Match(int shift) => Math.Abs((byte)(rgb >> shift) - (byte)(expected >> shift)) <= 2;
            check(Match(0) && Match(8) && Match(16), $"Brush blend {modes[index]} bank {bank} matches the reference pixel ({rgb:X6}/{expected:X6})");
        }
    }

    private static UiRect Bounds(int bank, int index) => new(6 + index % 10 * 36, 6 + bank * 64 + index / 10 * 19, 30, 16);
}
