using Duxel.Core;

/// <summary>Uploads of retained geometry must stay cheap and must never show stale or partly copied content.</summary>
internal static class StaticGeometryUploadTests
{
    private const ulong StagingLimit = 4UL * 1024 * 1024;
    private const int Columns = 20;
    private const int Rows = 15;

    internal static void Run(Action<bool, string> check)
    {
        GrowsStagingInsteadOfSubmittingEachUpload(check);
        foreach (var updateMode in new[] { "replace", "rotating", "inplace" })
            DrawsNewContentWithoutWaitingForTheUpload(updateMode, check);
    }

    private static UiRect CellRect(int cell) => new(cell % Columns * 16 + 2, cell / Columns * 16 + 2, 12, 12);

    private static UiColor CellColor(int cell, int version)
        => new((byte)(cell * 37 + version * 90), (byte)(cell * 83 + version * 50), (byte)(cell * 11 + 20));

    private static bool CellsAreCorrect(byte[] pixels, int width, int version)
    {
        for (var cell = 0; cell < Columns * Rows; cell++)
        {
            var rect = CellRect(cell);
            var at = (((int)rect.Y + 5) * width + (int)rect.X + 5) * 4;
            var color = CellColor(cell, version).Rgba;
            if (pixels[at] != (byte)color || pixels[at + 1] != (byte)(color >> 8) || pixels[at + 2] != (byte)(color >> 16))
                return false;
        }
        return true;
    }

    private static void DrawsNewContentWithoutWaitingForTheUpload(string updateMode, Action<bool, string> check)
    {
        const string modeVariable = "DUXEL_VK_STATIC_GEOMETRY_UPDATE";
        const int frames = 24;
        var previousMode = Environment.GetEnvironmentVariable(modeVariable);
        Environment.SetEnvironmentVariable(modeVariable, updateMode);
        try
        {
            using var fixture = new PresentationReuseTests.Fixture(2, false, metrics: true);
            var renderer = fixture.Renderer;
            var version = 0;

            void Cells(UiImmediateContext ui)
            {
                for (var cell = 0; cell < Columns * Rows; cell++)
                {
                    if (ui.BeginLayer("changing-cell-" + cell, new(false, 1, default) { ContentVersion = version + 1 }))
                    {
                        var draw = ui.GetWindowDrawList();
                        var rect = CellRect(cell);
                        var color = CellColor(cell, version);
                        // Indexed vertices and primitive records are read by different pipeline stages.
                        if (cell % 2 == 0)
                            draw.AddQuadFilled(new(rect.X, rect.Y), new(rect.X + rect.Width, rect.Y),
                                new(rect.X + rect.Width, rect.Y + rect.Height), new(rect.X, rect.Y + rect.Height), color, ui.WhiteTextureId);
                        else
                            draw.AddRectFilledRounded(rect, color, ui.WhiteTextureId, 1, new(0, 0, 320, 240));
                    }
                    ui.EndLayer();
                }
            }

            fixture.Capture(Cells);
            var uploadsStayedPending = true;
            var elapsed = 0L;
            renderer.BeginValidationCapture(0, 0, 320, 240, frames);
            for (version = 1; version <= frames; version++)
            {
                using var data = fixture.Build(Cells);
                var start = System.Diagnostics.Stopwatch.GetTimestamp();
                if (!fixture.RenderSubmit(data))
                    throw new InvalidOperationException("The renderer rejected a queued frame.");
                elapsed += System.Diagnostics.Stopwatch.GetTimestamp() - start;
                uploadsStayedPending &= renderer.ValidationUploadPending;
            }
            var captured = renderer.EndValidationCapture();
            Console.WriteLine($"{updateMode}: {elapsed * 1000.0 / System.Diagnostics.Stopwatch.Frequency / frames:F3} ms CPU wall time per changed frame");

            // A separate transfer queue and the blocking comparison switch keep the wait.
            var expectsPending = renderer.ValidationUploadsShareGraphicsQueue
                && Environment.GetEnvironmentVariable("DUXEL_TEST_BLOCKING_UPLOAD") != "1";
            check(uploadsStayedPending == expectsPending, $"{updateMode}: changed geometry is submitted without waiting for its upload");
            var stale = Array.FindIndex(captured.Select((pixels, index) => CellsAreCorrect(pixels, 320, index + 1)).ToArray(), correct => !correct);
            check(stale < 0, $"{updateMode}: every queued frame shows its own geometry, first wrong frame {stale}");
        }
        finally
        {
            Environment.SetEnvironmentVariable(modeVariable, previousMode);
        }
    }

    private static void GrowsStagingInsteadOfSubmittingEachUpload(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(2, false, metrics: true);
        var renderer = fixture.Renderer;
        var version = 1;
        var rectanglesPerCell = 1;

        // The last rectangle of a cell covers the earlier ones, so a lost or misplaced copy changes the picture.
        void Cells(UiImmediateContext ui)
        {
            for (var cell = 0; cell < Columns * Rows; cell++)
            {
                if (ui.BeginLayer("upload-cell-" + cell, new(false, 1, default) { ContentVersion = version }))
                {
                    var draw = ui.GetWindowDrawList();
                    var rect = CellRect(cell);
                    for (var index = 0; index < rectanglesPerCell; index++)
                        draw.AddRectFilledRounded(rect, index == rectanglesPerCell - 1 ? CellColor(cell, version) : new(255, 255, 255),
                            ui.WhiteTextureId, 1, new(0, 0, 320, 240));
                }
                ui.EndLayer();
            }
        }

        var first = fixture.Capture(Cells);
        var uploads = renderer.ValidationUploads;
        var schedule = renderer.ValidationUploadSchedule;
        Console.WriteLine($"300 small lists: creates={uploads.Creates}, bytes={uploads.StagingBytes}, {schedule}");
        check(uploads.Creates == Columns * Rows, "every small layer uploads its own geometry");
        check(schedule.BufferCopies >= Columns * Rows && schedule.Submissions <= 5, "many small uploads share a few queue submissions");
        check(CellsAreCorrect(first, fixture.LastCaptureSize.Width, version), "all small uploads arrive at their own layer");

        version = 2;
        rectanglesPerCell = 1000;
        var large = fixture.Capture(Cells);
        uploads = renderer.ValidationUploads;
        schedule = renderer.ValidationUploadSchedule;
        Console.WriteLine($"300 larger lists: bytes={uploads.StagingBytes}, capacity={renderer.ValidationStagingCapacity}, {schedule}");
        check(uploads.StagingBytes > StagingLimit && renderer.ValidationStagingCapacity == StagingLimit,
            "a large batch stops growing the staging buffer at the limit");
        check(schedule.Submissions <= 10, "a batch above the limit is split into few submissions");
        check(CellsAreCorrect(large, fixture.LastCaptureSize.Width, version), "a split batch keeps all layer contents");
    }
}
