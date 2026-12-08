import Foundation

struct GarlandLayout {
    let monitorWidth: Int
    let monitorHeight: Int
    let referenceWidth: Int
    let referenceHeight: Int
    let scale: Double
    let bandHeight: Int
    let bulbX: [Double]
    let bulbY: [Double]
}

private struct GarlandCordPixel {
    let offset: Int
    let color: UInt32
}

private struct CachedMonitorCord {
    let layout: GarlandLayout
    let cordPixels: [GarlandCordPixel]
}

private struct GarlandSpriteSet {
    let haloSize: Int
    let bulbSize: Int
    let haloSprites: [[UInt32]]
    let bulbSprites: [[UInt32]]
}

final class GarlandRenderer {
    static let shared = GarlandRenderer()

    private let lock = NSLock()
    private var cordCache: [Int: CachedMonitorCord] = [:]
    private var cachedSprites: GarlandSpriteSet?
    private var cachedColorMode = -1
    private var cachedCustomHex = 0
    private var cachedScale: Double = -1

    private static let palettes: [[UInt32]] = [
        [0xFFFF3B30, 0xFFFFB820, 0xFF28D458, 0xFF3A8EFF],
        [0xFFFFD27A, 0xFFFFE5AD, 0xFFFFC058, 0xFFFFEEB8],
        [0xFF72D2FF, 0xFFFFFFFF, 0xFF56A4FF, 0xFFB8EAFF],
        [0xFFFF46B8, 0xFF36ECFF, 0xFF9EFF3C, 0xFFFFD23C]
    ]

    private init() {}

    static func computeLayout(
        monitorWidthPx: Int,
        monitorHeightPx: Int,
        backingScale: Double,
        autoResolution: Bool,
        targetWidth: Int,
        targetHeight: Int
    ) -> GarlandLayout {
        let mw = max(320, monitorWidthPx)
        let mh = max(240, monitorHeightPx)
        let bs = max(1.0, backingScale)

        let physW = Int((Double(mw) * bs).rounded())
        let physH = Int((Double(mh) * bs).rounded())
        let refW = autoResolution ? physW : clampInt(targetWidth, 640, 7680)
        let refH = autoResolution ? physH : clampInt(targetHeight, 480, 4320)

        let scale: Double
        if autoResolution {
            let baseline = bs >= 1.5 ? 1500.0 : 1920.0
            scale = clampD(Double(mw) / baseline, 0.72, 2.25)
        } else {
            let virtualCanvasW = Double(refW) / bs
            let wScale = Double(mw) / max(1.0, virtualCanvasW)
            let aspect = (Double(refH) / Double(refW)) / 0.5625
            let hFactor = clampD(sqrt(max(0.25, aspect)), 0.80, 1.25)
            scale = clampD(wScale * hFactor, 0.45, 2.50)
        }

        let spacing = clampD(72.0 * scale, 26.0, 185.0)
        let archCount = max(2, min(24, Int((Double(mw) / (spacing * 4.0)).rounded())))
        let bulbCount = archCount * 4
        let stepX = Double(mw) / Double(bulbCount)

        let archWidth = stepX * 4.0
        let maxSag = clampD(14.0 * scale, 6.0, 34.0)
        let socketDrop = clampD(10.5 * scale, 5.0, 24.0)
        let haloPad = Int(ceil(27.0 * scale))
        let bandH = min(mh, max(28, Int(ceil(2.0 * scale + maxSag + socketDrop + Double(haloPad) + 4.0))))

        var bx: [Double] = []
        var by: [Double] = []
        bx.reserveCapacity(bulbCount)
        by.reserveCapacity(bulbCount)

        for i in 0..<bulbCount {
            let x = (Double(i) + 0.5) * stepX
            let u = x.truncatingRemainder(dividingBy: archWidth) / archWidth
            let wireY = 2.0 * scale + maxSag * sin(u * .pi)
            bx.append(x)
            by.append(wireY + socketDrop)
        }

        return GarlandLayout(
            monitorWidth: mw,
            monitorHeight: mh,
            referenceWidth: refW,
            referenceHeight: refH,
            scale: scale,
            bandHeight: bandH,
            bulbX: bx,
            bulbY: by
        )
    }

