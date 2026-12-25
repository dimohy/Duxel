using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

// Request the startup files from the published page. A browser otherwise finds each module only after it has
// read the one that imports it, and asks for the program last. WebKit loads the files of preload links again when
// they are needed, and it takes modules of modulepreload links from an older version of the site. So start.js
// requests each large file once and hands it to assets.js. Only Chromium gets the list of modules. The script has
// a file of its own because many sites do not allow scripts inside a page.
public sealed class DuxelPreloadBrowser : Task
{
    [Required] public string WebRoot { get; set; }

    public override bool Execute()
    {
        const string marker = "<link rel=\"stylesheet\" href=\"./duxel/duxel.css\">";
        const string script = "<script src=\"./duxel/start.js\"></script>";
        string page = Path.Combine(WebRoot, "index.html");
        if (!File.Exists(page)) return true;
        // Remove what an earlier publish to the same folder has left, also the links of version 0.7.1 to 0.7.3.
        string html = Regex.Replace(File.ReadAllText(page).Replace(script, ""),
            "\\r?\\n[ \\t]*<link rel=\"(?:module)?preload\"[^>]* href=\"\\./(?:duxel|_framework)/[^\"]*\">", "");
        int at = html.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0) return true;

        var modules = Modules().Concat(new[] { "_framework/dotnet.runtime.js", "_framework/dotnet.native.js" });
        File.WriteAllText(Path.Combine(WebRoot, "duxel", "start.js"), string.Join("\n",
            "// Written when the app was published. See DuxelPreloadBrowser.cs.",
            "{",
            "    const address = name => new URL(\"../\" + name, document.currentScript.src).href;",
            "    globalThis.duxelFiles = {};",
            "    for (const name of [\"dotnet.native.wasm\", \"duxel.assets\", \"icudt.dat\"])",
            "        (globalThis.duxelFiles[name] = fetch(address(\"_framework/\" + name))).catch(() => { });",
            "    if (navigator.userAgentData) for (const name of [",
            "        " + string.Join(",\n        ", modules.Select(name => "\"" + name + "\"")),
            "    ]) document.head.append(Object.assign(document.createElement(\"link\"), { rel: \"modulepreload\", href: address(name) }));",
            "}", ""));
        // Behind the stylesheet, the script would wait for it.
        File.WriteAllText(page, html.Insert(at, script), new UTF8Encoding(false));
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
