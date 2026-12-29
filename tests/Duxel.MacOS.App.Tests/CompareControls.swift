// swiftc -O CompareControls.swift -o CompareControls
// ./CompareControls appkit-dir duxel-dir [--inactive | --focus]
// ./CompareControls --typography capture-dir
// Inputs are SampleControls.swift's native.tsv and appkit-{light,dark}.png,
// plus the Gallery's --verify-style output {light,dark}.png and {light,dark}.out.
// --focus checks the ring before and after typing and the exterior after
// blur. The two independent windows must have the same backing scale.
// The score samples the union of AppKit frames, not the empty window margins.
// Require each frame, visible inset, foreground mask, corner and RGB score
// independently. The exact-pixel fraction is also reported, separately.
import Foundation
import CoreGraphics
import ImageIO

func fail(_ message: String) -> Never {
    FileHandle.standardError.write(Data((message + "\n").utf8))
    exit(2)
}

struct Raster {
    let width: Int
    let height: Int
    let pixels: [UInt8]
    init(_ url: URL) {
        guard let source = CGImageSourceCreateWithURL(url as CFURL, nil),
              let image = CGImageSourceCreateImageAtIndex(source, 0, nil),
              let space = CGColorSpace(name: CGColorSpace.sRGB) else { fail("Unreadable image \(url.path)") }
        let w = image.width, h = image.height
        guard w <= 4096, h <= 4096 else { fail("Unexpected dimensions for \(url.path)") }
        width = w
        height = h
        var bytes = [UInt8](repeating: 0, count: w * h * 4)
        bytes.withUnsafeMutableBytes { storage in
            guard let context = CGContext(data: storage.baseAddress, width: w, height: h, bitsPerComponent: 8,
                bytesPerRow: w * 4, space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue |
                CGBitmapInfo.byteOrder32Big.rawValue) else { fail("Failed to allocate sRGB context") }
            context.draw(image, in: CGRect(x: 0, y: 0, width: w, height: h))
        }
        pixels = bytes
    }
}

// ScreenCaptureKit can return a partially covered edge even on the
// progress indicator's opaque window. Compare premultiplied samples over
// both black and white, taking the larger error per channel. This bounds
// the visible error over every background, without omitting edge pixels.
func channelError(_ a: Raster, _ b: Raster, _ offset: Int, _ channel: Int) -> Int {
    let rgb = Int(a.pixels[offset+channel]) - Int(b.pixels[offset+channel])
    let alpha = Int(a.pixels[offset+3]) - Int(b.pixels[offset+3])
    return max(abs(rgb),abs(rgb-alpha))
}

struct Stats {
    var count = 0, error = 0, exact = 0
    mutating func add(_ delta: Int) {
        count += 1
        error += delta
        if delta == 0 { exact += 1 }
    }
    var similarity: Double { 100 - 100 * Double(error) / Double(count * 3 * 255) }
    func report(_ scheme: String, _ label: String) {
        guard count > 0 else { fail("No pixels in \(scheme) \(label)") }
        print("\(scheme)\t\(label)\t\(count)\t\(String(format: "%.5f", similarity))\t" +
              String(format: "%.5f", 100 * Double(exact) / Double(count)))
    }
}

func lines(_ url: URL) -> [String] {
    guard let s = try? String(contentsOf: url, encoding: .utf8) else { fail("Missing \(url.path)") }
    return s.split(whereSeparator: \.isNewline).map(String.init)
}

// Compare the Duxel layout allocation with AppKit's alignment rectangle.
// Text fields used as labels include two points of horizontal trim on each
// side. A separator's one-point frame is painted on the preceding pixel.
func coordinates(_ value: String) -> [Double] {
    let result = value.split(separator:",", omittingEmptySubsequences:false).compactMap { Double($0) }
    guard result.count == 4 && result.allSatisfy({ $0.isFinite && abs($0) < 4096 }) else {
        fail("Invalid rectangle \(value)")
    }
    return result
}

struct Extent {
    var left = Int.max, top = Int.max, right = Int.min, bottom = Int.min
    mutating func add(_ x: Int, _ y: Int) {
        left = min(left,x); top = min(top,y)
        right = max(right,x); bottom = max(bottom,y)
    }
    func insets(_ w: Int, _ h: Int) -> String {
        if left > right { return "-" }
        return "\(left),\(top),\(w-1-right),\(h-1-bottom)"
    }
}