    func renderMonitorGarland(
        monitorIndex: Int,
        pixels: UnsafeMutablePointer<UInt32>,
        widthPx: Int,
        heightPx: Int,
        backingScale: Double,
        settings: SnowSettings,
        animTime: Double,
        pushDirtyRect: (Int, Int, Int, Int) -> Void
    ) {
        guard settings.garlandEnabled, widthPx > 0, heightPx > 0 else { return }

        let cached = getOrBuildCord(
            monitorIndex: monitorIndex,
            widthPx: widthPx,
            heightPx: heightPx,
            backingScale: backingScale,
            settings: settings
        )
        let layout = cached.layout
        let bandH = min(heightPx, layout.bandHeight)
        if bandH <= 0 { return }

        pushDirtyRect(0, 0, widthPx, bandH)

        for p in cached.cordPixels {
            pixels[p.offset] = p.color
        }

        let sprites = getOrBuildSprites(
            colorMode: settings.garlandColorMode,
            customHex: settings.garlandCustomColorHex,
            scale: layout.scale
        )
        let masterBright = GarlandRenderer.clampD(settings.garlandBrightness / 100.0, 0.30, 1.0)
        let effect = settings.garlandEffectMode
        let count = layout.bulbX.count
        let haloHalf = sprites.haloSize >> 1
        let bulbHalf = sprites.bulbSize >> 1

        for i in 0..<count {
            let level = GarlandRenderer.computeBulbBrightness(index: i, effectMode: effect, t: animTime)
            let glowStrength = level * masterBright
            let palIdx = i & 3

            let cx = Int(layout.bulbX[i].rounded())
            let cy = Int(layout.bulbY[i].rounded())

            let haloAlpha = Int((glowStrength * 178.0).rounded())
            if haloAlpha > 3 {
                blitSprite(
                    dst: pixels,
                    bufW: widthPx,
                    bufH: heightPx,
                    x0: cx - haloHalf,
                    y0: cy - haloHalf,
                    sz: sprites.haloSize,
                    src: sprites.haloSprites[palIdx],
                    alpha: UInt8(min(255, haloAlpha))
                )
            }

            let bulbVis = (0.28 + 0.72 * level) * (0.45 + 0.55 * masterBright)
            let bulbAlpha = max(40, min(255, Int((bulbVis * 255.0).rounded())))
            blitSprite(
                dst: pixels,
                bufW: widthPx,
                bufH: heightPx,
                x0: cx - bulbHalf,
                y0: cy - bulbHalf,
                sz: sprites.bulbSize,
                src: sprites.bulbSprites[palIdx],
                alpha: UInt8(bulbAlpha)
            )
        }
    }

    static func computeBulbBrightness(index: Int, effectMode: Int, t: Double) -> Double {
        switch effectMode {
        case 0:
            return 0.90 + 0.10 * sin(t * 1.3 + Double(index) * 0.75)
        case 1:
            let phase = (index & 1) == 0 ? 0.0 : .pi
            let s = 0.5 + 0.5 * sin(t * 2.2 + phase + Double(index % 3) * 0.35)
            return 0.22 + 0.78 * s
        case 2:
            let span = 5.0
            let pos = (t * 5.2).truncatingRemainder(dividingBy: span)
            var dist = abs(Double(index % 5) - pos)
            if dist > span * 0.5 { dist = span - dist }
            let pulse = max(0.0, 1.0 - dist / 1.35)
            return 0.18 + 0.82 * (pulse * pulse)
        case 3:
            let s = 0.5 + 0.5 * sin(t * 2.8 - Double(index) * 0.52)
            return 0.20 + 0.80 * s * s
        default:
            let a = sin(t * 4.3 + Double(index) * 2.17)
            let b = cos(t * 2.9 + Double(index) * 5.41)
            let v = 0.5 + 0.5 * (a * b)
            return 0.16 + 0.84 * (v * v)
        }
    }

    private func getOrBuildCord(
        monitorIndex: Int,
        widthPx: Int,
        heightPx: Int,
        backingScale: Double,
        settings: SnowSettings
    ) -> CachedMonitorCord {
        let desired = GarlandRenderer.computeLayout(
            monitorWidthPx: widthPx,
            monitorHeightPx: heightPx,
            backingScale: backingScale,
            autoResolution: settings.garlandAutoResolution,
            targetWidth: settings.garlandTargetWidth,
            targetHeight: settings.garlandTargetHeight
        )

        lock.lock()
        defer { lock.unlock() }

        if let existing = cordCache[monitorIndex] {
            let l = existing.layout
            if l.monitorWidth == desired.monitorWidth &&
               l.monitorHeight == desired.monitorHeight &&
               l.referenceWidth == desired.referenceWidth &&
               l.referenceHeight == desired.referenceHeight &&
               abs(l.scale - desired.scale) < 0.005 {
                return existing
            }
        }

        let built = buildCordPixels(layout: desired)
        cordCache[monitorIndex] = built
        return built
    }

