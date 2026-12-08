import AppKit

// Draws the app icon (1024x1024 PNG): a rounded square with a blue gradient,
// a white external drive and a circular "backup" arrow around it.
let size: CGFloat = 1024
let outputPath = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "icon_1024.png"

let image = NSImage(size: NSSize(width: size, height: size))
image.lockFocus()

let margin: CGFloat = 100
let tile = NSRect(x: margin, y: margin, width: size - margin * 2, height: size - margin * 2)
let tilePath = NSBezierPath(roundedRect: tile, xRadius: 185, yRadius: 185)

NSGraphicsContext.current?.saveGraphicsState()
let shadow = NSShadow()
shadow.shadowColor = NSColor(white: 0, alpha: 0.35)
shadow.shadowBlurRadius = 28
shadow.shadowOffset = NSSize(width: 0, height: -12)
shadow.set()
NSColor.black.setFill()
tilePath.fill()
NSGraphicsContext.current?.restoreGraphicsState()

let gradient = NSGradient(starting: NSColor(calibratedRed: 0.20, green: 0.78, blue: 0.85, alpha: 1),
                          ending: NSColor(calibratedRed: 0.10, green: 0.32, blue: 0.85, alpha: 1))!
gradient.draw(in: tilePath, angle: -90)

let center = NSPoint(x: size / 2, y: size / 2)
NSColor.white.setStroke()
NSColor.white.setFill()

// Circular arrow: ~300 degree arc with an arrow head at the end.
let radius: CGFloat = 290
let arc = NSBezierPath()
arc.lineWidth = 52
arc.lineCapStyle = .round
let startAngle: CGFloat = 60
let endAngle: CGFloat = 360 - 40
arc.appendArc(withCenter: center, radius: radius, startAngle: startAngle, endAngle: endAngle, clockwise: false)
arc.stroke()

let endRad = endAngle * .pi / 180
let tip = NSPoint(x: center.x + radius * cos(endRad), y: center.y + radius * sin(endRad))
let tangent = CGPoint(x: -sin(endRad), y: cos(endRad))
let normal = CGPoint(x: cos(endRad), y: sin(endRad))
let head = NSBezierPath()
let headLength: CGFloat = 120
let headWidth: CGFloat = 105
head.move(to: NSPoint(x: tip.x + tangent.x * headLength, y: tip.y + tangent.y * headLength))
head.line(to: NSPoint(x: tip.x + normal.x * headWidth, y: tip.y + normal.y * headWidth))
head.line(to: NSPoint(x: tip.x - normal.x * headWidth, y: tip.y - normal.y * headWidth))
head.close()
head.fill()

// External drive in the middle.
let driveRect = NSRect(x: center.x - 150, y: center.y - 85, width: 300, height: 170)
let drive = NSBezierPath(roundedRect: driveRect, xRadius: 36, yRadius: 36)
NSColor.white.setFill()
drive.fill()

NSColor(calibratedRed: 0.10, green: 0.32, blue: 0.85, alpha: 1).setFill()
let slot = NSBezierPath(roundedRect: NSRect(x: driveRect.minX + 36, y: driveRect.minY + 38, width: 130, height: 22), xRadius: 11, yRadius: 11)
slot.fill()
let led = NSBezierPath(ovalIn: NSRect(x: driveRect.maxX - 72, y: driveRect.minY + 36, width: 26, height: 26))
led.fill()

image.unlockFocus()

guard let tiff = image.tiffRepresentation,
      let rep = NSBitmapImageRep(data: tiff),
      let png = rep.representation(using: .png, properties: [:]) else {
    fatalError("Could not render icon")
}
try png.write(to: URL(fileURLWithPath: outputPath))