func coverage(_ a: Raster, _ b: Raster, _ x0: Int, _ y0: Int, _ x1: Int, _ y1: Int,
              _ label: String, _ scale: Int) -> (report: String, matches: Bool) {
    // Exterior background is local to the control, including inside a group.
    // Threshold each capture against its own background before comparing masks.
    let sample = ((y0-3*scale)*a.width + x0-3*scale)*4
    guard sample >= 0 else { fail("Missing control surround") }
    var ref = Extent(), test = Extent(), any = 0, both = 0
    var edge = Stats(), full = Stats()
    let lowY = label == "separator" ? y0 - scale : y0
    for y in lowY..<y1 {
        for x in x0..<x1 {
            let at = (y*a.width + x)*4
            var da = 0, db = 0, delta = 0
            for k in 0..<3 {
                let ca = Int(a.pixels[at+k]), cb = Int(b.pixels[at+k])
                da = max(da,abs(ca - Int(a.pixels[sample+k])))
                db = max(db,abs(cb - Int(b.pixels[sample+k])))
                delta += channelError(a,b,at,k)
            }
            if da > 3 { ref.add(x-x0,y-y0) }
            if db > 3 { test.add(x-x0,y-y0) }
            if da > 3 || db > 3 { any += 1 }
            if da > 3 && db > 3 { both += 1 }
            if min(x-x0,x1-1-x) < 12*scale && min(y-y0,y1-1-y) < 12*scale { edge.add(delta) }
            full.add(delta)
        }
    }
    guard any > 0, edge.count > 0, full.count > 0 else { fail("Missing visible \(label)") }
    let w = x1-x0, h = y1-y0, overlap = 100 * Double(both) / Double(any)
    let report = "\(ref.insets(w,h))\t\(test.insets(w,h))\t" +
        String(format:"%.5f\t%.5f\t%.5f\t%.5f", overlap, edge.similarity, full.similarity, Double(full.exact)*100/Double(full.count))
    let matches = ref.insets(w,h) == test.insets(w,h) && overlap >= target &&
        edge.similarity >= target && full.similarity >= target
    return (report, matches)
}

