// swiftc -O -framework AppKit SampleControls.swift -o SampleControls
// Run in a writable, empty directory on macOS 27. Captures only this process's own views.
import AppKit
import ScreenCaptureKit

if let output=CommandLine.arguments.dropFirst().first {
 guard FileManager.default.changeCurrentDirectoryPath(output) else {
  FileHandle.standardError.write(Data("Cannot open reference directory.\n".utf8))
  exit(1)
 }
}
let app = NSApplication.shared
let inactive = CommandLine.arguments.dropFirst(2).first == "--inactive"
let focusTest = CommandLine.arguments.dropFirst(2).first == "--focus"
app.setActivationPolicy(inactive ? .accessory : .regular)
let width:CGFloat=810, height:CGFloat=568
let win=NSWindow(contentRect:NSRect(x:0,y:0,width:width,height:height),styleMask:[.titled,.closable],backing:.buffered,defer:false)
win.title = "Duxel  /  AppKit reference"
win.isReleasedWhenClosed = false
win.colorSpace = .sRGB
final class PaletteView:NSView {
 override var isOpaque:Bool { true }
 override func draw(_ rect:NSRect) { NSColor.windowBackgroundColor.setFill();rect.fill() }
}
let content = PaletteView(frame:NSRect(x:0,y:0,width:width,height:height))
content.wantsLayer=true
win.contentView=content
func rgb(_ color:NSColor)->String {
 guard let c=color.usingColorSpace(.sRGB) else { return "pattern" }
 return [c.redComponent,c.greenComponent,c.blueComponent,c.alphaComponent].map { String(Int(($0*255).rounded())) }.joined(separator:",")
}
func frame(_ x:CGFloat, _ y:CGFloat,_ w:CGFloat, _ h:CGFloat)->NSRect { NSRect(x:x,y:height-y-h,width:w,height:h) }
var fixture=[(String,NSView)]()
@discardableResult func place<T:NSView>(_ view:T, _ name:String, _ x:CGFloat, _ y:CGFloat,_ w:CGFloat?=nil, _ h:CGFloat?=nil)->T{
 let size=view.fittingSize
 view.frame=frame(x,y,w ?? size.width,h ?? size.height)
 content.addSubview(view)
 fixture.append((name,view))
 return view
}
func text(_ str:String,_ x:CGFloat,_ y:CGFloat, _ bold:Bool=false){
 let t=NSTextField(labelWithString:str); t.font=NSFont.systemFont(ofSize:bold ? 16:13, weight:bold ? .semibold:.regular)
 place(t,"text",x,y)
}
text("버튼과 선택",24,18,true)
text("컨트롤 상태",427,18,true)
for col in 0..<2 {
 let x=CGFloat(24+col*403)
 let ok = col==0
 let push=NSButton(title:"취소",target:nil,action:nil); push.isEnabled=ok;push.bezelStyle = .push
 place(push,"push",x,54)
 let primary=NSButton(title:"확인",target:nil,action:nil);primary.isEnabled=ok; primary.bezelStyle = .push
 if ok { primary.keyEquivalent = "\r" }
 else { primary.bezelColor = .controlAccentColor }
 place(primary,"primary",x+86,54)
 let extra=NSButton(title:"조절…",target:nil,action:nil);extra.isEnabled=ok;extra.bezelStyle = .push
 place(extra,"adjust", x+174,54)
 let g=NSButton(title:"더 보기",target:nil,action:nil);g.isEnabled=ok;g.bezelStyle = .glass
 place(g,"glass",x+274,49)
 for i in 0..<2 {
  let y=CGFloat(100+i*36)
  let cb=NSButton(checkboxWithTitle:"알림 허용",target:nil,action:nil)
  cb.state = i==0 ? .on:.off;cb.isEnabled=ok
  place(cb,"checkbox",x,y)
  let sw=NSSwitch();sw.state=i==0 ? .on:.off;sw.isEnabled=ok
  place(sw,"switch",x+153,y)
  let rb=NSButton(radioButtonWithTitle:i==0 ? "라이트 모드" : "다크 모드",target:nil,action:nil)
  rb.state = i==0 ? .on:.off;rb.isEnabled=ok
  place(rb,"radio",x+251,y)
 }
 let slider=NSSlider(value:0.43,minValue:0,maxValue:1,target:nil,action:nil);slider.isEnabled=ok
 place(slider,"slider",x,181,343)
 let seg=NSSegmentedControl(labels:["일반","화면 모드","사이드바"],trackingMode:.selectOne,target:nil,action:nil)
 seg.selectedSegment=1;seg.segmentStyle = .automatic;seg.isEnabled=ok
 place(seg,"segments",x,225,344)
 let search=NSSearchField(); search.placeholderString="검색";search.isEnabled=ok
 place(search,"search",x,271,213)
 let menu=NSPopUpButton();menu.addItems(withTitles:["자동","라이트 모드","다크 모드"]);menu.isEnabled=ok
 place(menu,"popup",x+225,271,118)
 let edit=NSTextField(string:"화면 모드 설정"); edit.isEnabled=ok; edit.isBezeled=true; edit.bezelStyle = .roundedBezel
 place(edit,"edit",x,314,343)
 let box=NSBox();box.titlePosition = .noTitle
 place(box,"group",x,360,344,105)
 text("강조 색상",x+14,373)
 let line=NSBox();line.boxType = .separator
 place(line,"separator",x+13,405,318,1)
 text("투명도 줄이기",x+14,424)
 let toggle=NSSwitch();toggle.state = .on;toggle.isEnabled=ok
 place(toggle,"trailingSwitch",x+291,423)

 let combo=NSComboBox()
 combo.addItems(withObjectValues:["자동","라이트 모드","다크 모드"])
 combo.selectItem(at:0);combo.stringValue="자동";combo.isEnabled=ok
 place(combo,"combo",x,485,213)

 // Glass.Stepper combines an editable number with the system stepper.
 let number=NSTextField(string:"12")
 number.bezelStyle = .roundedBezel;number.isEnabled=ok
 let step=NSStepper();step.integerValue=12;step.isEnabled=ok
 let fields=NSView()
 let stepSize=step.fittingSize
 let fieldHeight=number.fittingSize.height
 let pairHeight=max(fieldHeight,stepSize.height)
 number.frame=NSRect(x:0,y:(pairHeight-fieldHeight)/2,width:118-5-stepSize.width,height:fieldHeight)
 step.frame=NSRect(x:118-stepSize.width,y:(pairHeight-stepSize.height)/2,width:stepSize.width,height:stepSize.height)
 fields.addSubview(number);fields.addSubview(step)
 place(fields,"stepper",x+225,485,118,pairHeight)

 let progress=NSProgressIndicator()
 progress.style = .bar;progress.isIndeterminate=false
 progress.minValue=0;progress.maxValue=100;progress.doubleValue=ok ? 43 : 72
 place(progress,"progress",x,524,343)
}
func describe(_ name:String){
 win.makeFirstResponder(nil)
 content.needsDisplay=true
 content.layoutSubtreeIfNeeded(); win.displayIfNeeded()
 let a=win.effectiveAppearance
 a.performAsCurrentDrawingAppearance {
  print(["window",name,String(app.isActive),String(win.isKeyWindow),a.name.rawValue,"scale",String(describing:win.backingScaleFactor)].joined(separator:"\t"))
  let colors:[(String,NSColor)] = [("window",.windowBackgroundColor),("control",.controlColor),("accent",.controlAccentColor),("text",.labelColor),("secondary",.secondaryLabelColor),("disabled",.disabledControlTextColor),("separator",.separatorColor),("selected",.selectedContentBackgroundColor),("selectedText",.selectedControlTextColor),("underPage",.underPageBackgroundColor)]
  for (n,c) in colors { print("color\t\(name)\t\(n)\t\(rgb(c))") }
  for (n,v) in fixture { let f=v.frame; let h=v.alignmentRectInsets;let type=(v as? NSControl)?.font
   print("view\t\(name)\t\(n)\t\(f.minX),\(height-f.maxY),\(f.width),\(f.height)\t\(h.top),\(h.left),\(h.bottom),\(h.right)\t\(type?.fontName ?? "-")\t\(type?.pointSize ?? 0)")
  }
 }
}
app.finishLaunching()
win.center()
win.appearance=NSAppearance(named:.aqua)
if inactive {
 win.orderFrontRegardless()
 if app.isActive { app.deactivate() }
} else {
 win.makeKeyAndOrderFront(nil)
 app.activate()
 DispatchQueue.main.asyncAfter(deadline:.now()+0.2){
  if !app.isActive { app.activate(); win.makeKeyAndOrderFront(nil) }
 }
}
// cacheDisplay(in:to:) drops composited materials and shadows. Restrict
// ScreenCaptureKit to the AppKit reference window owned by this process.
@MainActor func captureOwnWindow(_ name:String) async throws {
 let content = try await SCShareableContent.currentProcess
 guard let own = content.windows.first(where: {$0.windowID == CGWindowID(win.windowNumber)}) else {
  throw NSError(domain:"Self window missing", code:1)
 }
 let filter = SCContentFilter(desktopIndependentWindow:own)
 let cfg = SCStreamConfiguration()
 let scale = win.backingScaleFactor
 cfg.width = Int(win.frame.width * scale)
 cfg.height = Int(win.frame.height * scale)
 cfg.colorSpaceName = CGColorSpace.sRGB
 cfg.showsCursor = false
 cfg.ignoreShadowsSingleWindow = true
 let capture = try await SCScreenshotManager.captureImage(contentFilter:filter, configuration:cfg)
 let box=CGRect(x:0,y:CGFloat(capture.height) - height * scale,width:width * scale,height:height * scale)
 guard capture.width == cfg.width, capture.height == cfg.height, let area=capture.cropping(to:box), let png=NSBitmapImageRep(cgImage:area).representation(using:.png,properties:[:]) else {
  throw NSError(domain:"Self window crop",code:2)
 }
 try png.write(to:URL(fileURLWithPath:"appkit-\(name).png"),options:.withoutOverwriting)
}
// Measure a real first responder. The ink extends beyond the field and
// cannot be captured by asking the field's cell to draw in isolation.
@MainActor func captureFocus() async throws {
 func fail(_ message:String) -> Never {
  FileHandle.standardError.write(Data("AppKit focus capture failed: \(message)\n".utf8))
  exit(1)
 }
 guard win.isKeyWindow && app.isActive else { fail("The reference window is inactive. Check for a pending system dialog.") }
 win.makeFirstResponder(nil)
 for view in content.subviews { view.removeFromSuperview() }
 let input=NSTextField(string:"Duxel")
 input.isBezeled=true
 input.bezelStyle = .roundedBezel
 place(input,"focus",24,314,260)
 guard input.frame.height == 24 else { fail("Expected a 24 pt input, got \(input.frame.height).") }
 for scheme in ["dark","light"] {
  input.stringValue = "Duxel"
  win.appearance=NSAppearance(named:scheme=="dark" ? .darkAqua : .aqua)
  win.displayIfNeeded()
  for state in ["idle","focus","type","blur"] {
   let selected = state=="focus" || state=="type"
   if state=="type" {
    // Use the field editor so replacing the selection keeps keyboard focus.
    guard let editor=input.currentEditor() as? NSTextView else { fail("Missing field editor for \(scheme).") }
    editor.selectAll(nil)
    editor.insertText("서울", replacementRange:editor.selectedRange())
    guard editor.string == "서울" else { fail("Replacing the selection failed for \(scheme).") }
   } else {
    guard win.makeFirstResponder(selected ? input : nil) else { fail("Cannot change focus for \(scheme) \(state).") }
   }
   if state=="focus" {
    guard let editor=input.currentEditor() else { fail("Missing insertion point for \(scheme).") }
    editor.selectedRange=NSRange(location:input.stringValue.utf16.count,length:0)
   }
   try await Task.sleep(nanoseconds:650000000)
   guard app.isActive && win.isKeyWindow && (input.currentEditor() != nil) == selected else {
    fail("Unexpected window or field focus for \(scheme) \(state).")
   }
   if state=="blur" && input.stringValue != "서울" { fail("Lost the edit on blur for \(scheme).") }
   try await captureOwnWindow("\(scheme)-\(state)")
  }
 }
}
DispatchQueue.main.asyncAfter(deadline:.now()+1.5){
 Task { @MainActor in
  do {
   if focusTest {
    try await captureFocus()
   } else {
    describe("light")
    try await captureOwnWindow("light")
    win.appearance=NSAppearance(named:.darkAqua)
    try await Task.sleep(nanoseconds:750000000)
    describe("dark")
    try await captureOwnWindow("dark")
   }
  } catch {
   FileHandle.standardError.write(Data("AppKit reference capture failed: \(error)\n".utf8))
   exit(1)
  }
  app.terminate(nil)
 }
}
DispatchQueue.main.asyncAfter(deadline:.now()+15){exit(2)}
app.run()
