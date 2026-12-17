import AppKit

// Draw the same yellow smile at each size for Finder and the title bar.
let folder = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
for size in [16, 32, 128, 256, 512] {
    for scale in 1...2 {
        let pixels = size * scale
        let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: pixels, pixelsHigh: pixels,
                                   bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                                   colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        NSGraphicsContext.saveGraphicsState()
        let context = NSGraphicsContext(bitmapImageRep: rep)!
        NSGraphicsContext.current = context
        let factor = CGFloat(pixels) / 100
        context.cgContext.scaleBy(x: factor, y: factor)
        let face = NSBezierPath(ovalIn: NSRect(x: 7, y: 7, width: 86, height: 86))
        NSGradient(starting: NSColor(red: 1, green: 0.66, blue: 0.02, alpha: 1),
                   ending: NSColor(red: 1, green: 1, blue: 0.62, alpha: 1))!.draw(in: face, angle: 90)
        NSColor(red: 0.73, green: 0.38, blue: 0.01, alpha: 1).setStroke()
        face.lineWidth = 3
        face.stroke()
        NSColor(red: 0.25, green: 0.13, blue: 0.025, alpha: 1).set()
        for x in [31, 59] {
            NSBezierPath(ovalIn: NSRect(x: x, y: 51, width: 10, height: 16)).fill()
        }
        let mouth = NSBezierPath()
        mouth.move(to: NSPoint(x: 26, y: 42))
        mouth.curve(to: NSPoint(x: 74, y: 42), controlPoint1: NSPoint(x: 35, y: 18),
                    controlPoint2: NSPoint(x: 65, y: 18))
        mouth.lineWidth = 7
        mouth.lineCapStyle = .round
        mouth.stroke()
        NSGraphicsContext.restoreGraphicsState()
        let suffix = scale == 2 ? "@2x" : ""
        let path = folder.appendingPathComponent("icon_\(size)x\(size)\(suffix).png")
        try rep.representation(using: .png, properties: [:])!.write(to: path)
    }
}
