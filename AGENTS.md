# Duxel repository guide

## Find the right source

- Develop on `main` in the repository root. Run both Gallery source launchers from this checkout.
- For app usage and examples, start with [the guides](docs/README.md) or [한국어](docs/README.ko.md). The [API and source map](docs/duxel-agent-reference.md) pairs runnable examples with implementation files. [llms.txt](llms.txt) lists raw files for web clients.
- Identify package references, project references and the host before editing. Compare released APIs against their tag and local changes against this checkout. A Gallery example may depend on helper code. Check both the [view and its C# entry](docs/dsl.md) for YAML changes.
- For a Fluent 2 desktop workspace, see [density and resizable panes](docs/widget-sets.md#fluent-2-density-and-resizable-panes). Check the API version, apply the outer inset once, and test adjacent selected controls, dragging, keyboard focus, text scale and minimum width.

## Build and verify

- Use the SDK selected by [global.json](global.json). After project changes run `dotnet build Duxel.slnx -c Release`.
- For DSL changes run `dotnet run --project tests/Duxel.Generators.Tests -c Release -p:DuxelBenchmarkFramework=net11.0` and the relevant [package checks](docs/dsl.md#validate-a-candidate-package).
- For a user-facing Gallery change, increment `DuxelVersion` in [Directory.Build.props](Directory.Build.props) and launch the Gallery normally. Its display, GitHub release tag and published package versions use this value. Use [page verification](docs/gallery-navigation.md) for presentation, then exercise the changed interactions. Reserve the default full `scripts/Test-WidgetContracts.ps1` run for final acceptance after implementation.
- For Linux experiments, run foreground test commands with `bash scripts/with-linux-test-cache.sh <command> [args...]`. Put temporary builds and execution files in `$DUXEL_TEST_CACHE`; keep required results outside it. The Linux Gallery source launcher uses the same cleanup on exit.

## GitHub releases

- Create a GitHub release only when the minor number `y` in `x.y.z` increases. Record each patch in [the version history](docs/version-history.md) and its [Korean counterpart](docs/version-history.ko.md). Include all changes since the last GitHub release in the next one, grouped by version.
- Write the title, instructions and history in English. End with a short `## 한국어 요약` section. Use Korean only in that section.
- Verify the tag commit, downloads and checksums before publishing. Keep NuGet publication and GitHub release approval separate.

## Maintain the public docs

- Keep English and Korean user guides paired. Put detailed instructions in the relevant guide and link to it from both indexes. Keep the README quickstart synchronized with the actual sample files. Check links, heading anchors and filename case on both platforms.
- Capture all Gallery screens, including linked images, in the language of the guide. Use `--capture-pages` with `en` and `ko` in separate fresh folders. Check the rendered controls and headings before linking the English `.png` and Korean `.ko.png` files. For workspace views and open editor popups, use the paired `gallery-workspaces-visual` captures.
- Keep versioned, verified NuGet references in public Gallery launchers. Check the release tag, package versions, launcher assets and both README commands together. Keep historical measurements tied to their original builds.
- For a new or moved guide, check [docs/README.md](docs/README.md), [docs/README.ko.md](docs/README.ko.md) and [llms.txt](llms.txt). Each raw link must point to a file. Keep older public guide URLs usable where possible.
- Keep credentials, session handoffs, generated output, private working notes, and unpublished announcements in ignored paths. Publish product behavior and reproducible examples.
