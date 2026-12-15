namespace Duxel.Core;

public interface IUiClipboard
{
    /// <summary>Whether a plain-text paste is available.</summary>
    bool HasText() => !string.IsNullOrEmpty(GetText());
    string GetText();
    void SetText(string text);
}

// A browser can read the system clipboard only after an explicit request.
// The platform delivers the reply through the ordinary paste input path.
internal interface IUiDeferredPaste
{
    bool RequestPaste(string editor, UiTextSelection selection);
}