let target = 99.9
let arguments = CommandLine.arguments
// A small text change can disappear in the score of an otherwise empty
// window. Compare each caption in place, down to its four ink insets.
func compareCaptions(_ directory: URL) {
    let log = lines(directory.appendingPathExtension("out"))
    let switches = ["toggle","vsync","events","repaints","theme"]
    let names = ["checkbox","files","shared","button","radio","text","binding","popup","selected","segment","heading"] + switches
    let keys = Set(names.flatMap { id in ["dark","light"].map { id + "-" + $0 } })
    var seen = Set<String>()
    print("control\tappearance\tscale\tAppKitInsets\tDuxelInsets\tcaptionRGB\texactRGB\tinkRGB")
    var passed = true
    for line in log where line.hasPrefix("TYPE ") {
        let p = line.split(separator: " ").map(String.init)
        guard p.count == 8, let scale = Int(p[7]), [1,2].contains(scale) else { fail("Invalid \(line)") }
        let key = p[1]+"-"+p[2]
        guard keys.contains(key), seen.insert(key).inserted else { fail("Unexpected caption \(key)") }
        let limits = p[3...6].compactMap { Double($0) }.filter { $0.isFinite && (0...4096).contains($0) }
        guard limits.count == 4 else { fail("Invalid bounds \(line)") }
        let isSwitch = switches.contains(p[1])
        let image = isSwitch ? "toggle-"+p[2] : key
        let a = Raster(directory.appendingPathComponent(image+"-AppKit.png"))
        let b = Raster(directory.appendingPathComponent(image+"-Duxel.png"))
        let sx = Int((limits[0]*Double(scale)).rounded()), sy = Int((limits[1]*Double(scale)).rounded())
        let w = Int((limits[2]*Double(scale)).rounded()), h = Int((limits[3]*Double(scale)).rounded())
        guard a.width == b.width, a.height == b.height, sx+w <= a.width, sy+h <= a.height,
              h >= 16*scale, w > 24*scale else { fail("Invalid capture size for \(key)") }
        // Skip the bezel or mark, leaving room to detect a change in the gap.
        let xs, xe, ys: Int
        switch p[1] {
        case "button", "selected", "segment": (xs, xe, ys) = (6*scale, w-6*scale, 3*scale)
        case "popup": (xs, xe, ys) = (6*scale, w-24*scale, 3*scale)
        case "text", "heading", "binding": (xs, xe, ys) = (0, w, 0)
        case _ where isSwitch: (xs, xe, ys) = (58*scale, w, 0)
        case "radio": (xs, xe, ys) = (20*scale, min(w, 112*scale), 0)
        default: (xs, xe, ys) = (20*scale, w, 0)
        }
        guard xe-xs > scale && h > 2*ys else { fail("Empty caption area for \(key)") }
        let sample = ((sy+ys)*a.width + sx+xs+scale)*4
        var ref = Extent(), test = Extent(), stats = Stats()
        for y in ys..<h-ys {
            for x in xs..<xe {
                let at = ((sy+y)*a.width + sx+x)*4
                var da = 0, db = 0, delta = 0
                for k in 0..<3 {
                    da = max(da,abs(Int(a.pixels[at+k])-Int(a.pixels[sample+k])))
                    db = max(db,abs(Int(b.pixels[at+k])-Int(b.pixels[sample+k])))
                    delta += channelError(a,b,at,k)
                }
                if da > 80 { ref.add(x,y) }
                if db > 80 { test.add(x,y) }
                stats.add(delta)
            }
        }
        let original = ref.insets(w,h), actual = test.insets(w,h)
        guard original != "-", actual != "-" else { fail("Empty caption for \(key)") }
        // A long empty margin on a radio button or picker must not dilute an
        // error in a short word. Score the union of the two ink boxes as well.
        var ink = Stats()
        for y in min(ref.top, test.top)...max(ref.bottom, test.bottom) {
            for x in min(ref.left, test.left)...max(ref.right, test.right) {
                let at = ((sy+y)*a.width + sx+x)*4
                var delta = 0
                for k in 0..<3 { delta += channelError(a,b,at,k) }
                ink.add(delta)
            }
        }
        print("\(p[1])\t\(p[2])\t\(scale)\t\(original)\t\(actual)\t" +
              String(format:"%.5f\t%.5f\t%.5f", stats.similarity,
                     Double(stats.exact)*100/Double(stats.count), ink.similarity))
        if original != actual || stats.similarity < target || ink.similarity < target { passed = false }
    }
    guard seen == keys, passed, log.contains("PASS \(keys.count*4) native checks."),
          log.filter({ $0.hasPrefix("APPKIT title=") && $0.contains(" size=13.00 ") }).count == keys.count-2,
          log.filter({ $0.hasPrefix("APPKIT title=") && $0.contains(" size=16.00 ") }).count == 2 else {
        fail("Missing or mismatched Gallery captions")
    }
}
if arguments.count == 3, arguments[1] == "--typography" {
    compareCaptions(URL(fileURLWithPath: arguments[2], isDirectory: false))
    exit(0)
}
guard arguments.count == 3 || (arguments.count == 4 && ["--inactive","--focus"].contains(arguments[3])) else {
    fail("Usage: CompareControls appkit-dir duxel-dir [--inactive | --focus]")
}
let reference = URL(fileURLWithPath: arguments[1])
let candidate = URL(fileURLWithPath: arguments[2])
if arguments.last == "--focus" {
    var passed = true
    let log = lines(candidate.appendingPathComponent("sidebar.out"))
    let states = ["idle","focus","type","blur"]
    print("scheme\tpixels\tmaskIoU\tcornerRGB\tringRGB\texactRGB\tblurResidue\tpage\tstate")

    func checkField(_ a: [Raster], _ scheme: String, _ page: String) {
        let key = (scheme == "light" ? "light-" : "") + page
        let bounds = log.filter { $0.hasPrefix("FIELD \(key) ") }
        guard bounds.count == 1, let row = bounds.first,
              let start = row.firstIndex(of:"{"), let end = row.firstIndex(of:"}"), start < end else {
            fail("Missing field bounds for \(key)")
        }
        let parts = row[row.index(after:start)..<end].split(separator:",").compactMap {
            Int($0.split(separator:"=").last?.trimmingCharacters(in:.whitespaces) ?? "")
        }
        guard parts.count == 4, parts[2] == 260, parts[3] == 24 else { fail("Unexpected field size") }
        let windows = states.map { Raster(candidate.appendingPathComponent("sidebar/\(key)-window-\($0).png")) }
        let scale = a[0].width/810
        guard (1...2).contains(scale),
              a.allSatisfy({ $0.width == 810*scale && $0.height == 568*scale }),
              windows.allSatisfy({ $0.width == 1440*scale && $0.height == 900*scale }),
              parts[0] >= 4, parts[1] >= 4, parts[0] <= windows[0].width/scale-264, parts[1] <= windows[0].height/scale-28 else {
            fail("Mismatched display scales, invalid origin or cropped test window for \(key)")
        }
        // Compare the two focused states separately. Both use the same
        // baseline and the same frame after keyboard focus moves away.
        for index in 1...2 {
            let native = [a[0], a[index], a[3]]
            let gallery = [windows[0], windows[index], windows[3]]
            checkRing(native, gallery, scheme, page, states[index], parts[0], parts[1], scale)
        }
    }

    func checkRing(_ a: [Raster], _ b: [Raster], _ scheme: String, _ page: String,
                   _ state: String, _ left: Int, _ top: Int, _ scale: Int) {
        var whole = Stats(), corners = Stats(), overlap = 0, residue = 0
        var ext = Extent(), ref = Extent()
        let w=260*scale, h=24*scale
        // Use the union of both focus masks. Ignore blinking carets, text
        // selection and untouched background. Check all exterior pixels on blur.
        for y in -4*scale..<h+4*scale {
            for x in -4*scale..<w+4*scale {
                let dx=min(x,w-1-x), dy=min(y,h-1-y)
                if min(dx,dy) >= 3*scale { continue }
                let i = ((314*scale+y)*a[0].width+24*scale+x)*4
                let j = ((top*scale+y)*b[0].width+left*scale+x)*4
                var da=0, db=0, delta=0, restored=true
                for c in 0..<3 {
                    da=max(da,channelError(a[0],a[1],i,c))
                    db=max(db,channelError(b[0],b[1],j,c))
                    delta += abs(Int(a[1].pixels[i+c])-Int(b[1].pixels[j+c]))
                    if a[0].pixels[i+c] != a[2].pixels[i+c] || b[0].pixels[j+c] != b[2].pixels[j+c] {
                        restored = false
                    }
                }
                if min(dx,dy)<0 && !restored { residue += 1 }
                if da > 6 { ref.add(x,y) }
                if db > 6 { ext.add(x,y) }
                if da <= 6 && db <= 6 { continue }
                if da > 6 && db > 6 { overlap += 1 }
                whole.add(delta)
                if dx < 9*scale && dy < 9*scale { corners.add(delta) }
            }
        }
        guard whole.count > 0, corners.count > 0 else { fail("Missing field focus indicator for \(scheme) \(page) \(state)") }
        let iou=100*Double(overlap)/Double(whole.count)
        print("\(scheme)\t\(whole.count)\t" +
              String(format:"%.5f\t%.5f\t%.5f\t%.5f\t%d",iou,corners.similarity,whole.similarity,
                     Double(whole.exact)*100/Double(whole.count),residue) + "\t\(page)\t\(state)")
        if residue != 0 || ref.insets(w,h) != ext.insets(w,h) || iou < target ||
            corners.similarity < target || whole.similarity < target { passed=false }
    }
    for scheme in ["light","dark"] {
        let appKit = states.map {
            Raster(reference.appendingPathComponent("appkit-\(scheme)-\($0).png"))
        }
        for page in ["Widget.TextField", "Widget.Text", "Widget themes"] {
            checkField(appKit, scheme, page)
        }
    }
    exit(passed ? 0 : 1)
}

