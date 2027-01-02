// dotnet run --file tests/Duxel.MacOS.App.Tests/CompareMotion.cs -- <capture> [<second capture>] [--timeline <new.tsv>]
// With a second independent capture, measure AppKit vs AppKit as a repeatability control.
// Never warp time, seek a better alignment, or treat an idle background as a matching animation.
using System.Globalization;
using System.Buffers.Binary;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const double target = 99.9;
string? timeline = args is [.., "--timeline", var output] ? output : null;
var paths = timeline == null ? args : args[..^2];
if (paths.Length is < 1 or > 2) throw new ArgumentException("Expected one paired run or two independent AppKit runs.");
var left = new Recording(paths[0]);
var right = paths.Length == 2 ? new Recording(paths[1]) : left;
if (left.Scale != right.Scale || left.Scheme != right.Scheme || left.Capture != right.Capture)
    throw new InvalidDataException("Different backing scales, color schemes or capture sources.");
if (paths.Length == 2 && left.Start == right.Start) throw new InvalidDataException("Expected independent AppKit runs.");
string[] actions = ["switchOn","switchOff","checkOn","checkOff","radio","plain","primary","glass","segments","slider"];
bool passed = true;
using var trace = timeline == null ? null : new StreamWriter(File.Open(timeline, FileMode.CreateNew, FileAccess.Write));
trace?.WriteLine("action\tside\tphase\tchangeMs\tchangeIntervalMs\tupMs\tposition\txPt\tsolidWidthPt\tred\tgreen\tblue\trimLuma");
Console.WriteLine("action\tsource\tfirstMs\trefFirstMs\tupMs\trefUpMs\tlastMs\trefLastMs\tchanges\trefChanges\tpixelMs\tmotionRGB\texactRGB\tpeakError\tpeakMs\tmotionIoU\tatLeast99_9");
for (int k = 0; k < actions.Length; ++k)
{
    var a = left.Sequence(k, paths.Length == 2 ? 1 : 0);
    var b = right.Sequence(k,1);
    if (paths.Length == 2 && Math.Abs(a.Up-b.Up) > 20)
        throw new InvalidDataException($"Press durations differ by more than two 100 Hz frames in {actions[k]}.");
    var minimum = 5 * left.Scale * left.Scale;
    var la = a.VisibleChanges(minimum);
    var lb = b.VisibleChanges(minimum);
    if (la.Count < 2 || lb.Count < 2 || la.First >= a.Up || lb.First >= b.Up || la.Settled <= a.Up || lb.Settled <= b.Up)
        throw new InvalidDataException($"No complete press/release in {actions[k]}.");
    if (trace != null)
    {
        a.Trace(trace, actions[k], paths.Length == 2 ? "AppKit1" : left.Renderer, left.Scale);
        b.Trace(trace, actions[k], paths.Length == 2 ? "AppKit2" : "Reference", left.Scale);
    }

    // Evaluate every interval between display changes on either side. Include
    // the last presented state for one 10 ms sample, excluding the idle tail.
    double end = Math.Max(la.Settled, lb.Settled) + 10;
    double pixelMs = 0, overlapMs = 0, error = 0, exact = 0, peak = 0, peakTime = 0;
    int i = 0, j = 0;
    for (double now = 0; now < end;)
    {
        while (i+1 < a.Samples.Count && a.Samples[i+1].Time <= now) ++i;
        while (j+1 < b.Samples.Count && b.Samples[j+1].Time <= now) ++j;
        double next = Math.Min(end, Math.Min(a.Next(i), b.Next(j)));
        var l = a.Samples[i].Bytes;
        var r = b.Samples[j].Bytes;
        var startL = a.Samples[0].Bytes;
        var startR = b.Samples[0].Bytes;
        long sum = 0;
        int count = 0, matches = 0, overlap = 0;
        for (int n = 0; n < l.Length; n += 3)
        {
            bool inLeft = Trial.Changed(l,startL,n), inRight = Trial.Changed(r,startR,n);
            if (!inLeft && !inRight) continue;
            if (inLeft && inRight) overlap++;
            int delta = Math.Abs(l[n]-r[n]) + Math.Abs(l[n+1]-r[n+1]) + Math.Abs(l[n+2]-r[n+2]);
            sum += delta;
            count++;
            if (delta == 0) matches++;
        }
        if (count >= minimum)
        {
            double duration = next - now;
            // Report spatial agreement independently. A matching area
            // can have the wrong tint and vice versa.
            pixelMs += count * duration;
            overlapMs += overlap * duration;
            error += sum * duration;
            exact += matches * duration;
            double mean = (double)sum / (count*3);
            if (mean > peak) { peak = mean; peakTime = now; }
        }
        now = next;
    }
    if (!(pixelMs > 0)) throw new InvalidDataException($"No motion in {actions[k]}.");
    double score = 100*(1-error/(pixelMs*3*255));
    passed &= score >= target;
    string source = paths.Length == 1 ? left.Renderer : "AppKitRepeat";
    Console.WriteLine($"{actions[k]}\t{source}\t{la.First:F3}\t{lb.First:F3}\t{a.Up:F3}\t{b.Up:F3}\t{la.Settled:F3}\t{lb.Settled:F3}\t{la.Count}\t{lb.Count}\t{pixelMs:F2}\t{score:F5}\t{100*exact/pixelMs:F5}\t{peak:F3}\t{peakTime:F3}\t{100*overlapMs/pixelMs:F5}\t{(score >= target ? "PASS" : "FAIL")}");
}
// A high mean over several actions cannot compensate for a failed one.
return passed ? 0 : 1;

