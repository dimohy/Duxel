using System.Reflection;
using System.Runtime.Loader;
using Duxel.Dsl.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class DslGeneratorTests
{
    internal static void Run(Action<bool, string> check, MetadataReference[] references, CSharpParseOptions options)
    {
        const string settings = """
            schema: 1
            screen: Settings
            using: [Fluent]
            state:
              Status: Ready
            view:
              Dux.Column:
                spacing: 12
                children:
                  - Input:
                      label: Email
                      value: { bind: Email }
                  - Switch:
                      label: Enable
                      value: { bind: Enabled }
                  - Text:
                      text: { read: Status }
                  - Button:
                      label: Save
                      onClick: Save
            """;
        const string about = """
            schema: 1
            screen: About
            view:
              Fluent.Text:
                text: About
            """;
        const string consumer = """
            using Duxel.Generated.Views;

            public static class Probe
            {
                public static bool Run()
                {
                    using var first = SettingsView.Create(state => state.Status.Value = state.Email.Value);
                    using var second = SettingsView.Create(_ => { });
                    using var about = AboutView.Create();
                    first.State.Email.Binding.Value = "changed";
                    first.State.Enabled.Value = true;
                    return first.State.Email.Value == "changed" && first.State.Enabled.Binding.Value
                        && second.State.Email.Value == "" && !second.State.Enabled.Value
                        && first.State.Status.Value == "Ready";
                }
            }
            """;

        (Compilation Compilation, GeneratorDriverRunResult Result) GenerateWithOptions(string source,
            CSharpParseOptions parseOptions, params AdditionalText[] files)
        {
            var syntax = CSharpSyntaxTree.ParseText(source, parseOptions);
            var compilation = CSharpCompilation.Create("DslConsumer" + Guid.NewGuid().ToString("N"),
                [syntax], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            GeneratorDriver driver = CSharpGeneratorDriver.Create(
                [new DslGenerator().AsSourceGenerator()], files, parseOptions);
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var updated, out _);
            return (updated, driver.GetRunResult());
        }

        (Compilation Compilation, GeneratorDriverRunResult Result) Generate(string source, params AdditionalText[] files)
            => GenerateWithOptions(source, options, files);

        var valid = Generate(consumer, new ViewFile("Settings.duxel", settings), new ViewFile("About.duxel", about));
        var errors = valid.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        check(valid.Result.Diagnostics.Length == 0 && errors.Length == 0 && valid.Result.GeneratedTrees.Length == 3,
            "two Fluent DSL screens compile with typed state, existing widget factories and their shared host: " + string.Join("; ", errors.Select(d => d.ToString())));
        var names = valid.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()).ToArray();
        var settingsSource = names.Single(text => text.Contains("class SettingsState"));
        check(settingsSource.Contains("Fluent.Input(") && settingsSource.Contains("state.Email.Binding")
            && settingsSource.Contains("state.Enabled.Binding") && settingsSource.Contains("() => state.Status.Value")
            && !names.Any(text => text.Contains("YamlDotNet")),
            "generated Fluent DSL uses direct C# API calls and no runtime YAML dependency");
        var mixed = Generate("", new ViewFile("Mixed.duxel", """
            schema: 1
            screen: Mixed
            using: [Fluent, Material, Dux]
            state:
              Value: AVAV
            view:
              Dux.Column:
                - Fluent.Text: { text: Fluent title }
                - Material.Text: { text: Material title }
                - Fluent.TextField:
                    label: Shared shaping
                    text: { bind: Value }
                    inputOptions: { shaping: { fontFeatureSettings: "'kern' off", localeList: en-US } }
            """));
        var mixedErrors = mixed.Result.Diagnostics.Concat(mixed.Compilation.GetDiagnostics())
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        var mixedView = mixed.Result.GeneratedTrees.SingleOrDefault(tree =>
            tree.FilePath.EndsWith("Mixed.View.g.cs", StringComparison.Ordinal));
        check(mixedErrors.Length == 0 && mixedView is not null,
            "the shared DSL compiles both design systems in one view: " + string.Join("; ", mixedErrors.Select(d => d.ToString())));
        var mixedModel = mixed.Compilation.GetSemanticModel(mixedView!);
        var widgetFactories = mixedView!.GetRoot().DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax>()
            .Select(invocation => mixedModel.GetSymbolInfo(invocation).Symbol)
            .OfType<IMethodSymbol>()
            .Select(method => (method.ContainingType.Name, method.Name))
            .ToHashSet();
        check(widgetFactories.Contains(("Fluent", "Text")) && widgetFactories.Contains(("Material", "Text"))
            && widgetFactories.Contains(("Fluent", "TextField")),
            "the shared DSL calls the Fluent and Material widget factories");
        using (var stream = new MemoryStream())
        {
            var result = valid.Compilation.Emit(stream);
            check(result.Success, "compiled multi-file Fluent DSL emits a loadable assembly");
            stream.Position = 0;
            var loaded = AssemblyLoadContext.Default.LoadFromStream(stream);
            check(loaded.GetType("Probe")!.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, null) is true, "generated per-screen states share two-way bindings and isolate instances");
        }

        const string debugConsumer = """
            using Duxel.Generated.Views;

            public static class Probe
            {
                public static bool Run()
                {
                    // Hot Reload can supply a new field to an object whose constructor has already run.
                    var state = (SettingsState)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(SettingsState));
                    var status = state.Status;
                    if (status.Value != "Ready" || state.Enabled.Value)
                        return false;
                    state.Status.Value = "kept";
                    return ReferenceEquals(status, state.Status) && state.Status.Value == "kept";
                }
            }
            """;
        var debug = GenerateWithOptions(debugConsumer, options.WithPreprocessorSymbols("DEBUG"),
            new ViewFile("Settings.duxel", settings));
        using (var stream = new MemoryStream())
        {
            var emit = debug.Compilation.Emit(stream);
            var initialized = false;
            if (emit.Success)
            {
                stream.Position = 0;
                var loaded = AssemblyLoadContext.Default.LoadFromStream(stream);
                initialized = loaded.GetType("Probe")!.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!
                    .Invoke(null, null) is true;
            }
            check(initialized, "debug state initializes new fields without rerunning the constructor and retains live values: "
                + string.Join("; ", emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        }

        var qualified = settings.ReplaceLineEndings("\n").Replace("using: [Fluent]\n", "", StringComparison.Ordinal);
        foreach (var widget in new[] { "Input", "Switch", "Text", "Button" })
            qualified = qualified.Replace($"- {widget}:", $"- Fluent.{widget}:", StringComparison.Ordinal);
        var explicitNames = Generate("", new ViewFile("Settings.duxel", qualified));
        check(explicitNames.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() == settingsSource),
            "file-local Fluent imports and qualified names generate identical code");

        const string common = """
            schema: 1
            screen: Profile
            state:
              Name: "Duxel"
              Alerts: true
              Delivery: { type: 'string?', initial: daily }
            view:
              Column:
                - $spacing: 8
                - TextField: { label: Name, value: { bind: Name } }
                - RadioGroup:
                    label: Frequency
                    selection: { bind: Delivery }
                    items:
                      - { value: daily, label: Daily }
                      - { value: weekly, label: Weekly, enabled: false }
                - Row:
                    - Switch: { label: Alerts, value: { bind: Alerts } }
                    - Button: { label: Save, onClick: Save }
            """;
        var commonResult = Generate("", new ViewFile("Profile.duxel", common));
        var commonSource = commonResult.Result.GeneratedTrees.Select(tree => tree.GetText().ToString())
            .SingleOrDefault(text => text.Contains("class ProfileState")) ?? "";
        check(!commonResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && commonSource.Contains("Dux.Column(") && commonSource.Contains("Dux.Row(")
            && commonSource.Contains("Widget.@Button(") && commonSource.Contains("Widget.@TextField(")
            && commonSource.Contains("Widget.@Switch(") && commonSource.Contains("Widget.@RadioGroup(")
            && !commonSource.Contains("Fluent.") && !commonSource.Contains("Material.") && !commonSource.Contains("Glass."),
            "No using declaration is needed for shared widgets and layout: " + string.Join(", ", commonResult.Result.Diagnostics)
                + string.Join(", ", commonResult.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)));
        var explicitCommon = common;
        foreach (var widget in new[] { "Column", "Row", "Switch", "TextField", "RadioGroup", "Button" })
            explicitCommon = explicitCommon.Replace(widget + ":", (widget is "Column" or "Row" ? "Dux." : "Widget.") + widget + ":", StringComparison.Ordinal);
        var commonQualified = Generate("", new ViewFile("Profile.duxel", explicitCommon));
        check(commonQualified.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() == commonSource),
            "Qualified and unqualified common widgets generate identical C#");
        var imported = Generate("", new ViewFile("Profile.duxel",
            common.Replace("view:", "using: [Dux, Widget]\nview:", StringComparison.Ordinal)));
        check(imported.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() == commonSource),
            "Existing Dux and Widget import lists still compile unchanged");

        foreach (var group in new[] { "Widget", "Dux" })
        {
            var one = Generate("", new ViewFile("Profile.duxel",
                common.Replace("view:", $"using: [{group}]\nview:", StringComparison.Ordinal)));
            check(one.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() == commonSource),
                $"Importing only {group} still resolves common layout and controls");
        }
        var shortFluent = Generate("", new ViewFile("Settings.duxel", settings.Replace("Dux.Column:", "Column:", StringComparison.Ordinal)));
        check(shortFluent.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() == settingsSource),
            "Explicit Fluent controls take precedence without requiring a Dux import for layout");
        var strict = Generate("", new ViewFile("Profile.duxel",
            common.Replace("view:", "using: []\nview:", StringComparison.Ordinal)));
        check(strict.Result.Diagnostics.Any(d => d.GetMessage().Contains("Unknown widget 'Column'", StringComparison.Ordinal)),
            "An explicit empty import list keeps the qualified-only scope");
        var conflict = Generate("", new ViewFile("Profile.duxel",
            "schema: 1\nscreen: Profile\nusing: [Fluent, Widget]\nview:\n  Button: { label: Save, onClick: Save }"));
        check(conflict.Result.Diagnostics.Any(d => d.GetMessage().Contains("Ambiguous widget 'Button'", StringComparison.Ordinal)
            && d.GetMessage().Contains("Fluent.Button", StringComparison.Ordinal)
            && d.GetMessage().Contains("Widget.Button", StringComparison.Ordinal)),
            "Conflicts between explicitly imported controls still require qualification: " + string.Join(", ", conflict.Result.Diagnostics));

        const string reusableCard = """
            schema: 1
            component: StatusCard
            using: [Dux, Fluent]
            inputs:
              Title: string
              Enabled: { type: bool, bind: true }
            state:
              Pinned: false
            actions: [Open]
            view:
              Column:
                - $spacing: 8
                - Text: { text: { read: Title } }
                - Switch: { label: Enabled, value: { bind: Enabled } }
                - Switch: { label: Pinned, value: { bind: Pinned } }
                - Button: { label: Open, onClick: Open }
            """;
        const string composed = """
            schema: 1
            component: Cards
            using: [Dux, Fluent]
            state:
              Caption: Second card
              First: true
              Second: false
            actions: [OpenFirst, OpenSecond]
            view:
              Column:
                - StatusCard: { Title: First card, Enabled: { bind: First }, onOpen: OpenFirst }
                - Components.StatusCard: { Title: { read: Caption }, Enabled: { bind: Second }, onOpen: OpenSecond }
                - Switch: { label: First, value: { bind: First } }
                - Switch: { label: Second, value: { bind: Second } }
            """;
        const string composedScreen = """
            schema: 1
            screen: Overview
            view:
              Cards: { onOpenFirst: Inspect, onOpenSecond: Inspect }
            """;
        const string componentConsumer = """
            using Duxel.Core;
            using Duxel.Generated.Views;

            public static class Probe
            {
                public static bool Run()
                {
                    using var screen = OverviewView.Create(_ => { });
                    var opened = 0;
                    using var root = (UiMultiChildWidget)CardsView.CreateWidget(() => opened += 1, () => opened += 10);
                    var left = ((UiMultiChildWidget)root.Children[0]).Children;
                    var right = ((UiMultiChildWidget)root.Children[1]).Children;
                    var first = ((UiFluentSwitch)root.Children[2]).Value;
                    var second = ((UiFluentSwitch)root.Children[3]).Value;
                    var leftEnabled = ((UiFluentSwitch)left[1]).Value;
                    var rightEnabled = ((UiFluentSwitch)right[1]).Value;
                    var leftPinned = ((UiFluentSwitch)left[2]).Value;
                    var rightPinned = ((UiFluentSwitch)right[2]).Value;
                    if (!leftEnabled.Value || rightEnabled.Value || leftPinned.Value || rightPinned.Value)
                        return false;
                    leftEnabled.Value = false;
                    second.Value = true;
                    leftPinned.Value = true;
                    ((UiFluentButton)left[3]).Activated!();
                    ((UiFluentButton)right[3]).Activated!();
                    return !first.Value && rightEnabled.Value && leftPinned.Value && !rightPinned.Value && opened == 11;
                }
            }
            """;
        AdditionalText[] componentFiles =
            [new ViewFile("Overview.duxel", composedScreen), new ViewFile("Cards.duxel", composed), new ViewFile("Status.duxel", reusableCard)];
        foreach (var configuration in new[] { options, options.WithPreprocessorSymbols("DEBUG") })
        {
            var reusable = GenerateWithOptions(componentConsumer, configuration, componentFiles);
            using var stream = new MemoryStream();
            var emit = reusable.Compilation.Emit(stream);
            var executed = false;
            if (emit.Success)
            {
                stream.Position = 0;
                executed = AssemblyLoadContext.Default.LoadFromStream(stream).GetType("Probe")!.GetMethod("Run")!
                    .Invoke(null, null) is true;
            }
            check(executed && reusable.Result.Diagnostics.IsEmpty,
                "YAML components compose across files, forward actions and two-way state, and isolate local state: "
                + string.Join("; ", emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        }

        var invalidComponents = new (string File, string Body, string Message)[]
        {
            ("Status.duxel", reusableCard.Replace("text: { read: Title }", "text: Title", StringComparison.Ordinal)
                .Replace("value: { bind: Enabled }", "value: { bind: Title }", StringComparison.Ordinal), "read-only"),
            ("Status.duxel", reusableCard.Replace("onClick: Open", "onClick: Missing", StringComparison.Ordinal), "must be declared in 'actions'"),
            ("Cards.duxel", composed.Replace("Title: First card, ", "", StringComparison.Ordinal), "Missing 'Title'"),
            ("Cards.duxel", composed.Replace("First: true", "First: Wrong", StringComparison.Ordinal), "is used as Bool"),
            ("Cards.duxel", composed.Replace("StatusCard: { Title: First card, Enabled: { bind: First }, onOpen: OpenFirst }",
                "Cards: { onOpenFirst: OpenFirst, onOpenSecond: OpenSecond }", StringComparison.Ordinal), "reference cycle"),
            ("Status.duxel", reusableCard[..reusableCard.IndexOf("view:", StringComparison.Ordinal)]
                + "view:\n  Cards: { onOpenFirst: Open, onOpenSecond: Open }",
                "reference cycle")
        };
        foreach (var (file, body, message) in invalidComponents)
        {
            var inputs = componentFiles.Select(input => input.Path == file ? new ViewFile(file, body) : input).ToArray();
            var invalid = Generate("", inputs);
            check(invalid.Result.Diagnostics.Any(d => d.Id == "DUXFD001" &&
                    d.Location.GetLineSpan().Path == file && d.GetMessage().Contains(message, StringComparison.Ordinal)),
                $"YAML components report '{message}' in {file}");
        }

        const string optionRows = """
            schema: 1
            screen: OptionRows
            using: [Fluent, Dux]
            state:
              Location: { type: 'string?', initial: null }
              Suggestion: { type: 'string?', initial: null }
              Query: ""
            view:
              Column:
                children:
                  - Dropdown:
                      label: Work site
                      selection: { bind: Location }
                      options: { width: 205, matchAnchorWidth: true }
                      items:
                        - value: main
                          text: Main campus
                          description: North entrance
                          slots:
                            label: { Text: { text: Main } }
                            supporting: { Text: { text: North } }
                  - Combobox:
                      label: Find site
                      text: { bind: Query }
                      selection: { bind: Suggestion }
                      options: { field: { width: 180 }, emptyText: No sites }
                      items:
                        - value: remote
                          text: Remote site
                          enabled: false
                          slots:
                            trailing: { Text: { text: Closed } }
            """;
        var optionsView = Generate("", new ViewFile("OptionRows.duxel", optionRows));
        var optionErrors = optionsView.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        var optionSource = string.Join("\n", optionsView.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()));
        check(optionsView.Result.Diagnostics.Length == 0 && optionErrors.Length == 0 &&
            optionSource.Contains("Fluent.@Dropdown(") && optionSource.Contains("Fluent.@Combobox(") &&
            optionSource.Contains("UiSelectOption") && optionSource.Contains("UiDropdownOptions") &&
            optionSource.Contains("UiMenuItemSlots") && optionSource.Contains("state.Suggestion.Binding"),
            "Fluent dropdown and combobox YAML compiles shared option slots and typed bindings: " +
            string.Join(", ", optionsView.Result.Diagnostics.Concat(optionErrors).Select(error => error.ToString())));

        const string menus = """
            schema: 1
            screen: Menus
            using: [Fluent, Dux]
            view:
              Dux.Column:
                - Fluent.Menu:
                    label: Fluent menu
                    anchor: { Button: { label: Open, onClick: Open } }
                    expanded: { bind: Expanded }
                    choices: [Save, Export]
                    selected: { bind: Chosen }
                    onDismissRequest: Close
                    useWindowWorkArea: true
                    dismissOnBack: true
                    maximumWidth: 120
                - Dux.Menu:
                    label: Themed menu
                    anchor: { Text: { text: Anchor } }
                    expanded: { bind: ThemedExpanded }
                    choices: [Save]
                    selected: { bind: ThemedChosen }
                - Fluent.TabList:
                    label: Documents
                    labels: [Files, Recent, Shared]
                    selected: { bind: Tab }
                    scroll: { edgePadding: 20, minimumTabWidth: 104, centerSelectedTab: true }
            """;
        var menusResult = Generate("", new ViewFile("Menus.duxel", menus));
        var menuErrors = menusResult.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        check(menusResult.Result.Diagnostics.Length == 0 && menuErrors.Length == 0
            && menusResult.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()).Any(source =>
                source.Contains("Fluent.@Menu(") && source.Contains("Dux.@Menu(")
                && source.Contains("state.Expanded.Binding") && source.Contains("state.Chosen.Binding")
                && source.Contains("@dismissOnBack: true") && source.Contains("@maximumWidth: 120f")
                && source.Contains("Fluent.@TabList(") && source.Contains("@MinimumTabWidth: 104f")
                && source.Contains("state.Tab.Binding")),
            "Fluent and Dux menu and tab factories compile with typed bindings: "
            + string.Join("; ", menuErrors.Select(d => d.ToString())));

        const string padded = """
            schema: 1
            screen: Padded
            using: [Fluent, Dux]
            view:
              ScrollView:
                child:
                  Padding:
                    all: 8
                    child:
                      Row:
                        spacing: 6
                        children:
                          - Input:
                              label: First
                              value: { bind: Shared }
                          - Input:
                              label: Second
                              value: { bind: Shared }
            """;
        var paddedResult = Generate("", new ViewFile("Padded.duxel", padded));
        var paddedTree = paddedResult.Result.GeneratedTrees.Single(tree => tree.GetText().ToString().Contains("class PaddedState"));
        var paddedSource = paddedTree.GetText().ToString();
        check(!paddedResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && paddedSource.Contains("Dux.Padding(") && paddedSource.Contains("Dux.Row(")
            && paddedSource.Split("state.Shared.Binding").Length == 3
            && paddedTree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.PropertyDeclarationSyntax>()
                .Count(property => property.Identifier.ValueText == "Shared") == 1,
            "Dux layout imports compose with Fluent controls and repeated binds reuse one generated state");

        const string pageSwitch = """
            schema: 1
            screen: Pages
            using: [Fluent, Dux]
            state:
              Page: 0
            view:
              PageSwitch:
                selected: { ref: Page }
                children:
                  - Text: { text: First page }
                  - Text: { text: Second page }
            """;
        var switchResult = Generate("", new ViewFile("Pages.duxel", pageSwitch));
        check(!switchResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && switchResult.Result.GeneratedTrees.Any(tree => tree.GetText().ToString()
                .Contains("Dux.PageSwitch(state.Page, () => global::Duxel.Core.Fluent.Text(")),
            "PageSwitch shares generated state and emits a factory for each lazily constructed page");
        var wrongPageType = Generate("", new ViewFile("Pages.duxel", pageSwitch.Replace("Page: 0", "Page: false", StringComparison.Ordinal)));
        check(wrongPageType.Result.Diagnostics.Any(d => d.Id == "DUXFD001" && d.GetMessage().Contains("State 'Page'")),
            "PageSwitch diagnoses a non-integer page state at compile time");

        const string motion = """
            schema: 1
            screen: Motion
            using: [Fluent, Dux]
            state:
              Moving: false
            view:
              Animate:
                active: { ref: Moving }
                durationMs: 480
                curve: [0.2, 0, 0, 1]
                from: { scale: 0.92, opacity: 0.65 }
                to: { x: -28, y: 6, scale: 1.04, rotation: -4 }
                Button: { label: Preview, onClick: Apply }
            """;
        var motionResult = Generate("", new ViewFile("Motion.duxel", motion));
        check(motionResult.Result.Diagnostics.Length == 0
            && !motionResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && motionResult.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() is var source
                && source.Contains("Dux.Animate(global::Duxel.Core.Fluent.Button")
                && source.Contains("state.Moving, new global::Duxel.Core.UiWidgetPose(-28f, 6f, 1.04f, -4f, 1f)")
                && source.Contains("UiCubicBezier(0.2f, 0f, 0f, 1f)")),
            "YAML motion emits one Core animation with a typed state, action, poses and Bézier curve");
        var namedMotion = motion.Replace("curve: [0.2, 0, 0, 1]", "easing: InOutSine", StringComparison.Ordinal)
            .Replace("durationMs: 480", "clipToBounds: true", StringComparison.Ordinal);
        var namedMotionResult = Generate("", new ViewFile("Motion.duxel", namedMotion));
        check(namedMotionResult.Result.Diagnostics.Length == 0
            && !namedMotionResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && namedMotionResult.Result.GeneratedTrees.Any(tree => tree.GetText().ToString()
                .Contains("UiAnimationEasing.InOutSine), true)")), "YAML motion accepts a named easing and clips to the original slot");
        foreach (var (original, invalid, message) in new[]
        {
            ("Moving: false", "Moving: 1", "State 'Moving'"),
            ("ref: Moving", "ref: Missing", "Unknown state 'Missing'"),
            ("durationMs: 480", "durationMs: -1", "non-negative"),
            ("scale: 0.92", "scale: 0", "'scale'"),
            ("opacity: 0.65", "opacity: 1.1", "'opacity'"),
            ("curve: [0.2, 0, 0, 1]", "curve: [0.2, 0, 1]", "requires [x1, y1, x2, y2]"),
            ("curve: [0.2, 0, 0, 1]", "curve: [1.2, 0, 0, 1]", "Curve controls"),
            ("curve: [0.2, 0, 0, 1]", "easing: Unknown", "'easing' must"),
            ("durationMs: 480", "easing: Linear", "Choose either"),
            ("durationMs: 480", "clipToBounds: yes", "'clipToBounds' must be true or false"),
        })
        {
            var invalidResult = Generate("", new ViewFile("Motion.duxel", motion.Replace(original, invalid, StringComparison.Ordinal)));
            check(invalidResult.Result.Diagnostics.Any(d => d.Id == "DUXFD001"
                && d.Location.GetLineSpan().Path.EndsWith("Motion.duxel", StringComparison.Ordinal)
                && d.GetMessage().Contains(message, StringComparison.Ordinal)), $"YAML motion diagnoses {invalid}");
        }

        const string compactPadded = """
            schema: 1
            screen: Padded
            using: [Fluent, Dux]
            view:
              ScrollView:
                Padding:
                  all: 8
                  Row:
                    - spacing: 6
                    - Input: { label: First, value: { bind: Shared } }
                    - Input: { label: Second, value: { bind: Shared } }
            """;
        var compactResult = Generate("", new ViewFile("Padded.duxel", compactPadded));
        check(compactResult.Result.Diagnostics.Length == 0
            && !compactResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && compactResult.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() == paddedSource),
            "implicit nested children and sequence options preserve layout order and repeated bindings");

        const string markedPadded = """
            schema: 1
            screen: Padded
            using: [Fluent, Dux]
            view:
              ScrollView:
                Padding:
                  $all: 8
                  Row:
                    - Input: { label: First, value: { bind: Shared } }
                    - $spacing: 6
                    - Input: { label: Second, value: { bind: Shared } }
            """;
        var markedResult = Generate("", new ViewFile("Padded.duxel", markedPadded));
        check(markedResult.Result.Diagnostics.Length == 0
            && !markedResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && markedResult.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() == paddedSource),
            "marked layout properties can share a depth with repeated children and generate the same bindings and layout");

        var markedMapping = Generate("", new ViewFile("Padded.duxel",
            padded.Replace("spacing: 6", "$spacing: 6", StringComparison.Ordinal)));
        check(markedMapping.Result.Diagnostics.Length == 0
            && markedMapping.Result.GeneratedTrees.Any(tree => tree.GetText().ToString() == paddedSource),
            "marked layout properties also work with an explicit children mapping");

        var duplicateMarkedProperty = Generate("", new ViewFile("Padded.duxel",
            compactPadded.Replace("- spacing: 6", "- { spacing: 6, $spacing: 7 }", StringComparison.Ordinal)));
        check(duplicateMarkedProperty.Result.Diagnostics.Any(d => d.Id == "DUXFD001" &&
            d.GetMessage().Contains("Duplicate layout property 'spacing'", StringComparison.Ordinal)),
            "marked and ordinary spellings of the same layout property are diagnosed as duplicates");

        var markedChild = Generate("", new ViewFile("Padded.duxel",
            markedPadded.Replace("$spacing: 6", "$children: []", StringComparison.Ordinal)));
        check(markedChild.Result.Diagnostics.Any(d => d.Id == "DUXFD001" &&
            d.GetMessage().Contains("Unknown layout property '$children'", StringComparison.Ordinal)),
            "the dollar prefix cannot turn a child slot into a layout property");

        const string optionalFactory = """
            #nullable enable
            [assembly: System.Reflection.AssemblyMetadata("Duxel.Dsl.WidgetSet.Example", "ExampleWidgets")]
            public enum ExampleMark { Add, Check }
            [Duxel.Core.UiDslOptions]
            public sealed record ExampleOptions(float DurationSeconds, ExampleMark Mark = ExampleMark.Add,
                ExampleNested? Nested = null, ExampleNested[]? Layers = null, float[]? Intervals = null)
            {
                [Duxel.Core.UiDslOptions]
                public string? SuggestionLabel { get; init; }
                [Duxel.Core.UiDslOptions]
                public Duxel.Core.UiWidget? Content { get; init; }
                [Duxel.Core.UiDslOptions]
                public Duxel.Core.UiCubicBezier? Curve { get; init; }
                public string? CSharpOnly { get; init; }
            }
            [Duxel.Core.UiDslOptions]
            public sealed record ExampleNested(bool Enabled = true, Duxel.Core.UiColor? Tint = null);
            [Duxel.Core.UiDslOptions]
            public sealed record PlatformOptions(
                [Duxel.Core.UiDslIgnore] System.Func<bool>? Probe = null, bool Enabled = true);
            public static class ExampleWidgets
            {
                public static Duxel.Core.UiWidget Platform(
                    [Duxel.Core.UiDslIgnore] System.Func<bool>? probe = null, PlatformOptions? options = null)
                    => Duxel.Core.Dux.SizedBox();
                public static Duxel.Core.UiWidget Required([Duxel.Core.UiDslIgnore] int count)
                    => Duxel.Core.Dux.SizedBox();
                public static Duxel.Core.UiWidget OptionalAction(System.Action? onActivate = null) => Duxel.Core.Dux.SizedBox();
                public static Duxel.Core.UiWidget OptionalMark(ExampleMark? mark = null) => Duxel.Core.Dux.SizedBox();
                public static Duxel.Core.UiWidget OptionalWidth(float width) => Duxel.Core.Dux.SizedBox(width: width);
                public static Duxel.Core.UiWidget OptionalWidth(float? width = null) => Duxel.Core.Dux.SizedBox(width: width);
                public static Duxel.Core.UiWidget AmbiguousWidth(float? width) => Duxel.Core.Dux.SizedBox(width: width);
                public static Duxel.Core.UiWidget AmbiguousWidth(string width) => Duxel.Core.Dux.SizedBox();
                public static Duxel.Core.UiWidget Styled(ExampleOptions options) => Duxel.Core.Dux.SizedBox();
                public static Duxel.Core.UiWidget Interactive(Duxel.Core.UiInteractionSource? interactionSource = null)
                    => Duxel.Core.Dux.SizedBox();
                public static Duxel.Core.UiWidget OptionalChoice(Duxel.Core.UiBinding<string?> selected)
                    => Duxel.Core.Dux.SizedBox();
            }
            """;
        const string platform = """
            schema: 1
            screen: PlatformView
            using: [Example]
            view:
              Platform: { options: { enabled: false } }
            """;
        var platformResult = Generate(optionalFactory, new ViewFile("Platform.duxel", platform));
        check(platformResult.Result.Diagnostics.Length == 0 &&
            !platformResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            platformResult.Result.GeneratedTrees.Any(tree => tree.GetText().ToString()
                .Contains("Platform(@options: new global::PlatformOptions(@Enabled: false)")),
            "An ignored optional parameter keeps the declared C# default in factories and nested options");
        var required = Generate(optionalFactory, new ViewFile("Platform.duxel",
            platform.Replace("Platform: { options: { enabled: false } }", "Required: { count: 1 }", StringComparison.Ordinal)));
        check(required.Result.Diagnostics.Length == 0 &&
            required.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("Required(@count: 1)")),
            "A required argument remains available even with an ignore annotation");
        foreach (var invalid in new[] { "Platform: { probe: true }", "Platform: { options: { probe: true } }", "Required: {}" })
        {
            var yaml = platform.Replace("Platform: { options: { enabled: false } }", invalid, StringComparison.Ordinal);
            var invalidResult = Generate(optionalFactory, new ViewFile("Platform.duxel", yaml));
            check(invalidResult.Result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error &&
                d.GetMessage().Contains(invalid.StartsWith("Required", StringComparison.Ordinal) ? "supported signature of 'Example.Required'" : "probe",
                    StringComparison.Ordinal)),
                "YAML cannot supply an ignored value or omit a required argument: " + invalid + " " +
                string.Join(", ", invalidResult.Result.Diagnostics));
        }

        const string callbacks = """
            schema: 1
            screen: OptionalCallback
            using: [Example, Dux]
            view:
              Column:
                - OptionalAction: {}
                - OptionalAction: { onActivate: Activate }
                - OptionalMark: {}
                - OptionalMark: { mark: Check }
                - OptionalMark: { mark: null }
            """;
        var optionalResult = Generate(optionalFactory, new ViewFile("OptionalCallback.duxel", callbacks));
        var optionalErrors = optionalResult.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        check(optionalResult.Result.Diagnostics.Length == 0 && optionalErrors.Length == 0 &&
            optionalResult.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("OptionalAction(@onActivate:")),
            "extension widgets accept an optional nullable action with or without a YAML callback: " +
            string.Join("; ", optionalErrors.Select(diagnostic => diagnostic.ToString())));
        var optionalSource = string.Join("\n", optionalResult.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()));
        check(optionalSource.Contains("OptionalMark()") && optionalSource.Contains("OptionalMark(@mark: global::ExampleMark.@Check)") &&
            optionalSource.Contains("OptionalMark(@mark: null)"),
            "extension widgets can omit a nullable enum or pass its named value or null");

        const string widths = """
            schema: 1
            screen: OptionalWidth
            using: [Example, Dux]
            view:
              Column:
                - OptionalWidth: {}
                - OptionalWidth: { width: 200 }
                - OptionalWidth: { width: null }
            """;
        var widthResult = Generate(optionalFactory, new ViewFile("OptionalWidth.duxel", widths));
        var widthSource = string.Join("\n", widthResult.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()));
        check(widthResult.Result.Diagnostics.Length == 0 &&
            !widthResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            widthSource.Contains("OptionalWidth(@width: 200f)") && widthSource.Contains("OptionalWidth(@width: null)") &&
            widthSource.Contains("OptionalWidth()"),
            "equivalent float overloads accept explicit width, null and the default width");
        var ambiguousWidth = Generate(optionalFactory, new ViewFile("AmbiguousWidth.duxel",
            widths.Replace("OptionalWidth: {}", "AmbiguousWidth: { width: 200 }", StringComparison.Ordinal)));
        check(ambiguousWidth.Result.Diagnostics.Any(d => d.GetMessage().Contains("Properties are ambiguous", StringComparison.Ordinal)),
            "unrelated float and string overloads remain ambiguous");

        const string nullableSelection = """
            schema: 1
            screen: OptionalSelection
            using: [Example, Dux]
            state:
              Explicit: { type: string?, initial: null }
              Legacy: selected
            view:
              Column:
                - OptionalChoice: { selected: { bind: Explicit } }
                - OptionalChoice: { selected: { bind: Inferred } }
                - OptionalChoice: { selected: { bind: Legacy } }
            """;
        var nullableResult = Generate(optionalFactory, new ViewFile("OptionalSelection.duxel", nullableSelection));
        var nullableSource = string.Join("\n", nullableResult.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()));
        check(nullableResult.Result.Diagnostics.Length == 0 &&
            !nullableResult.Compilation.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error || diagnostic.Id == "CS8620") &&
            nullableSource.Contains("UiState<string?> Explicit { get; } = new(null)") &&
            nullableSource.Contains("UiState<string?> Inferred { get; } = new(null)") &&
            nullableSource.Contains("state.Legacy.Binding.Map<string?>"),
            "nullable selection accepts explicit and inferred null state and preserves declared string bindings without warnings");

        const string widgetOption = """
            schema: 1
            screen: WidgetOption
            using: [Example, Dux, Fluent]
            view:
              Column:
                - Styled:
                    options:
                      durationSeconds: 0.2
                      content:
                        Row:
                          - Text: { text: { read: Message } }
                          - Button: { label: Show, onClick: Show }
                - Styled:
                    options: { durationSeconds: 0.2, content: null }
                - Input: { label: Message, value: { bind: Message } }
            """;
        var widgetResult = Generate(optionalFactory, new ViewFile("WidgetOption.duxel", widgetOption));
        var widgetSource = string.Join("\n", widgetResult.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()));
        check(widgetResult.Result.Diagnostics.Length == 0 &&
            !widgetResult.Compilation.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) &&
            widgetSource.Contains("@Content = global::Duxel.Core.Dux.Row(") &&
            widgetSource.Contains("@Content = null") && widgetSource.Contains("() => state.Message.Value"),
            "a nested widget option uses the same layouts, bindings and callbacks as top-level widgets and accepts an explicit null");

        const string interactionDsl = """
            schema: 1
            screen: SharedInteraction
            using: [Example, Dux]
            state:
              SurfaceInteraction: { type: interactionSource }
            view:
              Column:
                - Interactive: { interactionSource: { ref: SurfaceInteraction } }
                - Interactive: { interactionSource: { ref: SurfaceInteraction } }
                - Interactive: {}
            """;
        const string interactionProbe = """
            public static class InteractionProbe
            {
                public static bool Run()
                {
                    using var first = Duxel.Generated.Views.SharedInteractionView.Create();
                    using var second = Duxel.Generated.Views.SharedInteractionView.Create();
                    using var press = first.State.SurfaceInteraction.Begin(Duxel.Core.UiInteraction.Press);
                    return first.State.SurfaceInteraction.IsActive && !second.State.SurfaceInteraction.IsActive;
                }
            }
            """;
        foreach (var parseOptions in new[] { options, options.WithPreprocessorSymbols("DEBUG") })
        {
            var interaction = GenerateWithOptions(optionalFactory + "\n" + interactionProbe, parseOptions,
                new ViewFile("SharedInteraction.duxel", interactionDsl));
            var generated = string.Join("\n", interaction.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()));
            using var stream = new MemoryStream();
            var emit = interaction.Compilation.Emit(stream);
            check(interaction.Result.Diagnostics.Length == 0 && emit.Success &&
                generated.Split("@interactionSource: state.SurfaceInteraction", StringSplitOptions.None).Length == 3,
                "YAML passes the typed shared interaction object directly to both widgets: " +
                string.Join("; ", emit.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
            if (emit.Success)
            {
                stream.Position = 0;
                var loaded = AssemblyLoadContext.Default.LoadFromStream(stream);
                check(loaded.GetType("InteractionProbe")!.GetMethod("Run")!.Invoke(null, null) is true,
                    "Each generated view owns a distinct interaction source in Release and Debug");
            }
        }
        foreach (var (replacement, error) in new[]
        {
            ("", "Unknown state 'SurfaceInteraction'"),
            ("  SurfaceInteraction: false", "is used as InteractionSource"),
            ("  SurfaceInteraction: { type: interactionSource, initial: true }", "does not take an initial value")
        })
        {
            var variant = interactionDsl.Replace("  SurfaceInteraction: { type: interactionSource }", replacement, StringComparison.Ordinal);
            if (replacement.Length == 0)
                variant = variant.Replace("state:", "state: {}", StringComparison.Ordinal);
            var invalid = Generate(optionalFactory, new ViewFile("SharedInteraction.duxel", variant));
            check(invalid.Result.Diagnostics.Any(diagnostic => diagnostic.GetMessage().Contains(error, StringComparison.Ordinal)),
                "YAML reports invalid declarations for interaction references: " + error);
        }

        const string optionsDsl = """
            schema: 1
            screen: Options
            view:
              Example.Styled:
                options:
                  durationSeconds: 0.4
                  mark: Check
                  nested: { enabled: false }
            """;
        var mapped = Generate(optionalFactory, new ViewFile("Options.duxel", optionsDsl));
        var mappedText = string.Join("\n", mapped.Result.GeneratedTrees.Select(tree => tree.GetText().ToString()));
        check(mapped.Result.Diagnostics.Length == 0 &&
            !mapped.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            mappedText.Contains("new global::ExampleOptions(@DurationSeconds: 0.4f, @Mark: global::ExampleMark.@Check, @Nested: new global::ExampleNested(@Enabled: false))"),
            "annotated options map camel-case keys to typed nested constructors and named enum values");
        var curveOptions = optionsDsl.Replace("nested: { enabled: false }",
            "curve: { x1: 0.123456789012345, y1: -0.2, x2: 1, y2: 1e40 }", StringComparison.Ordinal);
        var curve = Generate(optionalFactory, new ViewFile("Options.duxel", curveOptions));
        check(curve.Result.Diagnostics.Length == 0 &&
            !curve.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            curve.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains(
                "new global::Duxel.Core.UiCubicBezier(@X1: 0.123456789012345d, @Y1: -0.2d, @X2: 1d, @Y2: 1E+40d)")),
            "Double-precision timing controls are emitted as finite C# double literals without rounding to float");
        var invalidCurve = Generate(optionalFactory, new ViewFile("Options.duxel", curveOptions.Replace("1e40", "1e500", StringComparison.Ordinal)));
        check(invalidCurve.Result.Diagnostics.Any(d => d.Id == "DUXFD001" && d.Location.GetLineSpan().Path == "Options.duxel"
            && d.GetMessage().Contains("Expected a finite number", StringComparison.Ordinal)),
            "An overflowing double timing control reports the YAML location");
        var propertyInitialized = Generate(optionalFactory, new ViewFile("Options.duxel",
            optionsDsl.Replace("nested: { enabled: false }", "suggestionLabel: Use stored text", StringComparison.Ordinal)));
        check(propertyInitialized.Result.Diagnostics.Length == 0 &&
            !propertyInitialized.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            propertyInitialized.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("{ @SuggestionLabel = \"Use stored text\" }")),
            "An explicitly annotated option property uses an object initializer without changing the constructor signature");
        var hidden = Generate(optionalFactory, new ViewFile("Options.duxel",
            optionsDsl.Replace("nested: { enabled: false }", "cSharpOnly: hidden", StringComparison.Ordinal)));
        check(hidden.Result.Diagnostics.Any(d => d.GetMessage().Contains("Unknown property 'cSharpOnly'", StringComparison.Ordinal)),
            "An ordinary options property stays outside the YAML contract unless it is annotated");
        var omitted = Generate(optionalFactory, new ViewFile("Options.duxel",
            optionsDsl.Replace("nested: { enabled: false }", "nested: null", StringComparison.Ordinal)));
        check(omitted.Result.Diagnostics.Length == 0 &&
            !omitted.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            omitted.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("@Nested: null")),
            "an explicitly nullable nested option accepts null");
        var arrayOptions = optionsDsl.Replace("nested: { enabled: false }",
            "layers: [{ enabled: false }, { tint: '#202040' }]", StringComparison.Ordinal);
        var optionList = Generate(optionalFactory, new ViewFile("Options.duxel", arrayOptions));
        check(optionList.Result.Diagnostics.Length == 0 &&
            !optionList.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            optionList.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains(
                "new global::ExampleNested[] { new global::ExampleNested(@Enabled: false), new global::ExampleNested(@Tint: new global::Duxel.Core.UiColor(32, 32, 64, 255)) }")),
            "Annotated options can take an ordered YAML sequence of typed option objects");
        var numbers = optionsDsl.Replace("nested: { enabled: false }", "intervals: [3, 1.5, 2, 4]", StringComparison.Ordinal);
        var numberList = Generate(optionalFactory, new ViewFile("Options.duxel", numbers));
        check(numberList.Result.Diagnostics.Length == 0 &&
            !numberList.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            numberList.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("@Intervals: new float[] { 3f, 1.5f, 2f, 4f }")),
            "An annotated float array accepts an ordered sequence of finite numbers");
        var nullList = Generate(optionalFactory, new ViewFile("Options.duxel",
            numbers.Replace("[3, 1.5, 2, 4]", "null", StringComparison.Ordinal)));
        check(nullList.Result.Diagnostics.Length == 0 &&
            !nullList.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            nullList.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("@Intervals: null")),
            "A nullable float array accepts explicit null");
        var invalidList = Generate(optionalFactory, new ViewFile("Options.duxel",
            numbers.Replace("1.5", "1e100", StringComparison.Ordinal)));
        check(invalidList.Result.Diagnostics.Any(d => d.Location.GetLineSpan().Path == "Options.duxel"),
            "A float array identifies an out-of-range element in its YAML source");
        const string stateFactory = """
            [assembly: System.Reflection.AssemblyMetadata("Duxel.Dsl.WidgetSet.Resources", "ResourceWidgets")]
            [assembly: System.Reflection.AssemblyMetadata("Duxel.Dsl.Reference.Resources.Shared", "SharedState")]
            [assembly: System.Reflection.AssemblyMetadata("Duxel.Dsl.Reference.Resources.Other", "OtherState")]
            public sealed class SharedState { }
            public sealed class OtherState { }
            public static class ResourceWidgets
            {
                public static Duxel.Core.UiWidget Host(SharedState state) => Duxel.Core.Dux.SizedBox();
            }
            """;
        const string resources = """
            schema: 1
            screen: SharedResource
            using: [Resources]
            state:
              Notice: { type: Resources.Shared }
            view:
              Host: { state: { ref: Notice } }
            """;
        var referenceResult = Generate(stateFactory, new ViewFile("SharedResource.duxel", resources));
        var referenceSource = referenceResult.Result.GeneratedTrees.Single(tree => tree.GetText().ToString().Contains("class SharedResourceState"))
            .GetText().ToString();
        check(!referenceResult.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            referenceSource.Contains("global::SharedState Notice") && referenceSource.Contains("@Host(@state: state.Notice)"),
            "A widget package can declare an owned reference type and pass its generated instance to a factory");
        var shortResource = resources.Replace("Resources.Shared", "Shared", StringComparison.Ordinal);
        var coreReference = stateFactory.Replace("Duxel.Dsl.Reference.Resources.Shared", "Duxel.Dsl.Reference.Dux.Shared", StringComparison.Ordinal);
        var noImports = shortResource.ReplaceLineEndings("\n").Replace("using: [Resources]\n", "", StringComparison.Ordinal)
            .Replace("  Host:", "  Resources.Host:", StringComparison.Ordinal);
        var shadowed = """
            [assembly: System.Reflection.AssemblyMetadata("Duxel.Dsl.Reference.Dux.Shared", "OtherState")]

            """ + stateFactory;
        foreach (var (source, view, reason) in new[]
        {
            (stateFactory, shortResource, "from one import"),
            (coreReference, noImports, "from Dux with no imports"),
            (coreReference, shortResource, "from Dux alongside a different import"),
            (shadowed, shortResource, "from an explicit import before the default group")
        })
        {
            var result = Generate(source, new ViewFile("SharedResource.duxel", view));
            check(result.Result.Diagnostics.Length == 0 &&
                result.Result.GeneratedTrees.Any(t => t.GetText().ToString() == referenceSource),
                "A short reference type generates the same code " + reason);
        }
        foreach (var (source, view, message) in new[]
        {
            (shadowed, shortResource.Replace("[Resources]", "[Resources, Dux]", StringComparison.Ordinal),
                "Ambiguous state type 'Shared'. Use Dux.Shared or Resources.Shared."),
            (coreReference, noImports.Replace("\nstate:", "\nusing: []\nstate:", StringComparison.Ordinal), "Unsupported state type 'Shared'"),
            (stateFactory, noImports, "Unsupported state type 'Shared'"),
            (stateFactory, resources.Replace("Resources.Shared", "Resources.Other", StringComparison.Ordinal), "used as global::SharedState"),
            (stateFactory, resources.Replace("type: Resources.Shared", "type: Resources.Shared, initial: 1", StringComparison.Ordinal), "does not take an initial value"),
            (stateFactory, resources.Replace("type: Resources.Shared", "type: Absent.Unregistered", StringComparison.Ordinal), "Unsupported state type")
        })
        {
            var invalidState = Generate(source, new ViewFile("SharedResource.duxel", view));
            check(invalidState.Result.Diagnostics.Any(d => d.Id == "DUXFD001" && d.GetMessage().Contains(message, StringComparison.Ordinal)),
                "A widget-set reference reports " + message);
        }

        var invalidArray = Generate(optionalFactory, new ViewFile("Options.duxel",
            arrayOptions.Replace("{ enabled: false }", "wrong", StringComparison.Ordinal)));
        check(invalidArray.Result.Diagnostics.Any(d => d.Location.GetLineSpan().Path == "Options.duxel"),
            "A scalar item in an options sequence produces a diagnostic at the YAML document");
        foreach (var (yamlColor, expected) in new[]
        {
            ("'#a43f20'", "new global::Duxel.Core.UiColor(164, 63, 32, 255)"),
            ("'#a43f2075'", "new global::Duxel.Core.UiColor(164, 63, 32, 117)"),
            ("null", "null"),
        })
        {
            var colorSource = optionsDsl.Replace("enabled: false", $"enabled: false, tint: {yamlColor}", StringComparison.Ordinal);
            var colored = Generate(optionalFactory, new ViewFile("Options.duxel", colorSource));
            check(colored.Result.Diagnostics.Length == 0 &&
                !colored.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
                colored.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains($"@Tint: {expected}")),
                $"A nullable UiColor option produces a typed constructor for {yamlColor}");
        }
        foreach (var (from, to, message) in new[]
        {
            ("durationSeconds: 0.4", "durationSeconds: { read: Delay }", "Invalid value for 'durationSeconds'"),
            ("durationSeconds: 0.4", "unexpected: 0.4", "Unknown property 'unexpected'"),
            ("      durationSeconds: 0.4\n", "", "Missing 'durationSeconds'"),
            ("mark: Check", "mark: Missing", "must be one of"),
            ("enabled: false", "enabled: false, tint: '#a43f2X'", "requires a quoted '#RRGGBB' or '#RRGGBBAA' literal"),
        })
        {
            var variant = optionsDsl.ReplaceLineEndings("\n").Replace(from, to, StringComparison.Ordinal);
            var invalid = Generate(optionalFactory, new ViewFile("Options.duxel", variant));
            check(invalid.Result.Diagnostics.Any(d => d.GetMessage().Contains(message)),
                "an options mapping rejects invalid input at build time: " + message + " " +
                string.Join("; ", invalid.Result.Diagnostics.Select(d => d.GetMessage())));
        }

        const string showcase = """
            schema: 1
            screen: Showcase
            using: [Dux, Fluent]
            state:
              Level: { type: float, initial: 2.5 }
              Caption: Preview
              SliderActivity: { type: interactionSource }
            view:
              SizedBox:
                width: 240
                child:
                  UniformGrid:
                    columns: 2
                    spacing: 8
                    rowHeight: 96
                    children:
                      - Card:
                          title: Preview
                          child:
                            Wrap:
                              runSpacing: 4
                              children:
                                - Checkbox: { label: Enable, value: { bind: Enabled } }
                                - Badge: { text: { read: Caption } }
                                - Divider: { text: { read: Caption } }
                      - Textarea: { label: Notes, value: { bind: Notes }, width: 200, height: 80 }
                      - Slider: { label: Level, value: { bind: Level }, minimum: -5, maximum: 10, step: 0.5 }
                      - Slider:
                          label: Shared level
                          value: { bind: Level }
                          minimum: -5
                          maximum: 10
                          interactionSource: { ref: SliderActivity }
                      - ProgressBar: { value: { read: Level }, maximum: 10, height: 4 }
                      - ProgressBar: { value: 25 }
            """;
        const string showcaseConsumer = """
            using Duxel.Generated.Views;

            public static class ShowcaseProbe
            {
                public static bool Run()
                {
                    using var view = ShowcaseView.Create();
                    float initial = view.State.Level.Value;
                    view.State.Level.Binding.Value = 6.5f;
                    view.State.Notes.Binding.Value = "a line";
                    return initial == 2.5f && view.State.Level.Value == 6.5f
                        && view.State.Notes.Value == "a line" && !view.State.Enabled.Value;
                }
            }
            """;
        var showcaseResult = Generate(showcaseConsumer, new ViewFile("Showcase.duxel", showcase));
        var showcaseSource = showcaseResult.Result.GeneratedTrees.Single(tree => tree.GetText().ToString().Contains("class ShowcaseState"))
            .GetText().ToString();
        var showcaseErrors = showcaseResult.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        check(showcaseResult.Result.Diagnostics.Length == 0 && showcaseErrors.Length == 0,
            "new Fluent and Dux widget rules compile against the public factories: " + string.Join("; ", showcaseErrors.Select(d => d.ToString())));
        check(showcaseSource.Contains("UiState<float> Level { get; } = new(2.5f)")
            && showcaseSource.Contains("state.Level.Binding, -5f, 10f, 0.5f")
            && showcaseSource.Contains("new global::Duxel.Core.UiProgressValue(state.Level.Value, 10f)), height : 4f)")
            && showcaseSource.Contains("Fluent.ProgressBar(25f, 100f), height : 2f)"),
            "slider and progress use direct typed C# calls with finite invariant numbers");
        check(showcaseSource.Contains("Fluent.Slider(state.SliderActivity, \"Shared level\", state.Level.Binding", StringComparison.Ordinal),
            "Fluent Slider passes the declared interaction source to its typed factory");
        var incorrectSliderSource = Generate("", new ViewFile("Showcase.duxel",
            showcase.Replace("interactionSource: { ref: SliderActivity }", "interactionSource: { ref: Caption }", StringComparison.Ordinal)));
        check(incorrectSliderSource.Result.Diagnostics.Any(d => d.Id == "DUXFD001" &&
            d.GetMessage().Contains("InteractionSource", StringComparison.Ordinal)),
            "Fluent Slider rejects a state reference with an incompatible type");
        using (var stream = new MemoryStream())
        {
            var result = showcaseResult.Compilation.Emit(stream);
            check(result.Success, "new layouts and controls emit a loadable assembly");
            stream.Position = 0;
            var loaded = AssemblyLoadContext.Default.LoadFromStream(stream);
            check(loaded.GetType("ShowcaseProbe")!.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, null) is true, "new widget factories instantiate and their state uses the existing binding API");
        }
        var inferred = Generate("", new ViewFile("Showcase.duxel",
            showcase.ReplaceLineEndings("\n").Replace("  Level: { type: float, initial: 2.5 }\n", "", StringComparison.Ordinal)));
        check(inferred.Result.Diagnostics.Length == 0
            && inferred.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("UiState<float> Level { get; } = new(0f)")),
            "a slider bind introduces a float state when no initial value is declared");

        const string stackDsl = """
            schema: 1
            screen: Layers
            using: [Dux, Fluent]
            view:
              SizedBox:
                height: 180
                child:
                  Stack:
                    - fit: Expand
                    - Text: { text: Background }
                    - Text: { text: Foreground }
            """;
        var layers = Generate("", new ViewFile("Layers.duxel", stackDsl));
        check(layers.Result.Diagnostics.Length == 0 &&
            !layers.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) &&
            layers.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("UiStackFit.Expand", StringComparison.Ordinal)),
            "Dux.Stack emits a typed stack with a fixed parent extent and the requested fit");
        var invalidFit = Generate("", new ViewFile("Layers.duxel", stackDsl.Replace("fit: Expand", "fit: Stretch", StringComparison.Ordinal)));
        check(invalidFit.Result.Diagnostics.Any(d => d.GetMessage().Contains("'fit' must be Loose, Expand, or Passthrough", StringComparison.Ordinal)),
            "Dux.Stack rejects unknown fit modes before compiling the C# consumer");

        foreach (var sample in new (string Label, string Document, string Error)[]
        {
            ("scope", about.Replace("Fluent.Text", "Badge", StringComparison.Ordinal), "Add its group to 'using'"),
            ("type conflict", settings.Replace("bind: Enabled", "bind: Email", StringComparison.Ordinal), "column"),
            ("unknown state", settings.Replace("read: Status", "read: Typo", StringComparison.Ordinal), "Unknown state 'Typo'"),
            ("duplicate key", settings.Replace("spacing: 12", "spacing: 12\n    spacing: 2", StringComparison.Ordinal), "Duplicate key 'spacing'"),
            ("unknown style", about.Replace("text: About", "text: About\n    style: Unknown", StringComparison.Ordinal), "Unknown Fluent text style"),
            ("anchor", about.Replace("Fluent.Text:", "Fluent.Text: &forbidden", StringComparison.Ordinal), "anchors"),
            ("schema", about.Replace("schema: 1", "schema: 2", StringComparison.Ordinal), "schema version"),
            ("grid columns", showcase.Replace("columns: 2", "columns: 0", StringComparison.Ordinal), "'columns' must be a positive integer"),
            ("slider range", showcase.Replace("minimum: -5", "minimum: 10", StringComparison.Ordinal), "must be greater than 'minimum'"),
            ("slider step", showcase.Replace("step: 0.5", "step: 0", StringComparison.Ordinal), "'step' must be a positive number"),
            ("progress maximum", showcase.Replace("maximum: 10, height", "maximum: -1, height", StringComparison.Ordinal), "'maximum' must be a positive number"),
            ("progress height", showcase.Replace("height: 4", "height: 0", StringComparison.Ordinal), "'height' must be a positive number"),
            ("float state", showcase.Replace("initial: 2.5", "initial: 1e500", StringComparison.Ordinal), "Expected a finite number"),
            ("numeric state conflict", showcase.Replace("{ type: float, initial: 2.5 }", "2", StringComparison.Ordinal), "used as Float"),
            ("too many single children", compactPadded.Replace("    Padding:", "    Text: { text: First }\n    Padding:", StringComparison.Ordinal), "Expected one child widget"),
            ("mixed single child syntax", compactPadded.Replace("    Padding:", "    child: { Text: { text: First } }\n    Padding:", StringComparison.Ordinal), "Unknown property 'Padding'"),
            ("misspelled sequence option", compactPadded.Replace("- spacing: 6", "- { spacing: 6, spcing: 2 }", StringComparison.Ordinal), "Unknown property 'spcing'"),
            ("sequence option after the widgets", compactPadded.Replace("- spacing: 6", "- Text: { text: First }\n        - spacing: 6", StringComparison.Ordinal), "Unknown widget 'spacing'"),
        })
        {
            var negative = Generate("", new ViewFile("Broken.duxel", sample.Document));
            var diagnostic = negative.Result.Diagnostics.Single();
            var line = diagnostic.Location.GetLineSpan();
            check(diagnostic.Id == "DUXFD001" && diagnostic.GetMessage().Contains(sample.Error, StringComparison.Ordinal)
                && line.Path == "Broken.duxel" && line.StartLinePosition.Line >= 0
                && negative.Result.GeneratedTrees.Single().GetText().ToString().StartsWith("#error", StringComparison.Ordinal),
                "invalid Fluent DSL reports the YAML location for " + sample.Label);
        }
        foreach (var (label, view, expectedLine) in new[]
        {
            ("mapping", "    options: {\nspeed: 1 }\n", 5),
            ("sequence", "    options: [\n      a,\nb]\n", 6),
            ("unfinished mapping", "    options: {\ns", 5)
        })
        {
            var diagnostic = Generate("", new ViewFile("Unindented.duxel",
                "schema: 1\nscreen: Unindented\nview:\n  Fluent.Text:\n" + view)).Result.Diagnostics.Single();
            var start = diagnostic.Location.GetLineSpan().StartLinePosition;
            check(diagnostic.Id == "DUXFD001" && diagnostic.GetMessage().Contains("Check the value and its indentation.", StringComparison.Ordinal)
                && start == new LinePosition(expectedLine, 0),
                "unindented YAML collection contents report their own location : " + label);
        }
        const string scrollView = """
            schema: 1
            screen: Scroll
            using: [Fluent, Dux]
            view:
              ScrollView:
                child:
                  Column:
                    children:
                      - Text: { text: "A note" }
            """;
        var scroll = Generate("", new ViewFile("Scroll.duxel", scrollView));
        check(scroll.Result.Diagnostics.Length == 0
            && !scroll.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && scroll.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("Dux.ScrollView(")),
            "a DSL scroll view compiles into the existing vertical scrolling factory");
        var horizontalScroll = scrollView.Replace("    child:", "    axis: Horizontal\n    width: 180\n    height: 90\n    child:", StringComparison.Ordinal);
        var scrollWithOptions = Generate("", new ViewFile("Scroll.duxel", horizontalScroll));
        check(scrollWithOptions.Result.Diagnostics.Length == 0
            && !scrollWithOptions.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && scrollWithOptions.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("UiScrollAxis.Horizontal, 180f, 90f)")),
            "a DSL scroll view binds the horizontal axis and dimensions to Core options");
        var badAxis = Generate("", new ViewFile("Scroll.duxel", horizontalScroll.Replace("Horizontal", "Diagonal", StringComparison.Ordinal)));
        check(badAxis.Result.Diagnostics.Any(diagnostic => diagnostic.Id == "DUXFD001" && diagnostic.GetMessage().Contains("'axis' must be")),
            "a DSL scroll view reports invalid axes at build time");
        var stableScroll = scrollView.Replace("    child:", "    stableScrollbarGutter: true\n    child:", StringComparison.Ordinal);
        var withGutter = Generate("", new ViewFile("Scroll.duxel", stableScroll));
        check(withGutter.Result.Diagnostics.Length == 0
            && !withGutter.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && withGutter.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("StableScrollbarGutter = true")),
            "a DSL scroll view can reserve space for responsive content before it overflows");
        var menuScroll = stableScroll.Replace("    child:", "    ownsWheelInput: true\n    child:", StringComparison.Ordinal);
        var withWheel = Generate("", new ViewFile("Scroll.duxel", menuScroll));
        check(withWheel.Result.Diagnostics.Length == 0
            && !withWheel.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && withWheel.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("StableScrollbarGutter = true, OwnsWheelInput = true")),
            "a single-owner menu can handle wheel input before rendering without losing its gutter");
        var invalidWheel = menuScroll.Replace("ownsWheelInput: true", "ownsWheelInput: auto", StringComparison.Ordinal);
        check(Generate("", new ViewFile("Scroll.duxel", invalidWheel)).Result.Diagnostics.Any(d =>
                d.Id == "DUXFD001" && d.GetMessage().Contains("'ownsWheelInput' requires a bool literal.")),
            "a non-boolean wheel setting is rejected before rendering");
        var invalidGutter = stableScroll.Replace("stableScrollbarGutter: true", "stableScrollbarGutter: off", StringComparison.Ordinal);
        check(Generate("", new ViewFile("Scroll.duxel", invalidGutter)).Result.Diagnostics.Any(d =>
                d.Id == "DUXFD001" && d.GetMessage().Contains("'stableScrollbarGutter' requires a bool literal.")),
            "a non-boolean scroll gutter is rejected before rendering");
        var reversedScroll = scrollView.Replace("    child:", "    reverseVertical: true\n    child:", StringComparison.Ordinal);
        var reverseWithOptions = Generate("", new ViewFile("Scroll.duxel", reversedScroll));
        check(reverseWithOptions.Result.Diagnostics.Length == 0
            && !reverseWithOptions.Compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)
            && reverseWithOptions.Result.GeneratedTrees.Any(tree => tree.GetText().ToString().Contains("ReverseVertical = true")),
            "a reverse DSL scroll view uses the Core end-based scrolling option");
        var reverseHorizontal = reversedScroll.Replace("    reverseVertical:", "    axis: Horizontal\n    reverseVertical:", StringComparison.Ordinal);
        check(Generate("", new ViewFile("Scroll.duxel", reverseHorizontal)).Result.Diagnostics.Any(d =>
                d.Id == "DUXFD001" && d.GetMessage().Contains("'reverseVertical' requires a vertical scroll axis")),
            "a horizontal-only DSL scroll view rejects reverse vertical scrolling at build time");

        var duplicate = Generate("", new ViewFile("First.duxel", about), new ViewFile("Second.duxel", about));
        check(duplicate.Result.Diagnostics.Length == 2
            && duplicate.Result.GeneratedTrees.Single().GetText().ToString().StartsWith("#error", StringComparison.Ordinal),
            "duplicate DSL screen names report both files without generating conflicting types");

        const string windowsHost = "namespace Duxel.Windows.App { public static class DuxelWindowsApp {} }";
        const string linuxHost = "namespace Duxel.Linux.App { public static class DuxelLinuxApp {} }";
        const string macHost = "namespace Duxel.MacOS.App { public static class DuxelMacApp {} }";
        var windowsStartup = Generate(windowsHost).Result.GeneratedTrees.Single().GetText().ToString();
        check(windowsStartup.Contains("DuxelApp.Run(options with") && windowsStartup.Contains("UseEventDrivenPlatformLoop = true")
            && !windowsStartup.Contains("DuxelLinuxApp"),
            "a Windows host reference reuses the existing runner with an event-driven loop");
        var linuxStartup = Generate(linuxHost).Result.GeneratedTrees.Single().GetText().ToString();
        check(linuxStartup.Contains("DuxelLinuxApp.Run(options with") && linuxStartup.Contains("PrimaryFontPath = font")
            && linuxStartup.Contains("UseEventDrivenPlatformLoop = true")
            && !linuxStartup.Contains("DuxelWindowsApp"),
            "a Linux host reference selects the typed X11 runner with its font options");
        var macStartup = Generate(macHost).Result.GeneratedTrees.Single().GetText().ToString();
        check(macStartup.Contains("DuxelMacApp.Run(options with") && macStartup.Contains("UseEventDrivenPlatformLoop = true")
            && !macStartup.Contains("DuxelLinuxApp") && !macStartup.Contains("DuxelWindowsApp"),
            "a macOS host reference selects AppKit and the Metal runner");
        foreach (var hosts in new[] { windowsHost + linuxHost, windowsHost + macHost, linuxHost + macHost,
                     windowsHost + linuxHost + macHost })
            check(Generate(hosts).Result.GeneratedTrees.Length == 0,
                "a compilation referencing multiple hosts does not select one implicitly");
    }

    private sealed class ViewFile(string path, string content) : AdditionalText
    {
        public override string Path { get; } = path;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(content);
    }
}
