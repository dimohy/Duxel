using System.Diagnostics;

namespace Duxel.Platform.Windows;

/// <summary>A display that sleeps or was unplugged answers at once instead of waiting for its next refresh.
/// An app would then draw as fast as it can.</summary>
internal struct DisplaySleepDetector
{
    private const int EnoughEarlyAnswers = 4;
    private long _answeredAt;
    private int _earlyAnswers;

    /// <returns>True if the caller has to wait for one refresh interval itself.</returns>
    public bool Detect(long waitStart, long waitEnd, double refreshInterval)
    {
        // A single answer also comes early after a frame that took almost a whole refresh, or when the thread woke up late.
        var early = Stopwatch.GetElapsedTime(waitStart, waitEnd).TotalSeconds < .001 && (_earlyAnswers >= EnoughEarlyAnswers
            || Stopwatch.GetElapsedTime(_answeredAt, waitEnd).TotalSeconds < refreshInterval * .75);
        _earlyAnswers = early ? _earlyAnswers + 1 : 0;
        _answeredAt = waitEnd;
        return _earlyAnswers >= EnoughEarlyAnswers;
    }
}