readonly record struct Sample(double Time, byte[] Bytes);
sealed record Trial(double Up, double? FirstDrag, List<Sample> Samples)
{
    // Point coordinates in MacMotionProbe's 320 x 48 half-row. These samples explain
    // differences without changing the comparison mask or the input time origin.
    internal void Trace(TextWriter writer, string action, string side, int scale)
    {
        if (action is not ("switchOn" or "switchOff" or "slider" or "glass")) return;
        double last = 0;
        foreach (var (time, rgb) in Samples)
        {
            int Pixel(int x, int y) => 3 * (320 * scale * y + x);
            double Channel(int x, int y, int channel)
            {
                int sum = 0;
                for (int j = (y - 1) * scale; j < (y + 1) * scale; j++)
                    for (int i = (x - 2) * scale; i < (x + 2) * scale; i++)
                        sum += rgb[Pixel(i,j) + channel];
                return sum / (8.0 * scale * scale);
            }
            string phase = time == 0 ? "before" : time >= Up ? "release" : time >= FirstDrag ? "drag" : "press";
            var (x, y, rimY) = action switch
            {
                "slider" => (60, 20, 16),
                "glass" => (55, 16, 13),
                _ => (51, 24, 14)
            };
            string kind = "";
            double? position = null, solidWidth = null;
            if (action == "slider")
            {
                // The filled part ends at the exposed edge of the opaque knob and
                // continues underneath the transparent lens. This is not its center.
                kind = "accentEnd";
                for (int col = 288 * scale - 1; col >= 24 * scale; --col)
                {
                    int n = Pixel(col, y * scale);
                    if (rgb[n+2] - rgb[n] <= 60) continue;
                    position = (col + 1.0) / scale;
                    break;
                }
            }
            else if (action != "glass")
            {
                kind = "solidCenter";
                // Only count a contiguous white center. A fully lifted lens has
                // no solid center, so leave its coordinate blank.
                int run = 0, longest = 0;
                for (int col = 24 * scale; col < 78 * scale; ++col)
                {
                    int n = Pixel(col, y * scale);
                    run = rgb[n] > 246 && rgb[n+1] > 246 && rgb[n+2] > 246 ? run + 1 : 0;
                    if (run <= longest || run < 12 * scale) continue;
                    longest = run;
                    position = (col + 1 - run * .5) / scale;
                    solidWidth = (double)run / scale;
                }
            }
            double rim = .2126*Channel(x,rimY,0) + .7152*Channel(x,rimY,1) + .0722*Channel(x,rimY,2);
            writer.WriteLine($"{action}\t{side}\t{phase}\t{time:F6}\t{time-last:F6}\t{Up:F6}\t{kind}\t{position:F3}\t{solidWidth:F3}\t{Channel(x,y,0):F3}\t{Channel(x,y,1):F3}\t{Channel(x,y,2):F3}\t{rim:F3}");
            last = time;
        }
    }

