using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

// Name every startup file in the published page. A browser otherwise finds each module only after it has
// read the one that imports it, and asks for the program last.
public sealed class DuxelPreloadBrowser : Task
{
    [Required] public string WebRoot { get; set; }

    public override bool Execute()
    {
        const string marker = "<link rel=\"stylesheet\" href=\"./duxel/duxel.css\">";
        string page = Path.Combine(WebRoot, "index.html");
        if (!File.Exists(page)) return true;
        // An earlier publish to the same folder may have left its own links.
        string html = Regex.Replace(File.ReadAllText(page),
            "\\r?\\n[ \\t]*<link rel=\"(?:module)?preload\"[^>]* href=\"\\./(?:duxel|_framework)/[^\"]*\">", "");
        int at = html.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0) return true;

        int line = html.LastIndexOf('\n', at) + 1;
        string indent = html.Substring(line, at - line);
        string start = (line > 1 && html[line - 2] == '\r' ? "\r\n" : "\n") + (indent.Trim().Length == 0 ? indent : "");
        var links = new StringBuilder();
        foreach (string name in new[] { "dotnet.native.wasm", "duxel.assets", "icudt.dat" })
            links.Append(start).Append("<link rel=\"preload\" as=\"fetch\" crossorigin href=\"./_framework/").Append(name).Append("\">");
        foreach (string name in Modules().Concat(new[] { "_framework/dotnet.runtime.js", "_framework/dotnet.native.js" }))
            links.Append(start).Append("<link rel=\"modulepreload\" href=\"./").Append(name).Append("\">");
        File.WriteAllText(page, html.Insert(at + marker.Length, links.ToString()), new UTF8Encoding(false));
        return true;
    }

    private List<string> Modules()
    {
        var names = new List<string> { "duxel/duxel.js" };
        for (int i = 0; i < names.Count; i++)
        {
            if (!names[i].StartsWith("duxel/", StringComparison.Ordinal)) continue;
            var address = new Uri("https://page.invalid/" + names[i]);
            foreach (Match match in Regex.Matches(File.ReadAllText(Path.Combine(WebRoot, names[i])),
                "^import\\s[^;]*?\\bfrom\\s+\"(\\.[^\"]+)\"", RegexOptions.Multiline))
            {
                string name = new Uri(address, match.Groups[1].Value).AbsolutePath.Substring(1);
                if (!names.Contains(name)) names.Add(name);
            }
        }
        return names;
    }
}