    private func buildCordPixels(layout: GarlandLayout) -> CachedMonitorCord {
        let w = layout.monitorWidth
        let h = layout.bandHeight
        let scale = layout.scale
        var scratch = [UInt32](repeating: 0, count: w * h)

        let count = layout.bulbX.count
        let stepX = Double(w) / Double(count)
        let archWidth = stepX * 4.0
        let maxSag = GarlandRenderer.clampD(14.0 * scale, 6.0, 34.0)
        let halfThick = max(0.95, 1.35 * scale)

        let samples = w * 2
        for s in 0...samples {
            var px = Double(s) * 0.5
            if px >= Double(w) { px = Double(w) - 0.01 }
            let u = px.truncatingRemainder(dividingBy: archWidth) / archWidth
            let py = 2.0 * scale + maxSag * sin(u * .pi)

            let x0 = max(0, Int(floor(px - halfThick - 1.0)))
            let x1 = min(w - 1, Int(ceil(px + halfThick + 1.0)))
            let y0 = max(0, Int(floor(py - halfThick - 1.0)))
            let y1 = min(h - 1, Int(ceil(py + halfThick + 1.0)))

            if y0 <= y1 && x0 <= x1 {
                for y in y0...y1 {
                    let dy = Double(y) - py
                    for x in x0...x1 {
                        let dx = Double(x) - px
                        let dist = sqrt(dx * dx + dy * dy)
                        let cov = GarlandRenderer.clampD(1.0 - (dist - (halfThick - 0.5)), 0.0, 1.0)
                        if cov <= 0.02 { continue }

                        let a = UInt8(cov * 235.0)
                        let r: UInt8 = dy < 0 ? 42 : 22
                        let g: UInt8 = dy < 0 ? 54 : 32
                        let b: UInt8 = dy < 0 ? 48 : 28
                        let col = GarlandRenderer.premul(a: a, r: r, g: g, b: b)
                        GarlandRenderer.blendIntoBuffer(&scratch, at: y * w + x, src: col)
                    }
                }
            }
        }

        let socketDrop = GarlandRenderer.clampD(10.5 * scale, 5.0, 24.0)
        for i in 0..<count {
            let bx = layout.bulbX[i]
            let u = bx.truncatingRemainder(dividingBy: archWidth) / archWidth
            let wireY = 2.0 * scale + maxSag * sin(u * .pi)

            let stemHalfW = max(0.8, 1.15 * scale)
            let cupTop = wireY + socketDrop - 5.2 * scale
            let cupBot = wireY + socketDrop - 1.2 * scale
            let cupHalfW = max(1.6, 2.7 * scale)

            let sx0 = max(0, Int(floor(bx - cupHalfW - 1.0)))
            let sx1 = min(w - 1, Int(ceil(bx + cupHalfW + 1.0)))
            let sy0 = max(0, Int(floor(wireY)))
            let sy1 = min(h - 1, Int(ceil(cupBot + 1.0)))

            if sy0 <= sy1 && sx0 <= sx1 {
                for y in sy0...sy1 {
                    let fy = Double(y)
                    let inCup = fy >= cupTop && fy <= cupBot
                    let hw = inCup ? cupHalfW : stemHalfW
                    for x in sx0...sx1 {
                        let dx = abs(Double(x) - bx)
                        if dx > hw + 0.8 { continue }
                        var cov = GarlandRenderer.clampD(1.0 - max(0.0, dx - (hw - 0.5)), 0.0, 1.0)
                        if fy < wireY || fy > cupBot + 0.5 { cov *= 0.5 }
                        if cov <= 0.02 { continue }

                        let rim = inCup && (fy >= cupBot - 1.4 * scale)
                        let a = UInt8(cov * 245.0)
                        let r: UInt8 = rim ? 86 : 34
                        let g: UInt8 = rim ? 96 : 46
                        let b: UInt8 = rim ? 90 : 40
                        let col = GarlandRenderer.premul(a: a, r: r, g: g, b: b)
                        GarlandRenderer.blendIntoBuffer(&scratch, at: y * w + x, src: col)
                    }
                }
            }
        }

        var sparse: [GarlandCordPixel] = []
        sparse.reserveCapacity(w * 12)
        for idx in 0..<scratch.count {
            if scratch[idx] != 0 {
                sparse.append(GarlandCordPixel(offset: idx, color: scratch[idx]))
            }
        }

        return CachedMonitorCord(layout: layout, cordPixels: sparse)
    }

