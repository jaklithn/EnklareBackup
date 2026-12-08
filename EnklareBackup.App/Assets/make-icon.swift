import AppKit

// Only needed when the icon design changes; the build uses the checked-in AppIcon.png/.icns.
// Regenerate with:
//   swift make-icon.swift AppIcon.png
//   mkdir AppIcon.iconset && for s in 16 32 128 256 512; do
//     sips -z $s $s AppIcon.png --out AppIcon.iconset/icon_${s}x${s}.png
//     sips -z $((s*2)) $((s*2)) AppIcon.png --out AppIcon.iconset/icon_${s}x${s}@2x.png
//   done && iconutil -c icns AppIcon.iconset && rm -r AppIcon.iconset
//
// Draws the app icon (1024x1024 PNG): a green rounded square with a white archive box.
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

let gradient = NSGradient(starting: NSColor(calibratedRed: 0.09, green: 0.63, blue: 0.48, alpha: 1),
                          ending: NSColor(calibratedRed: 0.05, green: 0.49, blue: 0.37, alpha: 1))!
gradient.draw(in: tilePath, angle: -90)

// White archive box, same glyph (24x24 grid) as the logo in the app header.
let center = NSPoint(x: size / 2, y: size / 2)
let unit: CGFloat = 24
func point(_ x: CGFloat, _ y: CGFloat) -> NSPoint {
    return NSPoint(x: center.x + (x - 12) * unit, y: center.y - (y - 12) * unit)
}

NSColor.white.setStroke()
let glyph = NSBezierPath()
glyph.lineWidth = 2 * unit
glyph.lineCapStyle = .round
glyph.lineJoinStyle = .round

glyph.move(to: point(21, 8))
glyph.line(to: point(21, 21))
glyph.line(to: point(3, 21))
glyph.line(to: point(3, 8))

glyph.move(to: point(1, 3))
glyph.line(to: point(23, 3))
glyph.line(to: point(23, 8))
glyph.line(to: point(1, 8))
glyph.close()

glyph.move(to: point(10, 12))
glyph.line(to: point(14, 12))
glyph.stroke()

image.unlockFocus()

guard let tiff = image.tiffRepresentation,
      let rep = NSBitmapImageRep(data: tiff),
      let png = rep.representation(using: .png, properties: [:]) else {
    fatalError("Could not render icon")
}
try png.write(to: URL(fileURLWithPath: outputPath))
