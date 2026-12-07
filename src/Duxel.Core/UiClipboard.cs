namespace Duxel.Core;

public interface IUiClipboard
{
    /// <summary>Whether a plain-text paste is available.</summary>
    bool HasText() => !string.IsNullOrEmpty(GetText());
    string GetText();
    void SetText(string text);
}