    private func getOrBuildSprites(colorMode: Int, customHex: Int, scale: Double) -> GarlandSpriteSet {
        lock.lock()
        defer { lock.unlock() }

        if let s = cachedSprites,
           cachedColorMode == colorMode,
           (colorMode != 4 || cachedCustomHex == customHex),
           abs(cachedScale - scale) < 0.01 {
            return s
        }

        let colors: [UInt32]
        if colorMode >= 0 && colorMode < GarlandRenderer.palettes.count {
            colors = GarlandRenderer.palettes[colorMode]
        } else {
            let c = UInt32(customHex & 0xFFFFFF) | 0xFF000000
            colors = [c, c, c, c]
        }

        let haloSize = max(23, Int(ceil(54.0 * scale)) | 1)
        let bulbSize = max(9, Int(ceil(16.0 * scale)) | 1)

        var halos: [[UInt32]] = []
        var bulbs: [[UInt32]] = []
        for c in colors {
            halos.append(buildHaloSprite(size: haloSize, argb: c))
            bulbs.append(buildBulbSprite(size: bulbSize, scale: scale, argb: c))
        }

        let built = GarlandSpriteSet(haloSize: haloSize, bulbSize: bulbSize, haloSprites: halos, bulbSprites: bulbs)
        cachedSprites = built
        cachedColorMode = colorMode
        cachedCustomHex = customHex
        cachedScale = scale
        return built
    }

    private func buildHaloSprite(size: Int, argb: UInt32) -> [UInt32] {
        var px = [UInt32](repeating: 0, count: size * size)
        let cr = Double((argb >> 16) & 0xFF)
        let cg = Double((argb >> 8) & 0xFF)
        let cb = Double(argb & 0xFF)

        let center = Double(size - 1) * 0.5
        let maxR = Double(size) * 0.48

        for y in 0..<size {
            let dy = Double(y) - center
            for x in 0..<size {
                let dx = Double(x) - center
                let r = sqrt(dx * dx + dy * dy) / maxR
                if r >= 1.0 { continue }

                let falloff = pow(1.0 - r, 2.0)
                let a = UInt8(falloff * 242.0)
                if a == 0 { continue }

                let boost = max(0.0, 1.0 - r * 2.2)
                let rCol = UInt8(min(255, Int(cr + (255.0 - cr) * boost * 0.55)))
                let gCol = UInt8(min(255, Int(cg + (255.0 - cg) * boost * 0.55)))
                let bCol = UInt8(min(255, Int(cb + (255.0 - cb) * boost * 0.55)))
                px[y * size + x] = GarlandRenderer.premul(a: a, r: rCol, g: gCol, b: bCol)
            }
        }
        return px
    }

    private func buildBulbSprite(size: Int, scale: Double, argb: UInt32) -> [UInt32] {
        var px = [UInt32](repeating: 0, count: size * size)
        let cr = Double((argb >> 16) & 0xFF)
        let cg = Double((argb >> 8) & 0xFF)
        let cb = Double(argb & 0xFF)

        let center = Double(size - 1) * 0.5
        let rx = max(2.2, 4.4 * scale)
        let ry = max(2.8, 6.2 * scale)

        for y in 0..<size {
            let dy = (Double(y) - center) / ry
            for x in 0..<size {
                let dx = (Double(x) - center) / rx
                let widen = 1.0 + max(-0.18, dy * 0.22)
                let d = sqrt((dx / widen) * (dx / widen) + dy * dy)
                let cov = GarlandRenderer.clampD((1.04 - d) * min(rx, ry) * 0.9, 0.0, 1.0)
                if cov <= 0.02 { continue }

                let core = max(0.0, 1.0 - d * 1.45)
                let specDist = sqrt((dx + 0.34) * (dx + 0.34) + (dy + 0.32) * (dy + 0.32))
                let spec = max(0.0, 1.0 - specDist / 0.34)
                let whiteMix = GarlandRenderer.clampD(core * 0.65 + spec * 0.72, 0.0, 0.96)
                let edgeDark = d > 0.78 ? 0.85 : 1.0

                let rCol = UInt8(min(255, Int((cr + (255.0 - cr) * whiteMix) * edgeDark)))
                let gCol = UInt8(min(255, Int((cg + (255.0 - cg) * whiteMix) * edgeDark)))
                let bCol = UInt8(min(255, Int((cb + (255.0 - cb) * whiteMix) * edgeDark)))
                let a = UInt8(cov * 250.0)

                px[y * size + x] = GarlandRenderer.premul(a: a, r: rCol, g: gCol, b: bCol)
            }
        }
        return px
    }

