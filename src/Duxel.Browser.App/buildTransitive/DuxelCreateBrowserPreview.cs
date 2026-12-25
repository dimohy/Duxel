using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

// Publish an additional local, single-file entry point. Keep the SDK's HTTP output intact.
public sealed class DuxelCreateBrowserPreview : Task
{
    [Required] public string WebRoot { get; set; }
    [Required] public string Bootstrap { get; set; }
    public ITaskItem[] Assets { get; set; }

    public override bool Execute()
    {
        const string marker = "<link rel=\"stylesheet\" href=\"./duxel/duxel.css\">";
        // The single file has nothing left to download.
        string html = Regex.Replace(Read("index.html"), "\\s*(?:<link rel=\"(?:module)?preload\"[^>]*>|<script src=\"\\./duxel/start\\.js\"></script>)", "");
        int at = html.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0)
        {
            Log.LogError("Missing Duxel stylesheet link in index.html.");
            return false;
        }
        if (File.Exists(Path.Combine(WebRoot, "game.ico")))
            html = html.Replace("\"./game.ico\"", "\"data:image/x-icon;base64," +
                Convert.ToBase64String(File.ReadAllBytes(Path.Combine(WebRoot, "game.ico"))) + "\"");
        at = html.IndexOf(marker, StringComparison.Ordinal);

        string boot = Read("_framework/dotnet.js");
        // A second publish to the same directory can leave obsolete fingerprinted files behind.
        var files = Directory.EnumerateFiles(Path.Combine(WebRoot, "_framework"))
            .Select(Path.GetFileName)
            .Where(name => name == "dotnet.js" || name == "duxel.assets" || boot.Contains("\"" + name + "\""))
            .Select(name => "_framework/" + name)
            .Concat(Directory.EnumerateFiles(Path.Combine(WebRoot, "duxel"), "*.js")
                .Select(file => "duxel/" + Path.GetFileName(file)).Where(name => name != "duxel/start.js"))
            .Concat((Assets ?? Array.Empty<ITaskItem>()).Select(item => item.ItemSpec.Replace('\\', '/')))
            .Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal);

        string target = Path.Combine(WebRoot, "preview.html");
        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = new StreamWriter(temporary, false, new UTF8Encoding(false)))
            {
                writer.Write(html.Substring(0, at));
                writer.Write("<style>");
                writer.Write(Read("duxel/duxel.css"));
                writer.WriteLine("</style>");
                writer.Write("<script type=\"application/json\" id=\"duxel-files\">{");
                bool first = true;
                foreach (string name in files)
                {
                    if (name.Split('/').Any(part => part == "" || part == "." || part == "..") ||
                        name.Any(c => !char.IsLetterOrDigit(c) && "-_./ ".IndexOf(c) < 0))
                        throw new InvalidDataException("Invalid Duxel preview asset name: " + name);
                    if (!first) writer.Write(',');
                    first = false;
                    writer.Write("\"" + name + "\":\"");
                    using var buffer = new MemoryStream();
                    using (var input = File.OpenRead(Path.Combine(WebRoot, name)))
                    using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, true))
                        input.CopyTo(gzip);
                    writer.Write(Convert.ToBase64String(buffer.GetBuffer(), 0, (int)buffer.Length));
                    writer.Write("\"");
                }
                writer.WriteLine("}</script>");
                writer.WriteLine("<script>");
                writer.WriteLine(File.ReadAllText(Bootstrap));
                writer.WriteLine("</script>");
                string tail = html.Substring(at + marker.Length);
                int body = tail.LastIndexOf("</body>", StringComparison.Ordinal);
                writer.Write(tail.Substring(0, body));
                writer.WriteLine("<template id=\"duxel-notices\"><pre>");
                foreach (var file in Directory.EnumerateFiles(Path.Combine(WebRoot, "ThirdParty"), "*.txt", SearchOption.AllDirectories)
                    .Concat(Directory.EnumerateFiles(WebRoot, "Duxel.*.txt"))
                    .OrderBy(file => file, StringComparer.Ordinal))
                {
                    writer.WriteLine(WebUtility.HtmlEncode(Path.GetFileName(file)));
                    writer.WriteLine(WebUtility.HtmlEncode(File.ReadAllText(file)));
                }
                writer.WriteLine("</pre></template>");
                writer.Write(tail.Substring(body));
            }
            if (File.Exists(target)) File.Replace(temporary, target, null);
            else File.Move(temporary, target);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        return true;
    }

    private string Read(string name) => File.ReadAllText(Path.Combine(WebRoot, name));
}
