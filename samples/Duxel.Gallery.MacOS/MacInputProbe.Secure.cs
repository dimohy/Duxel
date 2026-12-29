#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    // Use only the Gallery's temporary fields and process-local clipboard.
    // Never send the source text or the rendered field to a diagnostic file.
    private IEnumerable<IEnumerable<int>> SecureInput()
    {
        foreach (string page in new[] { "Material 3 / SecureTextField", "Material 3 / OutlinedSecureTextField" })
        {
            yield return Page(page);
            foreach (var (field, clear) in new[] { ("가려진 입력", "접근 코드 지우기"), ("톤을 입힌 입력란", "톤을 입힌 입력란 지우기") })
            {
                bool Protected() => Node(field, Edit) is { IsPassword: true, Value: null };
                const string show = "접근 코드 표시";
                yield return Click(field, Edit);
                yield return Expect(field + " private", () => Protected() && Node(field, Edit).Focused);
                yield return Key(0, "a", 1);
                yield return Key(-1, "Duxel-42");
                _clipboard = "unchanged";
                yield return Key(0, "a", 1);
                yield return Key(8, "c", 1);
                yield return Expect(field + " blocks copy", () => _clipboard == "unchanged" && Protected());

                byte[] shown = [], hidden = [], restored = [], empty = [];
                yield return Click(show, Switch);
                yield return Expect(field + " revealed", () => Node(show, Switch).Checked == true && Protected());
                yield return FieldPixels(field, p => shown = p);
                yield return Click(show, Switch);
                yield return Expect(field + " hidden", () => Node(show, Switch).Checked == false && Protected());
                yield return FieldPixels(field, p => hidden = p);
                yield return Click(show, Switch);
                yield return FieldPixels(field, p => restored = p);
                if (shown.AsSpan().SequenceEqual(hidden) || !shown.AsSpan().SequenceEqual(restored))
                    throw new InvalidOperationException($"Show and hide did not restore the text image in {page} / {field}.");
                Passed(field + " masks and restores the rendered text");

                yield return Click(clear);
                yield return Click(show, Switch);
                yield return FieldPixels(field, p => empty = p);
                if (empty.AsSpan().SequenceEqual(hidden) || !Protected() || Node(show, Switch).Checked != false)
                    throw new InvalidOperationException($"Clear did not reset {page} / {field}.");
                Passed(field + " cleared");
            }
        }
    }

    private IEnumerable<int> FieldPixels(string name, Action<byte[]> receive)
    {
        foreach (int wait in Settle(450)) yield return wait;
        var b = Node(name, Edit).Bounds;
        float scale = _ui.ContentScale;
        int x = (int)((b.X + 10) * scale), y = (int)((b.Y + 12) * scale);
        int w = (int)((b.Width - 68) * scale), h = (int)((b.Height - 20) * scale);
        Begin("capture field " + name);
        _written = null;
        if (!Capture.Request(image =>
        {
            if (w <= 0 || h <= 0 || x < 0 || y < 0 || x + w > image.Width || y + h > image.Height)
                throw new InvalidOperationException("Expected the entire demo input to be visible.");
            var pixels = new byte[checked(w * h * 4)];
            for (int row = 0; row < h; ++row)
                image.RgbaPixels.AsSpan(((y + row) * image.Width + x) * 4, w * 4).CopyTo(pixels.AsSpan(row * w * 4));
            receive(pixels);
            _written = name;
        })) throw new InvalidOperationException("Capture already pending.");
        do { yield return 1; } while (_written != name);
    }
}
#endif
