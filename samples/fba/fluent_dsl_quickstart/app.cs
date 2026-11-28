#!/usr/bin/env dotnet
#:property TargetFramework=net11.0
#:property PublishAot=false
#:property DuxelHost=$([System.String]::Copy('$(OS)').Replace('Windows_NT','Windows').Replace('Unix','Linux'))
#:property DuxelViewFiles=QuickNote.duxel.yaml
#:package Duxel.$(DuxelHost).App@0.4.0
#:package Duxel.FluentDsl@0.4.1-fluentdsl.4

using Duxel.App;
using Duxel.Generated.Views;

using var note = QuickNoteView.Create(
    onPreview: state => state.Status.Value = string.IsNullOrWhiteSpace(state.Note.Value)
        ? "Enter a note first."
        : $"Preview: {state.Note.Value.Trim()}",
    requestFrame: DuxelApp.RequestFrame);

var options = DuxelApp.Options(note.View, title: "Duxel Quick Note", width: 440, height: 260);
FluentDslHost.Run(options, args);
