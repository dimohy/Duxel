using System.Runtime.InteropServices;
using Duxel.Platform.Windows;

internal static unsafe partial class AccessibilityClientTests
{
    private static void CheckTextPattern2(Dictionary<string, nint> found, List<nint> owned, Action<bool, string> check)
    {
        var csharp = found["Native caret C#"];
        var yaml = found["Native caret YAML"];
        var password = found["Native caret password"];
        nint Own(nint pointer)
        {
            if (pointer == 0)
                throw new InvalidOperationException("UI Automation returned no text provider or range.");
            owned.Add(pointer);
            return pointer;
        }
        static int TextOf(nint range, out string text)
        {
            nint value = 0;
            var result = ((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Slot(range, 12))(range, -1, &value);
            try { text = value == 0 ? "" : Marshal.PtrToStringBSTR(value); }
            finally { if (value != 0) Marshal.FreeBSTR(value); }
            return result;
        }
        static string ReadText(nint range)
        {
            Ok(TextOf(range, out var text));
            return text;
        }
        nint Document(nint pattern)
        {
            nint document = 0;
            Ok(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(pattern, 7))(pattern, &document));
            return Own(document);
        }
        nint Caret(nint pattern, out bool active)
        {
            int focused = 0;
            nint range = 0;
            Ok(((delegate* unmanaged[Stdcall]<nint, int*, nint*, int>)Slot(pattern, 10))(pattern, &focused, &range));
            active = focused != 0;
            return Own(range);
        }
        nint Clone(nint range)
        {
            nint result = 0;
            Ok(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(range, 3))(range, &result));
            return Own(result);
        }
        static void MoveEndpoint(nint range, int endpoint, int offset)
        {
            int moved = 0;
            Ok(((delegate* unmanaged[Stdcall]<nint, int, int, int, int*, int>)Slot(range, 14))(range, endpoint, 0, offset, &moved));
            if (moved != offset)
                throw new InvalidOperationException("The native text range could not reach the requested character.");
        }
        static void SetEndpoint(nint range, int endpoint, nint reference, int referenceEndpoint)
            => Ok(((delegate* unmanaged[Stdcall]<nint, int, nint, int, int>)Slot(range, 15))(range, endpoint, reference, referenceEndpoint));
        void Select(nint document, int start, int end)
        {
            var selection = Clone(document);
            SetEndpoint(selection, 1, document, 0);
            MoveEndpoint(selection, 1, end);
            MoveEndpoint(selection, 0, start);
            Ok(((delegate* unmanaged[Stdcall]<nint, int>)Slot(selection, 16))(selection));
        }
        string Prefix(nint caret, nint document)
        {
            var prefix = Clone(caret);
            SetEndpoint(prefix, 0, document, 0);
            return ReadText(prefix);
        }
        static bool HasPattern(nint element, int id)
        {
            nint pattern = 0;
            Ok(((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Slot(element, 16))(element, id, &pattern));
            if (pattern == 0)
                return false;
            Marshal.Release(pattern);
            return true;
        }
        static void WaitFor(Func<bool> predicate)
        {
            var deadline = Environment.TickCount64 + 5000;
            while (!predicate())
            {
                if (Environment.TickCount64 >= deadline)
                    throw new TimeoutException("TextPattern2 test window did not publish its expected state.");
                Thread.Sleep(10);
            }
        }
        static void Focus(nint element)
        {
            Ok(((delegate* unmanaged[Stdcall]<nint, int>)Slot(element, 3))(element));
            WaitFor(() => Boolean(element, 30008));
        }

        var csharpText1 = Own(Pattern(csharp, 10014));
        var csharpText2 = Own(Pattern(csharp, 10024));
        var yamlText2 = Own(Pattern(yaml, 10024));
        var firstDocument = Document(csharpText1);
        var csharpDocument = Document(csharpText2);
        var yamlDocument = Document(yamlText2);
        check(Boolean(csharp, 30040) && Boolean(csharp, 30119) && Boolean(yaml, 30119)
            && ReadText(firstDocument) == "AB-12-34" && ReadText(csharpDocument) == "AB-12-34"
            && ReadText(yamlDocument) == "WX-YZ", "Native TextPattern and TextPattern2 expose the same formatted documents");

        Focus(csharp);
        Select(csharpDocument, 0, 4);
        var csharpCaret = Caret(csharpText2, out var csharpActive);
        check(csharpActive && ReadText(csharpCaret) == "" && Prefix(csharpCaret, csharpDocument) == "AB-1",
            "The focused C# field returns an empty caret range at the displayed selection end");
        Focus(yaml);
        Select(yamlDocument, 1, 4);
        var yamlCaret = Caret(yamlText2, out var yamlActive);
        var unfocused = Caret(csharpText2, out csharpActive);
        check(yamlActive && ReadText(yamlCaret) == "" && Prefix(yamlCaret, yamlDocument) == "WX-Y"
            && !csharpActive && Prefix(unfocused, csharpDocument) == "AB-1",
            "The YAML field reports native focus while the C# field retains its own inactive caret");

        nint annotationRange = 0;
        var annotation = ((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(csharpText2, 9))(csharpText2, yaml, &annotationRange);
        check(annotation == UiaNative.InvalidArgument && annotationRange == 0,
            "A regular sibling control cannot be used as an annotation to obtain text");

        var valuePattern = Own(Pattern(csharp, 10002));
        var value = Marshal.StringToBSTR("ZX9876");
        try { Ok(((delegate* unmanaged[Stdcall]<nint, nint, int>)Slot(valuePattern, 3))(valuePattern, value)); }
        finally { Marshal.FreeBSTR(value); }
        WaitFor(() => Text(csharp, 30045) == "ZX-98-76");
        var replacement = Document(csharpText2);
        check(TextOf(csharpCaret, out _) == UiaNative.Unavailable && ReadText(replacement) == "ZX-98-76",
            "A previously returned caret cannot read a replacement text snapshot");

        check(Boolean(password, 30019) && !Boolean(password, 30040) && !Boolean(password, 30119)
            && !HasPattern(password, 10014) && !HasPattern(password, 10024) && Text(password, 30045).Length == 0,
            "A shown password exposes neither native text pattern nor its plaintext value");

        var finish = Own(Pattern(found["Finish"], 10000));
        Ok(((delegate* unmanaged[Stdcall]<nint, int>)Slot(finish, 3))(finish));
    }
}
