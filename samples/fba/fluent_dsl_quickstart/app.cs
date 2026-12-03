#!/usr/bin/env dotnet
#:package Duxel.FluentDsl@0.4.4-fluentdsl.1

using Duxel.App;
using Duxel.Generated.Views;

using var note = QuickNoteView.Create(
    onPreview: state => state.Status.Value = string.IsNullOrWhiteSpace(state.Note.Value)
        ? "Enter a note first."
        : $"Preview: {state.Note.Value.Trim()}",
    requestFrame: DuxelApp.RequestFrame);

FluentDslHost.Run(DuxelApp.Options(note.View, title: "Duxel Quick Note", width: 440, height: 260), args);