let active = arguments.count == 3
let rows = lines(reference.appendingPathComponent("native.tsv")).map { $0.components(separatedBy: "\t") }
let expected = ["text": 6, "push": 2, "primary": 2, "adjust": 2, "glass": 2, "checkbox": 4,
                "switch": 4, "radio": 4, "slider": 2, "segments": 2, "search": 2, "popup": 2,
                "edit": 2, "group": 2, "separator": 2, "trailingSwitch": 2,
                "combo": 2, "stepper": 2, "progress": 2]
let fixture = ["text","push","primary","adjust","glass","checkbox","switch","radio","checkbox","switch",
               "radio","slider","segments","search","popup","edit","group","text","separator","text","trailingSwitch",
               "combo","stepper","progress"]
var geometry = "scheme\tindex\tcontrol\tappKitRectPt\tduxelRectPt\tmaxDeltaPt\tappKitInsetsPx\tduxelInsetsPx\tmaskIoU\tcornerRGB\trgb\texactRGB\n"
var passed = true
print("scheme\tarea\tpixels\tmeanRGBSimilarityPercent\texactRGBPercent")
for scheme in ["light","dark"] {
    let windows = rows.filter { $0.starts(with: ["window",scheme]) }
    guard windows.count == 1, let window = windows.first, window.count == 7,
          window[2] == String(active), window[3] == String(active),
          let scale = Double(window[6]), scale == 1 || scale == 2 else {
        fail("AppKit activation or scale mismatch for \(scheme)")
    }
    let output = lines(candidate.appendingPathComponent("\(scheme).out"))
    let views = output.filter { $0.hasPrefix("view\t") }
    guard output.filter({ $0.hasPrefix("Host active=") }) == ["Host active=" + (active ? "True" : "False")],
          views.count == expected.values.reduce(0,+),
          Set(views.compactMap { Int($0.split(separator:"\t").dropFirst().first ?? "") }) == Set(0..<views.count)
    else { fail("Duxel activation or widget count mismatch for \(scheme)") }

    var actual = [Int:[Double]]()
    for line in views {
        let fields = line.components(separatedBy:"\t")
        guard fields.count == 3, let index = Int(fields[1]) else { fail("Invalid Duxel entry") }
        actual[index] = coordinates(fields[2])
    }
    var columns = [0,0]
    let a = Raster(reference.appendingPathComponent("appkit-\(scheme).png"))
    let b = Raster(candidate.appendingPathComponent("\(scheme).png"))
    guard a.width == Int(scale * 810), a.height == Int(scale * 568),
          a.width == b.width, a.height == b.height else { fail("Incompatible pixel sizes for \(scheme)") }
    var seen = [String:Int](), measurements = [String:Stats]()
    var union = Stats(), foreground = Stats()
    var visited = [Bool](repeating: false, count: a.width * a.height)
    let background = Int(12 * scale) * (a.width + 1) * 4
    for row in rows where row.starts(with: ["view",scheme]) {
        guard row.count >= 4 else { fail("Invalid reference entry") }
        let label = row[2]
        seen[label, default: 0] += 1
        let frame = coordinates(row[3])
        // The native fixture emits both headings first. Match by semantic
        // order within each column, never by nearest pixels or target width.
        let column = frame[0] < 403 ? 0 : 1
        let index = column * fixture.count + columns[column]
        guard columns[column] < fixture.count, label == fixture[columns[column]], let layout = actual[index],
              row.count >= 5 else { fail("Unexpected \(scheme) \(label) at index \(index)") }
        columns[column] += 1
        var aligned = frame
        if label == "text" {
            let trim = coordinates(row[4])
            aligned[0] += trim[1]
            aligned[2] -= trim[1] + trim[3]
        }
        let displacement = zip(aligned,layout).map { abs($0.0 - $0.1) }.max()!
        if displacement > 0.001 {
            FileHandle.standardError.write(Data("Layout mismatch for \(scheme) \(label) #\(index): \(aligned) vs \(layout)\n".utf8))
            passed = false
        }
        let x0 = Int(floor(frame[0]*scale)), y0 = Int(floor(frame[1]*scale))
        let x1 = Int(ceil((frame[0]+frame[2])*scale)), y1 = Int(ceil((frame[1]+frame[3])*scale))
        guard x0 >= 0, y0 >= 0, x0 < x1, y0 < y1, x1 <= a.width, y1 <= a.height else {
            fail("Out of range \(label) frame")
        }
        let rect = { (values:[Double]) in values.map { String(format:"%g",$0) }.joined(separator:",") }
        let metrics = coverage(a,b,x0,y0,x1,y1,label,Int(scale))
        if !metrics.matches { passed = false }
        geometry += "\(scheme)\t\(index)\t\(label)\t\(rect(aligned))\t\(rect(layout))\t\(displacement)\t\(metrics.report)\n"
        var part = measurements[label] ?? Stats()
        for y in y0..<y1 {
            for x in x0..<x1 {
                let index = y * a.width + x
                let i = index * 4
                guard a.pixels[i+3] > 0, b.pixels[i+3] == 255 || b.pixels[i+3] == a.pixels[i+3]
                else { fail("Unexpected transparency at \(x),\(y)") }
                var delta = 0, hasInk = false
                for k in 0..<3 {
                    delta += channelError(a,b,i,k)
                    if a.pixels[i+k] != a.pixels[background+k] || b.pixels[i+k] != b.pixels[background+k] { hasInk = true }
                }
                part.add(delta)
                if !visited[index] {
                    union.add(delta)
                    if hasInk { foreground.add(delta) }
                    visited[index] = true
                }
            }
        }
        measurements[label] = part
    }
    guard seen == expected else { fail("Incomplete or duplicate reference controls in \(scheme)") }
    for label in measurements.keys.sorted() { measurements[label]?.report(scheme,label) }
    foreground.report(scheme,"foreground")
    union.report(scheme,"widgets")
    if union.similarity < target || foreground.similarity < target { passed = false }
}
try geometry.write(to: candidate.appendingPathComponent("geometry.tsv"), atomically:true, encoding:.utf8)
if !passed { exit(1) }