    // Ignore sub-4-level compositing noise. Keep a pixel if either side
    // differs from its own pre-press image in any of the three channels.
    internal static bool Changed(byte[] a, byte[] b, int n) => Math.Abs(a[n]-b[n]) > 3 ||
        Math.Abs(a[n+1]-b[n+1]) > 3 || Math.Abs(a[n+2]-b[n+2]) > 3;

    internal double Next(int i) => i+1 < Samples.Count ? Samples[i+1].Time : double.PositiveInfinity;

    internal (double First, double Settled, int Count) VisibleChanges(int minimum)
    {
        // Small steps accumulate during a fade. Comparing only adjacent frames
        // would make a 240 Hz sample appear to end much sooner than 100 Hz.
        bool Different(int i, int j)
        {
            var a = Samples[i].Bytes;
            var b = Samples[j].Bytes;
            int count = 0;
            for (int p = 0; p < a.Length; p += 3)
                if (Changed(a,b,p) && ++count == minimum) return true;
            return false;
        }
        int previous = 0, changes = 0;
        double first = 0;
        for (int i = 1; i < Samples.Count; ++i)
        {
            if (!Different(previous,i)) continue;
            if (++changes == 1) first = Samples[i].Time;
            previous = i;
        }
        // The settling time is the first frame after the last significant
        // departure from the final image, including overshoot and reversals.
        int settled = Samples.Count - 1;
        while (settled > 0 && !Different(settled-1,Samples.Count-1)) --settled;
        return (first, Samples[settled].Time, changes);
    }
}

sealed class Recording
{
    private static ReadOnlySpan<int> Rows => [0,0,1,1,2,3,4,5,6,7];
    private readonly List<double>[] _events = Enumerable.Range(0,20).Select(_ => new List<double>()).ToArray();
    private readonly record struct Frame(double Time, long Offset);
    private readonly List<Frame>[] _frames = Enumerable.Range(0,8).Select(_ => new List<Frame>()).ToArray();
    private readonly string _path;
    internal int Scale { get; }
    internal string Renderer { get; }
    internal string Scheme { get; }
    internal string Capture { get; }
    internal double Start => _events[0][0];

