import AppKit
import CoreGraphics
import Foundation

final class SnowflakeSprite {
    let size: Int
    var pixels: [UInt32] // Premultiplied BGRA (0xAARRGGBB little-endian)

    init(size: Int) {
        self.size = size
        self.pixels = [UInt32](repeating: 0, count: size * size)
    }
}

final class SpriteCache {
    static let shared = SpriteCache()

    private let lock = NSLock()
    private var builtScale: Double = -1
    private var builtRotFrames: Int = -1

    private var radialSprites: [SnowflakeSprite] = []
    private var crystalSprites: [SnowflakeSprite] = []

    var crystalFrames: Int {
        lock.lock()
        defer { lock.unlock() }
        return crystalSprites.count
    }

    private init() {
        ensureBuilt(sizeScale: 1.0, memoryBudgetMb: 128)
    }

    func ensureBuilt(sizeScale: Double, memoryBudgetMb: Int) {
        let rotFrames = memoryBudgetMb >= 512 ? 60 : (memoryBudgetMb >= 256 ? 36 : (memoryBudgetMb >= 128 ? 18 : 6))
        lock.lock()
        defer { lock.unlock() }

        if abs(builtScale - sizeScale) < 0.01 && builtRotFrames == rotFrames {
            return
        }

        let s = sizeScale
        var rad: [SnowflakeSprite] = []
        rad.reserveCapacity(12)

        // 0..3: delicate far flakes
        rad.append(makeRadialSprite(size: scaleSize(4, s, min: 3), radius: 1.15 * s))
        rad.append(makeRadialSprite(size: scaleSize(5, s, min: 3), radius: 1.45 * s))
        rad.append(makeRadialSprite(size: scaleSize(5, s, min: 3), radius: 1.75 * s))
        rad.append(makeRadialSprite(size: scaleSize(6, s, min: 4), radius: 2.05 * s))

        // 4..7: medium clean flakes
        rad.append(makeRadialSprite(size: scaleSize(6, s, min: 4), radius: 2.25 * s))
        rad.append(makeRadialSprite(size: scaleSize(7, s, min: 4), radius: 2.55 * s))
        rad.append(makeRadialSprite(size: scaleSize(7, s, min: 5), radius: 2.85 * s))
        rad.append(makeRadialSprite(size: scaleSize(8, s, min: 5), radius: 3.15 * s))

        // 8..11: crisp foreground flakes
        rad.append(makeRadialSprite(size: scaleSize(8, s, min: 5), radius: 3.4 * s))
        rad.append(makeRadialSprite(size: scaleSize(9, s, min: 6), radius: 3.7 * s))
        rad.append(makeRadialSprite(size: scaleSize(10, s, min: 6), radius: 4.1 * s))
        rad.append(makeRadialSprite(size: scaleSize(11, s, min: 7), radius: 4.5 * s))

        var starSize = scaleSize(14, s, min: 9)
        if (starSize & 1) == 0 { starSize += 1 }
        let starRad = 5.6 * s
        var crys: [SnowflakeSprite] = []
        crys.reserveCapacity(rotFrames)
        for r in 0..<rotFrames {
            let angle = Double(r) * (.pi / 3.0) / Double(rotFrames)
            crys.append(makeDendriticCrystalSprite(size: starSize, radius: starRad, angleOffset: angle, sizeScale: s))
        }

        radialSprites = rad
        crystalSprites = crys
        builtScale = sizeScale
        builtRotFrames = rotFrames
    }

    func radial(at index: Int) -> SnowflakeSprite {
        lock.lock()
        defer { lock.unlock() }
        let clamped = max(0, min(radialSprites.count - 1, index))
        return radialSprites[clamped]
    }

    func crystal(for angleRad: Double) -> SnowflakeSprite {
        lock.lock()
        defer { lock.unlock() }
        let n = crystalSprites.count
        guard n > 0 else { return radialSprites[radialSprites.count - 1] }
        let period = Double.pi / 3.0
        var norm = angleRad.truncatingRemainder(dividingBy: period)
        if norm < 0 { norm += period }
        let idx = Int(norm / period * Double(n)) % n
        return crystalSprites[idx]
    }

    private func scaleSize(_ base: Int, _ scale: Double, min minSize: Int) -> Int {
        var val = Int(ceil(Double(base) * scale)) + 1
        if val < minSize { val = minSize }
        if val > 48 { val = 48 }
        return val
    }

    private func makeRadialSprite(size: Int, radius: Double) -> SnowflakeSprite {
        let rMax = max(0.8, radius)
        let sp = SnowflakeSprite(size: size)
        let cx = Double(size - 1) * 0.5
        let cy = Double(size - 1) * 0.5

        for y in 0..<size {
            for x in 0..<size {
                let dx = Double(x) - cx
                let dy = Double(y) - cy
                let dist = sqrt(dx * dx + dy * dy)
                if dist >= rMax { continue }

                let t = dist / rMax
                let alphaF: Double = t <= 0.35
                    ? 255.0
                    : 255.0 * pow(cos(((t - 0.35) / 0.65) * (Double.pi * 0.5)), 1.65)
                sp.pixels[y * size + x] = premultiply(a: alphaF, r: 255, g: 255, b: 255)
            }
        }
        return sp
    }

