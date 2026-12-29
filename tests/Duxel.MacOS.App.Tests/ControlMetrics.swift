// On macOS 27, run this with the same SDK as the Gallery and SampleControls.swift.
// Each row reports intrinsic dimensions in points, before a user scales the text.
import AppKit

let app = NSApplication.shared
let host = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 640, height: 400),
                    styleMask: [.titled], backing: .buffered, defer: false)

func measure(_ size: NSControl.ControlSize, as label: String) {
    let button = NSButton(title: "계속", target: nil, action: nil)
    button.bezelStyle = .push
    let glass = NSButton(title: "계속", target: nil, action: nil)
    glass.bezelStyle = .glass
    let field = NSTextField(string: "계속")
    field.isBezeled = true
    field.bezelStyle = .roundedBezel
    let menu = NSPopUpButton()
    menu.addItem(withTitle: "계속")
    let tabs = NSSegmentedControl(labels: ["이전", "다음"], trackingMode: .selectOne, target: nil, action: nil)
    let slider = NSSlider(value: 0.4, minValue: 0, maxValue: 1, target: nil, action: nil)
    let controls: [(String, NSControl)] = [
        ("push", button), ("glass", glass),
        ("checkbox", NSButton(checkboxWithTitle: "", target: nil, action: nil)),
        ("radio", NSButton(radioButtonWithTitle: "", target: nil, action: nil)),
        ("switch", NSSwitch()), ("edit", field), ("search", NSSearchField()),
        ("popup", menu), ("segments", tabs), ("slider", slider),
        ("stepper", NSStepper()), ("combo", NSComboBox())
    ]
    for (name, control) in controls {
        control.controlSize = size
        host.contentView!.addSubview(control)
        control.sizeToFit()
        let extent = control.fittingSize
        print("\(label)\t\(name)\t\(extent.width)\t\(extent.height)\t\(NSFont.systemFontSize(for: size))")
        control.removeFromSuperview()
    }
}

print("size\tcontrol\twidth_pt\theight_pt\tsystem_font_pt")
measure(.mini, as: "mini")
measure(.small, as: "small")
measure(.regular, as: "regular")
measure(.large, as: "large")
measure(.extraLarge, as: "extraLarge")