    private func blitSprite(
        dst: UnsafeMutablePointer<UInt32>,
        bufW: Int,
        bufH: Int,
        x0: Int,
        y0: Int,
        sz: Int,
        src: [UInt32],
        alpha: UInt8
    ) {
        let xStart = x0 < 0 ? -x0 : 0
        let yStart = y0 < 0 ? -y0 : 0
        let xEnd = x0 + sz > bufW ? bufW - x0 : sz
        let yEnd = y0 + sz > bufH ? bufH - y0 : sz
        if xStart >= xEnd || yStart >= yEnd { return }

        let alphaMul = UInt32(alpha) + 1
        src.withUnsafeBufferPointer { srcBuf in
            guard let srcPtr = srcBuf.baseAddress else { return }
            for sy in yStart..<yEnd {
                let rowBase = (y0 + sy) * bufW + x0
                let srcRow = sy * sz
                for sx in xStart..<xEnd {
                    let spx = srcPtr[srcRow + sx]
                    if spx == 0 { continue }

                    let sa = ((spx >> 24) * alphaMul) >> 8
                    if sa == 0 { continue }

                    let sr = (((spx >> 16) & 0xFF) * alphaMul) >> 8
                    let sg = (((spx >> 8) & 0xFF) * alphaMul) >> 8
                    let sb = ((spx & 0xFF) * alphaMul) >> 8
                    let srcCol = (sa << 24) | (sr << 16) | (sg << 8) | sb

                    let idx = rowBase + sx
                    let cur = dst[idx]
                    if cur == 0 {
                        dst[idx] = srcCol
                    } else {
                        let inv = 256 &- sa
                        let oa = min(255, sa + (((cur >> 24) * inv) >> 8))
                        let or_ = min(oa, sr + ((((cur >> 16) & 0xFF) * inv) >> 8))
                        let og = min(oa, sg + ((((cur >> 8) & 0xFF) * inv) >> 8))
                        let ob = min(oa, sb + (((cur & 0xFF) * inv) >> 8))
                        dst[idx] = (oa << 24) | (or_ << 16) | (og << 8) | ob
                    }
                }
            }
        }
    }

    private static func blendIntoBuffer(_ buf: inout [UInt32], at idx: Int, src: UInt32) {
        let dst = buf[idx]
        if dst == 0 {
            buf[idx] = src
            return
        }
        let sa = src >> 24
        if sa == 0 { return }
        let inv = 256 &- sa
        let oa = min(255, sa + (((dst >> 24) * inv) >> 8))
        let or_ = min(oa, ((src >> 16) & 0xFF) + ((((dst >> 16) & 0xFF) * inv) >> 8))
        let og = min(oa, ((src >> 8) & 0xFF) + ((((dst >> 8) & 0xFF) * inv) >> 8))
        let ob = min(oa, (src & 0xFF) + (((dst & 0xFF) * inv) >> 8))
        buf[idx] = (oa << 24) | (or_ << 16) | (og << 8) | ob
    }

    private static func premul(a: UInt8, r: UInt8, g: UInt8, b: UInt8) -> UInt32 {
        let mul = UInt32(a) + 1
        let pr = (UInt32(r) * mul) >> 8
        let pg = (UInt32(g) * mul) >> 8
        let pb = (UInt32(b) * mul) >> 8
        return (UInt32(a) << 24) | (pr << 16) | (pg << 8) | pb
    }

    private static func clampInt(_ v: Int, _ lo: Int, _ hi: Int) -> Int {
        return v < lo ? lo : (v > hi ? hi : v)
    }

    private static func clampD(_ v: Double, _ lo: Double, _ hi: Double) -> Double {
        return v < lo ? lo : (v > hi ? hi : v)
    }
}