    private func makeDendriticCrystalSprite(size: Int, radius: Double, angleOffset: Double, sizeScale: Double) -> SnowflakeSprite {
        let sp = SnowflakeSprite(size: size)
        let ss = size * 2 // 2x supersampling
        let cx = CGFloat(ss) * 0.5
        let cy = CGFloat(ss) * 0.5
        let r = CGFloat(radius * 2.0)

        let colorSpace = CGColorSpaceCreateDeviceRGB()
        let bitmapInfo = CGBitmapInfo.byteOrder32Little.rawValue | CGImageAlphaInfo.premultipliedFirst.rawValue

        guard let hiCtx = CGContext(
            data: nil,
            width: ss,
            height: ss,
            bitsPerComponent: 8,
            bytesPerRow: ss * 4,
            space: colorSpace,
            bitmapInfo: bitmapInfo) else {
            return makeRadialSprite(size: size, radius: radius)
        }

        hiCtx.setAllowsAntialiasing(true)
        hiCtx.setShouldAntialias(true)
        hiCtx.setLineCap(.round)

        let mainW = CGFloat(max(1.8, 2.0 * sizeScale))
        let twigW = CGFloat(max(1.3, 1.45 * sizeScale))

        let glowColor = srgbCG(200.0 / 255.0, 226.0 / 255.0, 252.0 / 255.0, 65.0 / 255.0)
        let mainColor = srgbCG(1, 1, 1, 248.0 / 255.0)
        let twigColor = srgbCG(248.0 / 255.0, 252.0 / 255.0, 1, 238.0 / 255.0)

        for k in 0..<6 {
            let ang = angleOffset + Double(k) * Double.pi / 3.0
            let dx = CGFloat(cos(ang))
            let dy = CGFloat(sin(ang))
            let tip = CGPoint(x: cx + dx * r, y: cy + dy * r)

            hiCtx.setStrokeColor(glowColor)
            hiCtx.setLineWidth(mainW + 1.4)
            hiCtx.move(to: CGPoint(x: cx, y: cy))
            hiCtx.addLine(to: tip)
            hiCtx.strokePath()

            hiCtx.setStrokeColor(mainColor)
            hiCtx.setLineWidth(mainW)
            hiCtx.move(to: CGPoint(x: cx, y: cy))
            hiCtx.addLine(to: tip)
            hiCtx.strokePath()

            let bx1 = cx + dx * (r * 0.62)
            let by1 = cy + dy * (r * 0.62)
            let bLen1 = r * 0.30

            let bx2 = cx + dx * (r * 0.36)
            let by2 = cy + dy * (r * 0.36)
            let bLen2 = r * 0.20

            hiCtx.setStrokeColor(twigColor)
            hiCtx.setLineWidth(twigW)
            for s in [-1.0, 1.0] {
                let bAng = ang + s * 0.62
                let bdx = CGFloat(cos(bAng))
                let bdy = CGFloat(sin(bAng))
                hiCtx.move(to: CGPoint(x: bx1, y: by1))
                hiCtx.addLine(to: CGPoint(x: bx1 + bdx * bLen1, y: by1 + bdy * bLen1))
                if r >= 9.0 {
                    hiCtx.move(to: CGPoint(x: bx2, y: by2))
                    hiCtx.addLine(to: CGPoint(x: bx2 + bdx * bLen2, y: by2 + bdy * bLen2))
                }
                hiCtx.strokePath()
            }
        }

        let cr = max(1.8, r * 0.16)
        hiCtx.setFillColor(srgbCG(1, 1, 1, 245.0 / 255.0))
        hiCtx.fillEllipse(in: CGRect(x: cx - cr, y: cy - cr, width: cr * 2, height: cr * 2))

        guard let hiImg = hiCtx.makeImage() else {
            return makeRadialSprite(size: size, radius: radius)
        }

        sp.pixels.withUnsafeMutableBytes { rawBuf in
            guard let ptr = rawBuf.baseAddress,
                  let dstCtx = CGContext(
                    data: ptr,
                    width: size,
                    height: size,
                    bitsPerComponent: 8,
                    bytesPerRow: size * 4,
                    space: colorSpace,
                    bitmapInfo: bitmapInfo) else {
                return
            }
            dstCtx.interpolationQuality = .high
            dstCtx.draw(hiImg, in: CGRect(x: 0, y: 0, width: size, height: size))
        }

        return sp
    }

    private func premultiply(a: Double, r: Double, g: Double, b: Double) -> UInt32 {
        let ia = min(255, max(0, Int(a + 0.5)))
        if ia == 0 { return 0 }
        let ir = min(ia, max(0, Int(r * Double(ia) / 255.0 + 0.5)))
        let ig = min(ia, max(0, Int(g * Double(ia) / 255.0 + 0.5)))
        let ib = min(ia, max(0, Int(b * Double(ia) / 255.0 + 0.5)))
        return (UInt32(ia) << 24) | (UInt32(ir) << 16) | (UInt32(ig) << 8) | UInt32(ib)
    }
}
