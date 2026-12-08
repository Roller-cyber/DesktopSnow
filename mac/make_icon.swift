import AppKit
import CoreGraphics
import Foundation

guard CommandLine.arguments.count >= 2 else {
    fputs("Usage: make_icon <output.iconset>\n", stderr)
    exit(1)
}

let outDir = URL(fileURLWithPath: CommandLine.arguments[1])
try FileManager.default.createDirectory(at: outDir, withIntermediateDirectories: true)

func renderIcon(px: Int, fileName: String) throws {
    let s = CGFloat(px)
    let cs = CGColorSpaceCreateDeviceRGB()
    let info = CGBitmapInfo.byteOrder32Little.rawValue | CGImageAlphaInfo.premultipliedFirst.rawValue
    guard let ctx = CGContext(data: nil, width: px, height: px, bitsPerComponent: 8, bytesPerRow: px * 4, space: cs, bitmapInfo: info) else {
        throw NSError(domain: "Icon", code: 1)
    }

    ctx.setAllowsAntialiasing(true)
    ctx.setShouldAntialias(true)

    let pad = max(1.0, s * 0.05)
    let d = s - pad * 2
    let rect = CGRect(x: pad, y: pad, width: d, height: d)
    let corner = d * 0.22

    let bgPath = CGPath(roundedRect: rect, cornerWidth: corner, cornerHeight: corner, transform: nil)
    ctx.saveGState()
    ctx.addPath(bgPath)
    ctx.clip()

    let colors = [
        NSColor(srgbRed: 18 / 255, green: 40 / 255, blue: 74 / 255, alpha: 1).cgColor,
        NSColor(srgbRed: 38 / 255, green: 88 / 255, blue: 152 / 255, alpha: 1).cgColor
    ] as CFArray
    if let grad = CGGradient(colorsSpace: cs, colors: colors, locations: [0, 1]) {
        ctx.drawLinearGradient(grad, start: CGPoint(x: 0, y: pad), end: CGPoint(x: 0, y: s - pad), options: [])
    }
    ctx.restoreGState()

    ctx.setStrokeColor(NSColor(srgbRed: 175 / 255, green: 220 / 255, blue: 1, alpha: 0.72).cgColor)
    ctx.setLineWidth(max(1, s * 0.025))
    ctx.addPath(bgPath)
    ctx.strokePath()

    let cx = s * 0.5
    let cy = s * 0.5
    let armLen = s * 0.34

    ctx.setLineCap(.round)
    for k in 0..<6 {
        let ang = Double(k) * .pi / 3.0
        let dx = CGFloat(cos(ang))
        let dy = CGFloat(sin(ang))

        ctx.setStrokeColor(NSColor.white.cgColor)
        ctx.setLineWidth(max(1.2, s * 0.068))
        ctx.move(to: CGPoint(x: cx, y: cy))
        ctx.addLine(to: CGPoint(x: cx + dx * armLen, y: cy + dy * armLen))
        ctx.strokePath()

        let bx = cx + dx * (armLen * 0.60)
        let by = cy + dy * (armLen * 0.60)
        let bLen = armLen * 0.34
        ctx.setStrokeColor(NSColor(srgbRed: 215 / 255, green: 240 / 255, blue: 1, alpha: 0.94).cgColor)
        ctx.setLineWidth(max(1.0, s * 0.048))
        for delta in [-0.6, 0.6] {
            ctx.move(to: CGPoint(x: bx, y: by))
            ctx.addLine(to: CGPoint(x: bx + CGFloat(cos(ang + delta)) * bLen,
                                    y: by + CGFloat(sin(ang + delta)) * bLen))
            ctx.strokePath()
        }
    }

    guard let cgImg = ctx.makeImage() else { return }
    let rep = NSBitmapImageRep(cgImage: cgImg)
    guard let png = rep.representation(using: .png, properties: [:]) else { return }
    try png.write(to: outDir.appendingPathComponent(fileName))
}

let specs: [(Int, String)] = [
    (16, "icon_16x16.png"),
    (32, "icon_16x16@2x.png"),
    (32, "icon_32x32.png"),
    (64, "icon_32x32@2x.png"),
    (128, "icon_128x128.png"),
    (256, "icon_128x128@2x.png"),
    (256, "icon_256x256.png"),
    (512, "icon_256x256@2x.png"),
    (512, "icon_512x512.png"),
    (1024, "icon_512x512@2x.png")
]

for (px, name) in specs {
    try renderIcon(px: px, fileName: name)
}
