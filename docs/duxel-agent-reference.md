# Duxel guide for AI agents

## Read the documentation from the web

Open [\`llms.txt\` as plain text](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt), then fetch the guide linked for your task. The index points to the raw Markdown and sample files, so a web-enabled agent can read them without a checkout.

You can give your agent this prompt along with the index link.

> Read the Duxel Fluent 2 YAML guide and the Quick Note sample linked in the index. Show how to add a bound input, using APIs from the same version. Cite the guide or source for the calls you use.

## Work in a repository checkout

Read [\`AGENTS.md\`](../AGENTS.md) for the repository's build and test commands. Check the package version in the app, then verify API signatures in the matching source or sample. For the YAML preview, start with the [Quick Note entry file](../samples/fba/fluent_dsl_quickstart/app.cs) and its [YAML view](../samples/fba/fluent_dsl_quickstart/QuickNote.duxel.yaml).

For example, use the [v0.4.0 source](https://github.com/dimohy/Duxel/tree/v0.4.0) when the app references the v0.4.0 hosts.

## API and source map

| Task | Start with |
| --- | --- |
| Runnable examples and package choice | [File-based app guide](getting-started-fba.md), [Fluent 2 sample commands](fba-run-samples.md) |
| Working controls and layout | [GalleryComponentExamples.cs](../samples/Duxel.Gallery/GalleryComponentExamples.cs), [Gallery navigation](../samples/Duxel.Gallery/GalleryNavigation.cs) |
| Fluent typography | [Fluent.Text.cs](../src/Duxel.Core/Fluent.Text.cs), e.g. `Fluent.Text(Text.Title2, "Title")` |
| State, widgets, and layout | [Duxel.Core](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Core) |
| App options and frame loop | [Duxel.App](https://github.com/dimohy/Duxel/tree/main/src/Duxel.App) |
| Platform windows and input | [Windows host](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Windows.App), [Linux host](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Linux.App) |
| Vulkan, SVG | [Duxel.Vulkan](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Vulkan), [Duxel.Svg](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Svg) |

The shared widget layer uses `Dux` and `Fluent`. Keep platform-specific features in the host setup and reuse the widget tree. Run the example after editing it in each targeted platform.

For system colors on Windows, leave `Design` and `Theme` at their defaults so the host can apply the app color mode. With the 0.4.0 Linux host, the [representative file-based apps](fba-run-samples.md) choose a Fluent design from the desktop Settings portal at launch.

The documentation index follows the [llms.txt proposal](https://llmstxt.org/#format). Repository instructions follow the [AGENTS.md open format](https://agents.md/).

[Documentation index](README.md) · [한국어](duxel-agent-reference.ko.md)
