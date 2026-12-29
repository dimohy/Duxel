using System.Text;
using Duxel.Core;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal sealed unsafe partial class MacPlatformBackend
{
    public IReadOnlyList<string> ShowFileDialog(UiFileDialogRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckThread();
        // File names may contain line breaks. NUL cannot occur in a path or a
        // validated filter and an empty entry terminates each pattern group.
        var names = new StringBuilder();
        foreach (var filter in request.Filters)
        {
            names.Append(filter.Name).Append('\0');
            foreach (string pattern in filter.Patterns) names.Append(pattern).Append('\0');
            names.Append('\0');
        }
        fixed (byte* filters = Encoding.UTF8.GetBytes(names.Append('\0').ToString()))
        {
            int length = dx_panel(_window, (int)request.Kind, request.AllowMultiple ? 1 : 0, request.Title,
                request.InitialDirectory, request.SuggestedFileName, request.DefaultExtension, filters, out var result);
            if (length < 0) throw new UiNativeFileDialogUnavailableException("AppKit could not open the file panel.");
            if (length == 0) return [];
            try { return Encoding.UTF8.GetString(result, length).Split('\0', StringSplitOptions.RemoveEmptyEntries); }
            finally { dx_free(result); }
        }
    }
}
