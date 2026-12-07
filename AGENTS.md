# Duxel repository guide

- Develop on `main` in the repository root. Use that checkout for the Windows and Linux Gallery source launchers.

- Start with [README.md](README.md) or [README.ko.md](README.ko.md) for platform support and runnable examples. [docs/README.md](docs/README.md) links the public guides.
- For Fluent 2 YAML, start with the [YAML guide](docs/fluent-dsl.md) and [Quick Note](samples/fba/fluent_dsl_quickstart). The public [llms.txt](llms.txt) lists the raw documentation for agents using the web.
- Consult the [API and source map](docs/duxel-agent-reference.md), then verify the current signature in source. Use [Gallery examples](samples/Duxel.Gallery) and [file-based apps](samples/fba) as working references.
- Build with the .NET SDK selected in `global.json`. Use `dotnet build Duxel.slnx -c Release` after project changes. Update `DuxelVersion` in `Directory.Build.props` for a user-facing Gallery change and run the Gallery normally. The Gallery display, GitHub release tag, and NuGet package versions use this version. Reserve the default full `scripts/Test-WidgetContracts.ps1` run for final acceptance after the implementation is in place.
- Retain paired English and Korean user guides. Use versioned, verified NuGet packages in public FBA launchers.
- Keep credentials, session handoffs, generated output, private working notes, and unpublished announcements in ignored paths. Publish product behavior and reproducible examples.
- For Linux experiments, run foreground test commands with `bash scripts/with-linux-test-cache.sh <command> [args...]`. Put temporary builds and execution files in `$DUXEL_TEST_CACHE`; keep required results outside it. The Linux Gallery source launcher uses the same cleanup on exit.