    internal Recording(string folder)
    {
        // Only a verified empty native hierarchy identifies a Duxel run.
        // An older, unlabeled capture cannot establish rendering provenance.
        var fieldsOfSource = File.ReadAllText(Path.Combine(folder,"source.tsv")).TrimEnd('\r','\n').Split('\t');
        if (fieldsOfSource is not (["Duxel","0","dark" or "light","display" or "window","paired" or "alternating"] or
            ["AppKit","255","dark" or "light","display" or "window","alternating"]))
            throw new InvalidDataException("Missing or inconsistent renderer provenance.");
        Renderer = fieldsOfSource[0];
        Scheme = fieldsOfSource[2];
        Capture = fieldsOfSource[3];
        bool paired = fieldsOfSource[4] == "paired";
        int current = -1;
        int partner = -1;
        double last = 0;
        int[] responses = new int[10];
        double slider = 0;
        foreach (var line in File.ReadLines(Path.Combine(folder,"events.tsv")))
        {
            var fields = line.Split('\t');
            if (fields.Length != 5 || fields[0] is not ("action" or "event"))
                throw new InvalidDataException("Malformed event.");
            int id = int.Parse(fields[2]), row = int.Parse(fields[1]);
            double time = double.Parse(fields[3]);
            if (id < 0 || id >= 20 || Rows[id/2] != row || !double.IsFinite(time) ||
                (partner < 0 ? time <= last : id != partner || time != last || fields[0] != "event"))
                throw new InvalidDataException("Unexpected row, time or missing paired event.");
            last = time;
            if (fields[0] == "action")
            {
                // Only the right-hand column has an AppKit target. Verify
                // responses, not just the mouse events sent to the window.
                double value = double.Parse(fields[4]);
                if (id != current || (id & 1) == 0 || !double.IsFinite(value))
                    throw new InvalidDataException("Unexpected AppKit response.");
                int action = id / 2;
                if (row == 7)
                {
                    if (_events[id].Count < 2 || value < slider || value > 1 ||
                        responses[action] == 0 && Math.Abs(value-.25) > .005)
                        throw new InvalidDataException("Unexpected slider drag.");
                    slider = value;
                }
                else if (_events[id].Count != 3 ||
                    value != (action is 1 or 3 ? 0 : action == 8 ? 2 : 1))
                    throw new InvalidDataException($"Unexpected AppKit value in trial {id}.");
                responses[action]++;
                continue;
            }
            int step = int.Parse(fields[4]);
            int next = step == 0 ? current + 1 : paired ? current - 1 : current;
            if (id != (partner < 0 ? next : partner) || _events[id].Count != step)
                throw new InvalidDataException("Unexpected event order.");
            _events[id].Add(time);
            if (paired && partner < 0)
                partner = id + 1;
            else
            {
                partner = -1;
                current = id;
            }
        }
        for (int i = 0; i < _events.Length; ++i)
            if (_events[i].Count != (Rows[i/2] == 7 ? 10 : 3))
                throw new InvalidDataException($"Missing events for trial {i}.");

        if (partner >= 0) throw new InvalidDataException("Missing last paired event.");
        if (responses.Take(9).Any(c => c != 1) || responses[9] < 3 || Math.Abs(slider - .68) > .005)
            throw new InvalidDataException("Missing, duplicate or incomplete AppKit actions.");

        // Index the recording once, then decode one trial at a time. Two
        // complete Retina captures can otherwise retain almost a GB of BGRA.
        _path = Path.Combine(folder,"frames.bin");
        using var stream = File.OpenRead(_path);
        Span<byte> header = stackalloc byte[24];
        last = 0;
        while (stream.Position < stream.Length)
        {
            stream.ReadExactly(header);
            double time = BinaryPrimitives.ReadDoubleLittleEndian(header);
            int row = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
            int w = BinaryPrimitives.ReadInt32LittleEndian(header[12..]);
            int h = BinaryPrimitives.ReadInt32LittleEndian(header[16..]);
            if (Scale == 0) Scale = w / 640;
            if (Scale is < 1 or > 2 || w != Scale*640 || h != Scale*48 || row is < 0 or > 7 ||
                !double.IsFinite(time) || time <= 0 || time < last || BinaryPrimitives.ReadInt32LittleEndian(header[20..]) != 0)
                throw new InvalidDataException("Invalid frame header or non-monotonic presentation time.");
            if (stream.Length-stream.Position < w*h*4 ||
                _frames[row].Count != 0 && time <= _frames[row][^1].Time)
                throw new InvalidDataException("Truncated or duplicate displayed frame.");
            _frames[row].Add(new(time,stream.Position));
            stream.Position += w*h*4;
            last = time;
        }
        if (Scale == 0 || _frames.Any(f => f.Count == 0 || f[0].Time >= _events[0][1]) ||
            last < _events[^1][^1]) throw new InvalidDataException("Incomplete displayed sequence.");
    }

    internal Trial Sequence(int action, int side)
    {
        var events = _events[action*2+side];
        double down = events[1], up = events[^1];
        var frames = _frames[Rows[action]];
        int before = frames.FindLastIndex(s => s.Time <= down);
        if (before < 0) throw new InvalidDataException("Missing baseline.");
        int w = Scale*320, h = Scale*48;
        var samples = new List<Sample>();
        using var stream = File.OpenRead(_path);
        var bgra = GC.AllocateUninitializedArray<byte>(w*h*8);
        foreach (var image in frames.Skip(before))
        {
            if (image.Time > up+.9) break;
            stream.Position = image.Offset;
            stream.ReadExactly(bgra);
            var pixels = GC.AllocateUninitializedArray<byte>(w*h*3);
            int p = 0;
            for (int y = 0; y < h; y++)
            {
                int idx = (2*y + side)*w*4;
                for (int x = 0; x < w; x++, idx+=4)
                {
                    pixels[p++] = bgra[idx+2];
                    pixels[p++] = bgra[idx+1];
                    pixels[p++] = bgra[idx];
                }
            }
            if (samples.Count == 0 || !pixels.AsSpan().SequenceEqual(samples[^1].Bytes))
                samples.Add(new(Math.Max(0,(image.Time-down)*1000),pixels));
        }
        return new((up-down)*1000, events.Count > 3 ? (events[2]-down)*1000 : null, samples);
    }
}
