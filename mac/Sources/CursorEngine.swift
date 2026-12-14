import Cocoa

struct CursorVisualSpec {
    var shape: Int       // 0..5 = procedural shapes, -1 = custom file
    var decor: Int       // 0..4
    var primaryHex: Int  // 0xRRGGBB
    var accentHex: Int   // 0xRRGGBB
    var sizePx: Int      // 24..64
    var customFilePath: String
    var customHotspotMode: Int // 0 = top-left, 1 = center, 2 = top-center
}

struct CursorSpriteBuffer {
    let size: Int
    let hotX: Int
    let hotY: Int
    let pixels: [UInt32] // Premultiplied BGRA little-endian (0xAARRGGBB)
}

final class CursorEngine {
    static let shared = CursorEngine()

    private let lock = NSLock()
    private var cachedArrowKey = ""
    private var cachedArrowCursor: NSCursor?
    private var cachedHandKey = ""
    private var cachedHandCursor: NSCursor?
    private var cachedSpriteKey = ""
    private var cachedSprite: CursorSpriteBuffer?

    private init() {}

    static func themeNames(forShape shape: Int) -> [String] {
        switch shape {
        case 1: // Santa Hat
            return [
                "Классика Санты (красный/белый)",
                "Изумрудный эльф (зелёный/золото)",
                "Синий бархат (синий/белый)",
                "Розовый зефир (розовый/белый)",
                "Ночной волшебник (фиолетовый/золото)"
            ]
        case 2: // Magic Wand
            return [
                "Золотая фея (золото/крем)",
                "Ледяная искра (голубой/белый)",
                "Розовая магия (розовый/белый)",
                "Изумрудное чудо (мята/золото)",
                "Звёздный аметист (сиреневый/золото)"
            ]
        case 3: // Candy Cane
            return [
                "Классическая (красно-белая)",
                "Мятно-снежная (мятный/белый)",
                "Зимний лёд (голубой/белый)",
                "Золотой леденец (золото/крем)",
                "Ягодная карамель (розовый/белый)"
            ]
        case 4: // Christmas Tree
            return [
                "Лесная классика (зелёная/золото)",
                "Заснеженная голубая ель",
                "Изумрудный блеск (яркая)",
                "Зимний аметист (фиолетовая)",
                "Золотая ёлка (золото/крем)"
            ]
        case 5: // Winter Mitten
            return [
                "Зимняя синяя (синий/белый)",
                "Варежка Санты (красный/белый)",
                "Мятный уют (бирюза/белый)",
                "Золотой кашемир (золото/крем)",
                "Фиолетовая сказка (сиреневый/белый)"
            ]
        default: // 0: Crystal Arrow
            return [
                "Ледяной кристалл (голубой/белый)",
                "Снежная классика (серебро/синий)",
                "Северное сияние (бирюза/крем)",
                "Золотой лёд (золото/белый)",
                "Аметистовый иней (сиреневый/белый)"
            ]
        }
    }

    static func decorDisplayName(_ decor: Int) -> String {
        switch decor {
        case 1: return "Снежинка"
        case 2: return "Золотая звезда"
        case 3: return "Ёлочный шарик"
        case 4: return "Колокольчик"
        default: return "Без декора"
        }
    }

    static func resolveThemeSpec(shape: Int, themeIdx: Int) -> (primaryHex: Int, accentHex: Int, decor: Int) {
        let sh = max(0, min(5, shape))
        let th = max(0, min(4, themeIdx))
        switch sh {
        case 1: // Santa Hat
            switch th {
            case 1: return (0x1EA856, 0xFFD850, 4)
            case 2: return (0x2A6EE0, 0xFFFFFF, 1)
            case 3: return (0xEC4C98, 0xFFFFFF, 2)
            case 4: return (0x7E46E8, 0xFFD85A, 2)
            default: return (0xDA2A38, 0xF8FBFF, 1)
            }
        case 2: // Magic Wand
            switch th {
            case 1: return (0x46C4FF, 0xFFFFFF, 1)
            case 2: return (0xFF64B0, 0xFFF0FA, 2)
            case 3: return (0x2CD48C, 0xFFF09C, 2)
            case 4: return (0xB266FF, 0xFFE885, 2)
            default: return (0xFFCC3E, 0xFFF7C6, 2)
            }
        case 3: // Candy Cane
            switch th {
            case 1: return (0x24CE9B, 0xFFFFFF, 0)
            case 2: return (0x38B2FF, 0xFFFFFF, 1)
            case 3: return (0xF2A81D, 0xFFF8DE, 0)
            case 4: return (0xF04E98, 0xFFFFFF, 0)
            default: return (0xE82E3E, 0xFFFFFF, 0)
            }
        case 4: // Christmas Tree
            switch th {
            case 1: return (0x22A89C, 0xFFFFFF, 1)
            case 2: return (0x14964C, 0xFFE464, 2)
            case 3: return (0x6C46D8, 0xFFE066, 0)
            case 4: return (0xE2A220, 0xFFF8CC, 0)
            default: return (0x1EAE52, 0xFFD648, 0)
            }
        case 5: // Winter Mitten
            switch th {
            case 1: return (0xDA2E42, 0xFFFFFF, 0)
            case 2: return (0x26B892, 0xFFFFFF, 0)
            case 3: return (0xE89C24, 0xFFF6D8, 0)
            case 4: return (0x9454E8, 0xFFFFFF, 0)
            default: return (0x3A7CE4, 0xFFFFFF, 0)
            }
        default: // 0: Crystal Arrow
            switch th {
            case 1: return (0xE2F0FF, 0x2E7BE8, 1)
            case 2: return (0x26D8A4, 0xFFFFD0, 2)
            case 3: return (0xFFC834, 0xFFFFFF, 2)
            case 4: return (0xB55CFF, 0xF5E8FF, 1)
            default: return (0x42B8FF, 0xFFFFFF, 1)
            }
        }
    }

    static func randomizeCursor(into s: SnowSettings) {
        let count = SnowSettings.cursorShapeCount
        let prevKind = s.cursorKind
        var shape = Int.random(in: 0..<count)
        if shape == prevKind && count > 1 {
            shape = (shape + Int.random(in: 1..<count)) % count
        }

        let hue1 = Double.random(in: 0.0..<360.0)
        let primary = hexFromHsv(
            hueDeg: hue1,
            sat: 0.72 + Double.random(in: 0.0...0.26),
            val: 0.78 + Double.random(in: 0.0...0.18)
        )

        var accent: Int
        if Int.random(in: 0..<2) == 0 {
            accent = Int.random(in: 0..<2) == 0 ? 0xFFFFFF : 0xFFEC88
        } else {
            let hue2 = (hue1 + 140.0 + Double.random(in: 0.0...80.0)).truncatingRemainder(dividingBy: 360.0)
            accent = hexFromHsv(
                hueDeg: hue2,
                sat: 0.70 + Double.random(in: 0.0...0.25),
                val: 0.90
            )
        }

        let pr = (primary >> 16) & 0xFF
        let pg = (primary >> 8) & 0xFF
        let pb = primary & 0xFF
        let ar = (accent >> 16) & 0xFF
        let ag = (accent >> 8) & 0xFF
        let ab = accent & 0xFF

        if abs(pr - ar) + abs(pg - ag) + abs(pb - ab) < 180 {
            accent = 0xFFFFFF
        }
        if shape == 3 && (ar + ag + ab) < 420 {
            accent = 0xFFFFFF
        }

        let decor: Int
        if shape == 3 || shape == 5 {
            decor = (Int.random(in: 0..<3) == 0) ? Int.random(in: 1...4) : 0
        } else {
            decor = Int.random(in: 0...4)
        }

        s.cursorKind = shape
        s.setActiveCursorUseCustom(true)
        s.setActiveCursorPrimaryHex(primary)
        s.setActiveCursorAccentHex(accent)
        s.setActiveCursorDecor(decor)
    }

    static func resolveVisualSpec(_ s: SnowSettings) -> CursorVisualSpec {
        let sizePx = max(24, min(64, s.cursorSizePx))
        let kind = max(0, min(SnowSettings.cursorShapeCount, s.cursorKind))
        let hotspot = max(0, min(2, s.cursorCustomHotspot))

        if kind == 6 {
            return CursorVisualSpec(
                shape: -1,
                decor: 0,
                primaryHex: s.activeCursorPrimaryHex(),
                accentHex: s.activeCursorAccentHex(),
                sizePx: sizePx,
                customFilePath: s.cursorCustomFilePath,
                customHotspotMode: hotspot
            )
        }

        if s.activeCursorUseCustom() {
            return CursorVisualSpec(
                shape: kind,
                decor: max(0, min(4, s.activeCursorDecor())),
                primaryHex: s.activeCursorPrimaryHex(),
                accentHex: s.activeCursorAccentHex(),
                sizePx: sizePx,
                customFilePath: s.cursorCustomFilePath,
                customHotspotMode: hotspot
            )
        } else {
            let resolved = resolveThemeSpec(shape: kind, themeIdx: s.activeCursorTheme())
            return CursorVisualSpec(
                shape: kind,
                decor: resolved.decor,
                primaryHex: resolved.primaryHex,
                accentHex: resolved.accentHex,
                sizePx: sizePx,
                customFilePath: s.cursorCustomFilePath,
                customHotspotMode: hotspot
            )
        }
    }

    private static func buildKey(spec: CursorVisualSpec) -> String {
        return "\(spec.shape)|\(spec.decor)|\(String(format: "%06X", spec.primaryHex))|\(String(format: "%06X", spec.accentHex))|\(spec.sizePx)|\(spec.customHotspotMode)|\(spec.customFilePath)"
    }

    func buildArrowCursor(for s: SnowSettings) -> NSCursor {
        let spec = CursorEngine.resolveVisualSpec(s)
        let key = CursorEngine.buildKey(spec: spec)
        lock.lock()
        if cachedArrowKey == key, let cur = cachedArrowCursor {
            lock.unlock()
            return cur
        }
        lock.unlock()

        let rendered = CursorEngine.renderCursorNSImage(spec: spec, scale: 2, isHand: false)
        let cursor = NSCursor(image: rendered.image, hotSpot: NSPoint(x: rendered.hotX, y: rendered.hotY))

        lock.lock()
        cachedArrowKey = key
        cachedArrowCursor = cursor
        lock.unlock()
        return cursor
    }

    func buildHandCursor(for s: SnowSettings) -> NSCursor {
        let spec = CursorEngine.resolveVisualSpec(s)
        let key = CursorEngine.buildKey(spec: spec)
        lock.lock()
        if cachedHandKey == key, let cur = cachedHandCursor {
            lock.unlock()
            return cur
        }
        lock.unlock()

        let rendered = CursorEngine.renderCursorNSImage(spec: spec, scale: 2, isHand: true)
        let cursor = NSCursor(image: rendered.image, hotSpot: NSPoint(x: rendered.hotX, y: rendered.hotY))

        lock.lock()
        cachedHandKey = key
        cachedHandCursor = cursor
        lock.unlock()
        return cursor
    }

    func overlayCursorSprite(for s: SnowSettings) -> CursorSpriteBuffer {
        let spec = CursorEngine.resolveVisualSpec(s)
        let key = CursorEngine.buildKey(spec: spec)
        lock.lock()
        if cachedSpriteKey == key, let sp = cachedSprite {
            lock.unlock()
            return sp
        }
        lock.unlock()

        let rendered = CursorEngine.renderCursorBitmapBuffer(spec: spec, scale: 1, isHand: false)
        let buf = CursorSpriteBuffer(size: spec.sizePx, hotX: rendered.hotX, hotY: rendered.hotY, pixels: rendered.pixels)

        lock.lock()
        cachedSpriteKey = key
        cachedSprite = buf
        lock.unlock()
        return buf
    }

    func renderPreviewImage(for s: SnowSettings, size: Int) -> NSImage {
        var spec = CursorEngine.resolveVisualSpec(s)
        spec.sizePx = max(16, min(96, size))
        return CursorEngine.renderCursorNSImage(spec: spec, scale: 2, isHand: false).image
    }

    // MARK: - CoreGraphics Cursor Painting

    private static func renderCursorNSImage(spec: CursorVisualSpec, scale: Int, isHand: Bool) -> (image: NSImage, hotX: Int, hotY: Int) {
        let sz = max(24, min(64, spec.sizePx))
        let res = renderCursorBitmapBuffer(spec: spec, scale: scale, isHand: isHand)
        let pxSz = sz * max(1, scale)
        let cs = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
        let bitmapInfo = CGBitmapInfo.byteOrder32Little.rawValue | CGImageAlphaInfo.premultipliedFirst.rawValue

        var pixels = res.pixels
        if let ctx = CGContext(
            data: &pixels,
            width: pxSz,
            height: pxSz,
            bitsPerComponent: 8,
            bytesPerRow: pxSz * 4,
            space: cs,
            bitmapInfo: bitmapInfo
        ), let cgImg = ctx.makeImage() {
            let img = NSImage(cgImage: cgImg, size: NSSize(width: sz, height: sz))
            return (img, res.hotX, res.hotY)
        }
        return (NSCursor.arrow.image, 2, 2)
    }

    private static func renderCursorBitmapBuffer(spec: CursorVisualSpec, scale: Int, isHand: Bool) -> (pixels: [UInt32], hotX: Int, hotY: Int) {
        let sz = max(24, min(64, spec.sizePx))
        let scFactor = max(1, scale)
        let pxSz = sz * scFactor
        var pixels = [UInt32](repeating: 0, count: pxSz * pxSz)

        let cs = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
        let bitmapInfo = CGBitmapInfo.byteOrder32Little.rawValue | CGImageAlphaInfo.premultipliedFirst.rawValue
        guard let ctx = CGContext(
            data: &pixels,
            width: pxSz,
            height: pxSz,
            bitsPerComponent: 8,
            bytesPerRow: pxSz * 4,
            space: cs,
            bitmapInfo: bitmapInfo
        ) else {
            return (pixels, 2, 2)
        }

        ctx.setAllowsAntialiasing(true)
        ctx.setShouldAntialias(true)
        ctx.interpolationQuality = .high

        // Flip to top-down pixel coordinates (0, 0 at top-left)
        ctx.translateBy(x: 0, y: CGFloat(pxSz))
        ctx.scaleBy(x: CGFloat(scFactor), y: CGFloat(-scFactor))

        var hotX = 2
        var hotY = 2

        if isHand {
            drawHandCursorArt(in: ctx, size: sz, spec: spec, hotX: &hotX, hotY: &hotY)
        } else if spec.shape == -1 && !spec.customFilePath.isEmpty,
                  let customImg = NSImage(contentsOfFile: spec.customFilePath),
                  customImg.size.width > 0 && customImg.size.height > 0 {
            let fw = CGFloat(sz) - 2.0
            let iw = customImg.size.width
            let ih = customImg.size.height
            let ratio = min(fw / iw, fw / ih)
            let dw = iw * ratio
            let dh = ih * ratio
            let dx: CGFloat = (spec.customHotspotMode == 1) ? (CGFloat(sz) - dw) * 0.5 : 1.0
            let dy: CGFloat = (spec.customHotspotMode == 1) ? (CGFloat(sz) - dh) * 0.5 : 1.0

            NSGraphicsContext.saveGraphicsState()
            NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: true)
            customImg.draw(
                in: NSRect(x: dx, y: dy, width: dw, height: dh),
                from: .zero,
                operation: .sourceOver,
                fraction: 1.0
            )
            NSGraphicsContext.restoreGraphicsState()

            if spec.customHotspotMode == 1 {
                hotX = sz / 2
                hotY = sz / 2
            } else if spec.customHotspotMode == 2 {
                hotX = sz / 2
                hotY = 2
            } else {
                hotX = 2
                hotY = 2
            }
        } else {
            drawCursorArt(in: ctx, size: sz, spec: spec, hotX: &hotX, hotY: &hotY)
        }

        return (pixels, max(0, min(sz - 1, hotX)), max(0, min(sz - 1, hotY)))
    }

    private static func drawHandCursorArt(in ctx: CGContext, size: Int, spec: CursorVisualSpec, hotX: inout Int, hotY: inout Int) {
        let sc = CGFloat(size) / 32.0
        hotX = max(1, Int((11.5 * sc).rounded()))
        hotY = max(1, Int((3.2 * sc).rounded()))

        let primary = spec.primaryHex
        let accent = spec.accentHex
        let darkOutline = cgColor(0x101826, alpha: 245.0 / 255.0)
        let creaseOutline = cgColor(0x101826, alpha: 135.0 / 255.0)
        let deepHex = mixHex(primary, 0x101C30, t: 0.36)
        let lightHex = mixHex(primary, 0xFFFFFF, t: 0.36)

        let hand = CGMutablePath()
        // Pointing index finger
        hand.move(to: CGPoint(x: 9.2 * sc, y: 13.6 * sc))
        hand.addCurve(to: CGPoint(x: 11.5 * sc, y: 2.4 * sc), control1: CGPoint(x: 9.2 * sc, y: 4.2 * sc), control2: CGPoint(x: 9.2 * sc, y: 2.4 * sc))
        hand.addCurve(to: CGPoint(x: 13.8 * sc, y: 11.4 * sc), control1: CGPoint(x: 13.8 * sc, y: 2.4 * sc), control2: CGPoint(x: 13.8 * sc, y: 4.2 * sc))
        // Middle knuckle arch
        hand.addCurve(to: CGPoint(x: 17.5 * sc, y: 12.0 * sc), control1: CGPoint(x: 14.8 * sc, y: 9.5 * sc), control2: CGPoint(x: 16.8 * sc, y: 9.6 * sc))
        // Ring knuckle arch
        hand.addCurve(to: CGPoint(x: 20.9 * sc, y: 13.2 * sc), control1: CGPoint(x: 18.6 * sc, y: 10.6 * sc), control2: CGPoint(x: 20.4 * sc, y: 10.8 * sc))
        // Pinky knuckle & outer palm down to wrist
        hand.addCurve(to: CGPoint(x: 23.6 * sc, y: 16.4 * sc), control1: CGPoint(x: 22.2 * sc, y: 12.4 * sc), control2: CGPoint(x: 23.8 * sc, y: 13.4 * sc))
        hand.addCurve(to: CGPoint(x: 21.2 * sc, y: 23.2 * sc), control1: CGPoint(x: 23.4 * sc, y: 19.6 * sc), control2: CGPoint(x: 22.0 * sc, y: 21.8 * sc))
        hand.addLine(to: CGPoint(x: 9.6 * sc, y: 23.2 * sc))
        // Tucked cozy left thumb
        hand.addCurve(to: CGPoint(x: 4.2 * sc, y: 14.6 * sc), control1: CGPoint(x: 7.2 * sc, y: 21.0 * sc), control2: CGPoint(x: 3.6 * sc, y: 17.6 * sc))
        hand.addCurve(to: CGPoint(x: 9.2 * sc, y: 15.2 * sc), control1: CGPoint(x: 4.8 * sc, y: 12.6 * sc), control2: CGPoint(x: 7.6 * sc, y: 13.2 * sc))
        hand.closeSubpath()

        strokeAndGradientFill(
            in: ctx,
            path: hand,
            outlineColor: darkOutline,
            outlineWidth: 2.0 * sc,
            gradStart: CGPoint(x: 5.0 * sc, y: 4.0 * sc),
            gradEnd: CGPoint(x: 23.0 * sc, y: 23.0 * sc),
            colorStart: cgColor(lightHex),
            colorEnd: cgColor(deepHex)
        )

        // Subtle gloved finger crease ticks
        ctx.saveGState()
        ctx.setStrokeColor(creaseOutline)
        ctx.setLineWidth(1.05 * sc)
        ctx.setLineCap(.round)
        ctx.move(to: CGPoint(x: 13.8 * sc, y: 11.4 * sc)); ctx.addLine(to: CGPoint(x: 13.8 * sc, y: 14.5 * sc))
        ctx.move(to: CGPoint(x: 17.5 * sc, y: 12.0 * sc)); ctx.addLine(to: CGPoint(x: 17.3 * sc, y: 15.2 * sc))
        ctx.move(to: CGPoint(x: 20.9 * sc, y: 13.2 * sc)); ctx.addLine(to: CGPoint(x: 20.5 * sc, y: 16.0 * sc))
        ctx.strokePath()
        ctx.restoreGState()

        if spec.shape == 3 {
            // Candy-cane striped cuff band
            let cuffRect = CGRect(x: 8.8 * sc, y: 22.8 * sc, width: 13.2 * sc, height: 4.6 * sc)
            let cuff = CGPath(roundedRect: cuffRect, cornerWidth: 1.6 * sc, cornerHeight: 1.6 * sc, transform: nil)

            ctx.saveGState()
            ctx.addPath(cuff)
            ctx.clip()
            ctx.setFillColor(cgColor(accent))
            ctx.fill(cuffRect)
            ctx.setStrokeColor(cgColor(primary))
            ctx.setLineWidth(2.2 * sc)
            var sx: CGFloat = 7.0 * sc
            while sx < 26.0 * sc {
                ctx.move(to: CGPoint(x: sx, y: 22.0 * sc))
                ctx.addLine(to: CGPoint(x: sx - 3.6 * sc, y: 28.4 * sc))
                sx += 4.6 * sc
            }
            ctx.strokePath()
            ctx.restoreGState()

            ctx.saveGState()
            ctx.addPath(cuff)
            ctx.setStrokeColor(darkOutline)
            ctx.setLineWidth(1.8 * sc)
            ctx.setLineJoin(.round)
            ctx.strokePath()
            ctx.restoreGState()
        } else {
            // Plush scalloped winter cuff in Accent color with cool bottom shading
            let cuffHi = accent
            let cuffSh = mixHex(accent, 0xA8C2E4, t: 0.45)
            let pxList: [CGFloat] = [10.2, 13.2, 16.4, 19.6]
            let pr = 2.3 * sc
            let cy = 24.4 * sc
            let pad = 0.85 * sc

            ctx.setFillColor(darkOutline)
            for px in pxList {
                let cx = px * sc
                ctx.fillEllipse(in: CGRect(x: cx - pr - pad, y: cy - pr - pad, width: (pr + pad) * 2.0, height: (pr + pad) * 2.0))
            }

            let band = CGRect(x: 9.2 * sc, y: 23.0 * sc, width: 12.0 * sc, height: 3.8 * sc)
            ctx.saveGState()
            ctx.setStrokeColor(darkOutline)
            ctx.setLineWidth(1.8 * sc)
            ctx.setLineJoin(.round)
            ctx.stroke(band)
            ctx.restoreGState()

            fillLinearRectOrPuffs(
                in: ctx,
                band: band,
                puffs: pxList.map { CGPoint(x: $0 * sc, y: cy) },
                puffRadius: pr,
                gradStartY: 22.0 * sc,
                gradEndY: 27.6 * sc,
                colTop: cgColor(cuffHi),
                colBot: cgColor(cuffSh)
            )
        }

        // Tiny contrasting cross motif on back of glove
        ctx.saveGState()
        ctx.setStrokeColor(cgColor(accent, alpha: 220.0 / 255.0))
        ctx.setLineWidth(1.0 * sc)
        ctx.setLineCap(.round)
        let mx = 15.2 * sc
        let my = 18.6 * sc
        let mr = 1.9 * sc
        ctx.move(to: CGPoint(x: mx - mr, y: my)); ctx.addLine(to: CGPoint(x: mx + mr, y: my))
        ctx.move(to: CGPoint(x: mx, y: my - mr)); ctx.addLine(to: CGPoint(x: mx, y: my + mr))
        ctx.strokePath()
        ctx.restoreGState()
    }

    private static func drawCursorArt(in ctx: CGContext, size: Int, spec: CursorVisualSpec, hotX: inout Int, hotY: inout Int) {
        let sc = CGFloat(size) / 32.0
        let primary = spec.primaryHex
        let accent = spec.accentHex
        let darkOutline = cgColor(0x101826, alpha: 245.0 / 255.0)
        let deepHex = mixHex(primary, 0x101C30, t: 0.36)
        let lightHex = mixHex(primary, 0xFFFFFF, t: 0.38)

        var decorPos = CGPoint(x: 21.5 * sc, y: 22.5 * sc)

        switch spec.shape {
        case 1: // Santa Hat / Cozy Winter Cap
            hotX = max(1, Int((2.5 * sc).rounded()))
            hotY = max(1, Int((2.5 * sc).rounded()))

            let hat = CGMutablePath()
            hat.move(to: CGPoint(x: 4.0 * sc, y: 4.0 * sc))
            hat.addCurve(to: CGPoint(x: 25.5 * sc, y: 19.5 * sc), control1: CGPoint(x: 14.0 * sc, y: 3.5 * sc), control2: CGPoint(x: 23.5 * sc, y: 10.5 * sc))
            hat.addLine(to: CGPoint(x: 9.0 * sc, y: 25.0 * sc))
            hat.addCurve(to: CGPoint(x: 4.0 * sc, y: 4.0 * sc), control1: CGPoint(x: 6.5 * sc, y: 17.0 * sc), control2: CGPoint(x: 5.5 * sc, y: 10.0 * sc))
            hat.closeSubpath()

            strokeAndGradientFill(
                in: ctx,
                path: hat,
                outlineColor: darkOutline,
                outlineWidth: 2.2 * sc,
                gradStart: CGPoint(x: 3.0 * sc, y: 3.0 * sc),
                gradEnd: CGPoint(x: 26.0 * sc, y: 25.0 * sc),
                colorStart: cgColor(lightHex),
                colorEnd: cgColor(deepHex)
            )

            // Fluffy fur trim along base
            for k in 0..<5 {
                let t = CGFloat(k) / 4.0
                let cx = (8.5 + t * 17.5) * sc
                let cy = (24.5 - t * 5.2) * sc
                let r = 3.1 * sc
                let pad = 0.7 * sc
                ctx.setFillColor(darkOutline)
                ctx.fillEllipse(in: CGRect(x: cx - r - pad, y: cy - r - pad, width: (r + pad) * 2.0, height: (r + pad) * 2.0))
                ctx.setFillColor(cgColor(accent))
                ctx.fillEllipse(in: CGRect(x: cx - r, y: cy - r, width: r * 2.0, height: r * 2.0))
            }

            // Small tip pom-pom near hotspot
            let pr = 2.6 * sc
            let pad = 0.7 * sc
            ctx.setFillColor(darkOutline)
            ctx.fillEllipse(in: CGRect(x: 2.8 * sc - pr - pad, y: 2.8 * sc - pr - pad, width: (pr + pad) * 2.0, height: (pr + pad) * 2.0))
            ctx.setFillColor(cgColor(accent))
            ctx.fillEllipse(in: CGRect(x: 2.8 * sc - pr, y: 2.8 * sc - pr, width: pr * 2.0, height: pr * 2.0))

            decorPos = CGPoint(x: 14.5 * sc, y: 14.5 * sc)

        case 2: // Magic Star Wand
            hotX = max(1, Int((3.0 * sc).rounded()))
            hotY = max(1, Int((3.0 * sc).rounded()))

            ctx.saveGState()
            ctx.setLineCap(.round)
            let wStart = CGPoint(x: 10.5 * sc, y: 10.5 * sc)
            let wEnd = CGPoint(x: 28.0 * sc, y: 28.0 * sc)
            ctx.setStrokeColor(darkOutline)
            ctx.setLineWidth(4.6 * sc)
            ctx.move(to: wStart); ctx.addLine(to: wEnd); ctx.strokePath()

            ctx.setStrokeColor(cgColor(0x84522E))
            ctx.setLineWidth(2.8 * sc)
            ctx.move(to: wStart); ctx.addLine(to: wEnd); ctx.strokePath()

            ctx.setStrokeColor(cgColor(accent))
            ctx.setLineWidth(1.1 * sc)
            ctx.setLineDash(phase: 0, lengths: [1.1 * sc, 2.2 * sc])
            ctx.move(to: CGPoint(x: 13.0 * sc, y: 13.0 * sc))
            ctx.addLine(to: CGPoint(x: 26.5 * sc, y: 26.5 * sc))
            ctx.strokePath()
            ctx.restoreGState()

            drawFivePointStar(in: ctx, cx: 9.2 * sc, cy: 9.2 * sc, outerR: 7.6 * sc, innerR: 3.4 * sc, angleOffset: -0.58, fillCol: cgColor(primary), rimCol: cgColor(accent), darkOutline: darkOutline, sc: sc)
            decorPos = CGPoint(x: 22.5 * sc, y: 13.5 * sc)

        case 3: // Candy Cane Pointer
            hotX = max(1, Int((3.5 * sc).rounded()))
            hotY = max(1, Int((4.5 * sc).rounded()))
            drawCandyCane(
                in: ctx,
                cx: 10.0 * sc,
                cy: 9.2 * sc,
                angleDeg: -28.0,
                hookR: 4.5 * sc,
                shaftLen: 17.5 * sc,
                bodyW: 4.6 * sc,
                outlinePad: 2.0 * sc,
                stripeCol: cgColor(primary),
                baseCol: cgColor(accent),
                darkOutline: darkOutline
            )
            decorPos = CGPoint(x: 10.5 * sc, y: 21.5 * sc)

        case 4: // Christmas Tree Pointer
            let radTree = -22.0 * Double.pi / 180.0
            let tPx = 16.4 * sc
            let tPy = 18.0 * sc
            let tipLocalY = -15.8 * sc
            hotX = max(1, Int((Double(tPx) - Double(tipLocalY) * sin(radTree)).rounded()))
            hotY = max(1, Int((Double(tPy) + Double(tipLocalY) * cos(radTree)).rounded()))

            ctx.saveGState()
            ctx.translateBy(x: tPx, y: tPy)
            ctx.rotate(by: CGFloat(radTree))

            // 1. Wooden trunk
            let trunkRect = CGRect(x: -2.1 * sc, y: 6.2 * sc, width: 4.2 * sc, height: 5.2 * sc)
            let trunkPath = CGPath(rect: trunkRect, transform: nil)
            strokeAndGradientFill(
                in: ctx,
                path: trunkPath,
                outlineColor: darkOutline,
                outlineWidth: 1.9 * sc,
                gradStart: CGPoint(x: -2.2 * sc, y: 6.5 * sc),
                gradEnd: CGPoint(x: 2.2 * sc, y: 11.4 * sc),
                colorStart: cgColor(0x925C34),
                colorEnd: cgColor(0x563016)
            )

            // 2. Three curved pine tiers
            drawTreeTier(in: ctx, sc: sc, cx: 0, apexY: 0.2, halfW: 10.2, tierH: 7.6, lightCol: cgColor(lightHex), deepCol: cgColor(deepHex), darkOutline: darkOutline)
            drawTreeTier(in: ctx, sc: sc, cx: 0, apexY: -5.4, halfW: 7.8, tierH: 7.2, lightCol: cgColor(lightHex), deepCol: cgColor(deepHex), darkOutline: darkOutline)
            drawTreeTier(in: ctx, sc: sc, cx: 0, apexY: -10.8, halfW: 5.4, tierH: 6.8, lightCol: cgColor(lightHex), deepCol: cgColor(deepHex), darkOutline: darkOutline)

            // 3. Tinsel garlands
            let tinselShadow = cgColor(0x30240C, alpha: 140.0 / 255.0)
            let tinselGlow = cgColor(accent)
            ctx.saveGState()
            ctx.setLineCap(.round)
            for pass in 0..<2 {
                ctx.setStrokeColor(pass == 0 ? tinselShadow : tinselGlow)
                ctx.setLineWidth(pass == 0 ? 1.9 * sc : 1.15 * sc)
                ctx.move(to: CGPoint(x: -4.2 * sc, y: -3.2 * sc))
                ctx.addCurve(to: CGPoint(x: 4.5 * sc, y: -4.6 * sc), control1: CGPoint(x: -1.2 * sc, y: -1.6 * sc), control2: CGPoint(x: 2.0 * sc, y: -2.0 * sc))
                ctx.move(to: CGPoint(x: -6.4 * sc, y: 2.6 * sc))
                ctx.addCurve(to: CGPoint(x: 6.8 * sc, y: 1.2 * sc), control1: CGPoint(x: -1.8 * sc, y: 4.6 * sc), control2: CGPoint(x: 2.8 * sc, y: 4.0 * sc))
                ctx.strokePath()
            }
            ctx.restoreGState()

            // 4. Jewel ornaments
            drawMiniOrnament(in: ctx, x: -1.3 * sc, y: -5.0 * sc, d: 1.65 * sc, col: cgColor(0xF53442), darkOutline: darkOutline, sc: sc)
            drawMiniOrnament(in: ctx, x: 2.6 * sc, y: -0.4 * sc, d: 1.70 * sc, col: cgColor(0x44B2FF), darkOutline: darkOutline, sc: sc)
            drawMiniOrnament(in: ctx, x: -3.6 * sc, y: 0.8 * sc, d: 1.65 * sc, col: cgColor(0xFFCE2E), darkOutline: darkOutline, sc: sc)
            drawMiniOrnament(in: ctx, x: -4.8 * sc, y: 5.2 * sc, d: 1.75 * sc, col: cgColor(0xF84894), darkOutline: darkOutline, sc: sc)
            drawMiniOrnament(in: ctx, x: 4.2 * sc, y: 5.4 * sc, d: 1.75 * sc, col: cgColor(0xF53442), darkOutline: darkOutline, sc: sc)

            // 5. Golden topper star
            let starWarm = mixHex(accent, 0xF2AC18, t: 0.35)
            drawFivePointStar(in: ctx, cx: 0, cy: -12.0 * sc, outerR: 3.8 * sc, innerR: 1.85 * sc, angleOffset: -Double.pi * 0.5, fillCol: cgColor(starWarm), rimCol: cgColor(0xFFFFFF), darkOutline: darkOutline, sc: sc * 0.95)

            ctx.restoreGState()
            decorPos = CGPoint(x: 24.5 * sc, y: 9.5 * sc)

        case 5: // Cozy Winter Mitten
            let radMit = -30.0 * Double.pi / 180.0
            let mPx = 13.6 * sc
            let mPy = 15.8 * sc
            hotX = max(1, Int((Double(mPx) - Double(-12.0 * sc) * sin(radMit)).rounded()))
            hotY = max(1, Int((Double(mPy) + Double(-12.0 * sc) * cos(radMit)).rounded()))

            ctx.saveGState()
            ctx.translateBy(x: mPx, y: mPy)
            ctx.rotate(by: CGFloat(radMit))

            let mit = CGMutablePath()
            mit.move(to: CGPoint(x: -5.8 * sc, y: 5.2 * sc))
            mit.addCurve(to: CGPoint(x: 0.0 * sc, y: -12.2 * sc), control1: CGPoint(x: -6.8 * sc, y: -1.2 * sc), control2: CGPoint(x: -6.2 * sc, y: -12.0 * sc))
            mit.addCurve(to: CGPoint(x: 5.5 * sc, y: -2.0 * sc), control1: CGPoint(x: 5.6 * sc, y: -12.0 * sc), control2: CGPoint(x: 6.2 * sc, y: -6.2 * sc))
            mit.addCurve(to: CGPoint(x: 10.6 * sc, y: 0.2 * sc), control1: CGPoint(x: 8.8 * sc, y: -5.2 * sc), control2: CGPoint(x: 11.6 * sc, y: -3.2 * sc))
            mit.addCurve(to: CGPoint(x: 5.8 * sc, y: 5.2 * sc), control1: CGPoint(x: 9.6 * sc, y: 3.0 * sc), control2: CGPoint(x: 7.2 * sc, y: 4.4 * sc))
            mit.closeSubpath()

            strokeAndGradientFill(
                in: ctx,
                path: mit,
                outlineColor: darkOutline,
                outlineWidth: 2.0 * sc,
                gradStart: CGPoint(x: -6.0 * sc, y: -12.0 * sc),
                gradEnd: CGPoint(x: 10.0 * sc, y: 6.0 * sc),
                colorStart: cgColor(lightHex),
                colorEnd: cgColor(deepHex)
            )

            // Inner rim highlight along top dome (sampled arc to avoid coordinate-flip ambiguity)
            ctx.saveGState()
            ctx.setStrokeColor(cgColor(0xFFFFFF, alpha: 95.0 / 255.0))
            ctx.setLineWidth(1.1 * sc)
            ctx.setLineCap(.round)
            let arcCx: CGFloat = -0.2 * sc
            let arcCy: CGFloat = -7.0 * sc
            let arcRx: CGFloat = 4.4 * sc
            let arcRy: CGFloat = 3.8 * sc
            for step in 0...14 {
                let deg = 200.0 + Double(step) * (115.0 / 14.0)
                let a = deg * Double.pi / 180.0
                let pt = CGPoint(x: arcCx + CGFloat(cos(a)) * arcRx, y: arcCy + CGFloat(sin(a)) * arcRy)
                if step == 0 { ctx.move(to: pt) } else { ctx.addLine(to: pt) }
            }
            ctx.strokePath()
            ctx.restoreGState()

            // Thumb crease
            ctx.saveGState()
            ctx.setStrokeColor(cgColor(0x101826, alpha: 120.0 / 255.0))
            ctx.setLineWidth(1.05 * sc)
            ctx.setLineCap(.round)
            ctx.move(to: CGPoint(x: 5.5 * sc, y: -2.0 * sc))
            ctx.addCurve(to: CGPoint(x: 4.9 * sc, y: 2.8 * sc), control1: CGPoint(x: 4.4 * sc, y: -0.4 * sc), control2: CGPoint(x: 4.2 * sc, y: 1.4 * sc))
            ctx.strokePath()
            ctx.restoreGState()

            // Knitted snowflake on back of palm
            ctx.saveGState()
            ctx.setStrokeColor(cgColor(accent, alpha: 220.0 / 255.0))
            ctx.setLineWidth(1.05 * sc)
            ctx.setLineCap(.round)
            let kx = -0.3 * sc
            let ky = -3.8 * sc
            let kr = 2.6 * sc
            for k in 0..<3 {
                let ka = Double(k) * Double.pi / 3.0
                let dx = CGFloat(cos(ka)) * kr
                let dy = CGFloat(sin(ka)) * kr
                ctx.move(to: CGPoint(x: kx - dx, y: ky - dy))
                ctx.addLine(to: CGPoint(x: kx + dx, y: ky + dy))
            }
            ctx.strokePath()
            ctx.restoreGState()

            // Fluffy scalloped cuff at wrist base
            let cuffHi = accent
            let cuffSh = mixHex(accent, 0xACC6E4, t: 0.45)
            let cuffY = 4.6 * sc
            let puffR = 2.25 * sc
            let puffXs: [CGFloat] = [-5.4, -2.7, 0.0, 2.7, 5.4]
            let pad = 0.85 * sc

            ctx.setFillColor(darkOutline)
            for px in puffXs {
                let cx = px * sc
                ctx.fillEllipse(in: CGRect(x: cx - puffR - pad, y: cuffY - pad, width: (puffR + pad) * 2.0, height: (puffR + pad) * 2.0))
            }

            let cuffBand = CGRect(x: -5.8 * sc, y: 5.6 * sc, width: 11.6 * sc, height: 3.2 * sc)
            ctx.saveGState()
            ctx.setStrokeColor(darkOutline)
            ctx.setLineWidth(1.8 * sc)
            ctx.setLineJoin(.round)
            ctx.stroke(cuffBand)
            ctx.restoreGState()

            fillLinearRectOrPuffs(
                in: ctx,
                band: cuffBand,
                puffs: puffXs.map { CGPoint(x: $0 * sc, y: cuffY + puffR) },
                puffRadius: puffR,
                gradStartY: 4.0 * sc,
                gradEndY: 9.4 * sc,
                colTop: cgColor(cuffHi),
                colBot: cgColor(cuffSh)
            )

            ctx.restoreGState()
            decorPos = CGPoint(x: 24.8 * sc, y: 8.8 * sc)

        default: // 0: Crisp Crystal Arrow
            hotX = max(1, Int((2.0 * sc).rounded()))
            hotY = max(1, Int((2.0 * sc).rounded()))

            let pts = [
                CGPoint(x: 2.2 * sc, y: 2.2 * sc),
                CGPoint(x: 22.2 * sc, y: 14.8 * sc),
                CGPoint(x: 13.8 * sc, y: 16.0 * sc),
                CGPoint(x: 18.0 * sc, y: 25.0 * sc),
                CGPoint(x: 14.8 * sc, y: 26.6 * sc),
                CGPoint(x: 10.6 * sc, y: 17.6 * sc),
                CGPoint(x: 5.6 * sc, y: 22.8 * sc)
            ]
            let arrow = CGMutablePath()
            arrow.addLines(between: pts)
            arrow.closeSubpath()

            strokeAndGradientFill(
                in: ctx,
                path: arrow,
                outlineColor: darkOutline,
                outlineWidth: 2.3 * sc,
                gradStart: CGPoint(x: 2.0 * sc, y: 2.0 * sc),
                gradEnd: CGPoint(x: 22.0 * sc, y: 26.0 * sc),
                colorStart: cgColor(lightHex),
                colorEnd: cgColor(deepHex)
            )

            ctx.saveGState()
            ctx.addPath(arrow)
            ctx.setStrokeColor(cgColor(accent))
            ctx.setLineWidth(1.15 * sc)
            ctx.setLineJoin(.round)
            ctx.strokePath()
            ctx.restoreGState()

            let facet = CGMutablePath()
            facet.addLines(between: [
                CGPoint(x: 3.5 * sc, y: 4.0 * sc),
                CGPoint(x: 19.2 * sc, y: 14.2 * sc),
                CGPoint(x: 12.0 * sc, y: 14.8 * sc)
            ])
            facet.closeSubpath()
            ctx.saveGState()
            ctx.addPath(facet)
            ctx.setFillColor(cgColor(0xFFFFFF, alpha: 85.0 / 255.0))
            ctx.fillPath()
            ctx.restoreGState()

            decorPos = CGPoint(x: 22.8 * sc, y: 22.8 * sc)
        }

        drawCursorDecor(in: ctx, decor: spec.decor, cx: decorPos.x, cy: decorPos.y, sc: sc, accentHex: accent, darkOutline: darkOutline)
    }

    // MARK: - Geometric Vector Helpers

    private static func drawTreeTier(
        in ctx: CGContext, sc: CGFloat, cx: CGFloat, apexY: CGFloat, halfW: CGFloat, tierH: CGFloat,
        lightCol: CGColor, deepCol: CGColor, darkOutline: CGColor
    ) {
        let botY = apexY + tierH
        let gp = CGMutablePath()
        gp.move(to: CGPoint(x: cx * sc, y: apexY * sc))
        gp.addCurve(
            to: CGPoint(x: (cx - halfW) * sc, y: botY * sc),
            control1: CGPoint(x: (cx - halfW * 0.28) * sc, y: (apexY + tierH * 0.42) * sc),
            control2: CGPoint(x: (cx - halfW * 0.72) * sc, y: (apexY + tierH * 0.78) * sc)
        )
        gp.addCurve(
            to: CGPoint(x: cx * sc, y: (botY + 0.6) * sc),
            control1: CGPoint(x: (cx - halfW * 0.55) * sc, y: (botY + 1.4) * sc),
            control2: CGPoint(x: (cx - halfW * 0.15) * sc, y: (botY + 1.4) * sc)
        )
        gp.addCurve(
            to: CGPoint(x: (cx + halfW) * sc, y: botY * sc),
            control1: CGPoint(x: (cx + halfW * 0.15) * sc, y: (botY + 1.4) * sc),
            control2: CGPoint(x: (cx + halfW * 0.55) * sc, y: (botY + 1.4) * sc)
        )
        gp.addCurve(
            to: CGPoint(x: cx * sc, y: apexY * sc),
            control1: CGPoint(x: (cx + halfW * 0.72) * sc, y: (apexY + tierH * 0.78) * sc),
            control2: CGPoint(x: (cx + halfW * 0.28) * sc, y: (apexY + tierH * 0.42) * sc)
        )
        gp.closeSubpath()

        strokeAndGradientFill(
            in: ctx,
            path: gp,
            outlineColor: darkOutline,
            outlineWidth: 2.0 * sc,
            gradStart: CGPoint(x: (cx - halfW * 0.35) * sc, y: apexY * sc),
            gradEnd: CGPoint(x: (cx + halfW * 0.35) * sc, y: (botY + 1.4) * sc),
            colorStart: lightCol,
            colorEnd: deepCol
        )
    }

    private static func drawMiniOrnament(in ctx: CGContext, x: CGFloat, y: CGFloat, d: CGFloat, col: CGColor, darkOutline: CGColor, sc: CGFloat) {
        let rim = cgColor(0x101826, alpha: 200.0 / 255.0)
        let pad = 0.48 * sc
        ctx.setFillColor(rim)
        ctx.fillEllipse(in: CGRect(x: x - d * 0.5 - pad, y: y - d * 0.5 - pad, width: d + pad * 2.0, height: d + pad * 2.0))
        ctx.setFillColor(col)
        ctx.fillEllipse(in: CGRect(x: x - d * 0.5, y: y - d * 0.5, width: d, height: d))
        ctx.setFillColor(cgColor(0xFFFFFF, alpha: 225.0 / 255.0))
        ctx.fillEllipse(in: CGRect(x: x - d * 0.28, y: y - d * 0.30, width: d * 0.35, height: d * 0.30))
    }

    private static func drawCursorDecor(in ctx: CGContext, decor: Int, cx: CGFloat, cy: CGFloat, sc: CGFloat, accentHex: Int, darkOutline: CGColor) {
        guard decor > 0 else { return }

        switch decor {
        case 1: // Crisp Snowflake Charm
            let r = 4.6 * sc
            ctx.saveGState()
            ctx.setLineCap(.round)
            for pass in 0..<2 {
                ctx.setStrokeColor(pass == 0 ? darkOutline : cgColor(accentHex))
                ctx.setLineWidth(pass == 0 ? 1.8 * sc : 1.15 * sc)
                for k in 0..<3 {
                    let a = Double(k) * Double.pi / 3.0
                    let dx = CGFloat(cos(a)) * r
                    let dy = CGFloat(sin(a)) * r
                    ctx.move(to: CGPoint(x: cx - dx, y: cy - dy))
                    ctx.addLine(to: CGPoint(x: cx + dx, y: cy + dy))
                }
                ctx.strokePath()
            }
            ctx.setFillColor(cgColor(0xFFFFFF))
            ctx.fillEllipse(in: CGRect(x: cx - 1.3 * sc, y: cy - 1.3 * sc, width: 2.6 * sc, height: 2.6 * sc))
            ctx.restoreGState()

        case 2: // Golden Star
            drawFivePointStar(in: ctx, cx: cx, cy: cy, outerR: 4.8 * sc, innerR: 2.1 * sc, angleOffset: -0.3, fillCol: cgColor(0xFFD444), rimCol: cgColor(0xFFFFFF), darkOutline: darkOutline, sc: sc * 0.75)

        case 3: // Glossy Ornament Ball
            let br = 4.2 * sc
            let ballPath = CGPath(ellipseIn: CGRect(x: cx - br, y: cy - br, width: br * 2.0, height: br * 2.0), transform: nil)
            ctx.setFillColor(darkOutline)
            ctx.fillEllipse(in: CGRect(x: cx - br - 0.8 * sc, y: cy - br - 0.8 * sc, width: (br + 0.8 * sc) * 2.0, height: (br + 0.8 * sc) * 2.0))

            fillGradientPath(
                in: ctx,
                path: ballPath,
                start: CGPoint(x: cx - br, y: cy - br),
                end: CGPoint(x: cx + br, y: cy + br),
                colStart: cgColor(0xFF5C5C),
                colEnd: cgColor(0xAF1624)
            )
            ctx.setFillColor(cgColor(0xF5C848))
            ctx.fill(CGRect(x: cx - 1.4 * sc, y: cy - br - 1.6 * sc, width: 2.8 * sc, height: 2.0 * sc))
            ctx.setFillColor(cgColor(0xFFFFFF, alpha: 215.0 / 255.0))
            ctx.fillEllipse(in: CGRect(x: cx - 2.0 * sc, y: cy - 2.2 * sc, width: 2.0 * sc, height: 1.5 * sc))

        case 4: // Golden Bell
            let bell = CGMutablePath()
            bell.move(to: CGPoint(x: cx - 3.6 * sc, y: cy + 3.2 * sc))
            bell.addCurve(to: CGPoint(x: cx + 3.6 * sc, y: cy + 3.2 * sc), control1: CGPoint(x: cx - 2.8 * sc, y: cy - 3.8 * sc), control2: CGPoint(x: cx + 2.8 * sc, y: cy - 3.8 * sc))
            bell.closeSubpath()

            ctx.saveGState()
            ctx.addPath(bell)
            ctx.setStrokeColor(darkOutline)
            ctx.setLineWidth(1.6 * sc)
            ctx.setLineJoin(.round)
            ctx.strokePath()
            ctx.restoreGState()

            ctx.saveGState()
            ctx.addPath(bell)
            ctx.setFillColor(cgColor(0xFFD44A))
            ctx.fillPath()
            ctx.restoreGState()

            ctx.setFillColor(cgColor(0xFFD44A))
            ctx.fillEllipse(in: CGRect(x: cx - 1.3 * sc, y: cy + 2.4 * sc, width: 2.6 * sc, height: 2.2 * sc))
            ctx.setFillColor(cgColor(0xE82E3E))
            ctx.fillEllipse(in: CGRect(x: cx - 1.8 * sc, y: cy - 4.4 * sc, width: 3.6 * sc, height: 2.0 * sc))

        default:
            break
        }
    }

    static func drawFivePointStar(
        in ctx: CGContext, cx: CGFloat, cy: CGFloat, outerR: CGFloat, innerR: CGFloat, angleOffset: Double,
        fillCol: CGColor, rimCol: CGColor, darkOutline: CGColor, sc: CGFloat
    ) {
        var pts: [CGPoint] = []
        pts.reserveCapacity(10)
        for i in 0..<10 {
            let a = angleOffset + Double(i) * (Double.pi / 5.0)
            let r = (i & 1) == 0 ? outerR : innerR
            pts.append(CGPoint(x: cx + CGFloat(cos(a)) * r, y: cy + CGFloat(sin(a)) * r))
        }
        let path = CGMutablePath()
        path.addLines(between: pts)
        path.closeSubpath()

        ctx.saveGState()
        ctx.setLineJoin(.round)
        ctx.addPath(path)
        ctx.setStrokeColor(darkOutline)
        ctx.setLineWidth(max(1.2, 1.8 * sc))
        ctx.strokePath()

        ctx.addPath(path)
        ctx.setFillColor(fillCol)
        ctx.fillPath()

        ctx.addPath(path)
        ctx.setStrokeColor(rimCol)
        ctx.setLineWidth(max(0.8, 0.9 * sc))
        ctx.strokePath()
        ctx.restoreGState()
    }

    static func drawCandyCane(
        in ctx: CGContext, cx: CGFloat, cy: CGFloat, angleDeg: CGFloat,
        hookR: CGFloat, shaftLen: CGFloat, bodyW: CGFloat, outlinePad: CGFloat,
        stripeCol: CGColor, baseCol: CGColor, darkOutline: CGColor
    ) {
        ctx.saveGState()
        ctx.translateBy(x: cx, y: cy)
        ctx.rotate(by: angleDeg * CGFloat.pi / 180.0)

        // Build centerline path: smooth upper semicircular hook (175° -> 360°) + straight shaft downward
        let center = CGMutablePath()
        let arcSteps = 22
        for i in 0...arcSteps {
            let deg = 175.0 + Double(i) * (185.0 / Double(arcSteps))
            let rad = deg * Double.pi / 180.0
            let pt = CGPoint(x: CGFloat(cos(rad)) * hookR, y: CGFloat(sin(rad)) * hookR)
            if i == 0 { center.move(to: pt) } else { center.addLine(to: pt) }
        }
        center.addLine(to: CGPoint(x: hookR, y: shaftLen))

        // 1. Dark ink outer outline
        ctx.saveGState()
        ctx.addPath(center)
        ctx.setStrokeColor(darkOutline)
        ctx.setLineWidth(bodyW + outlinePad)
        ctx.setLineCap(.round)
        ctx.setLineJoin(.round)
        ctx.strokePath()
        ctx.restoreGState()

        // 2. Widened body contour for clean base fill, crisp diagonal stripes, and highlight
        let widened = center.copy(strokingWithWidth: bodyW, lineCap: .round, lineJoin: .round, miterLimit: 10.0)

        ctx.saveGState()
        ctx.addPath(widened)
        ctx.setFillColor(baseCol)
        ctx.fillPath()
        ctx.restoreGState()

        // 3. Diagonal peppermint/barber stripes clipped cleanly to the candy cane tube
        ctx.saveGState()
        ctx.addPath(widened)
        ctx.clip()
        ctx.rotate(by: -38.0 * CGFloat.pi / 180.0)
        let extent = hookR + shaftLen + bodyW + 10.0
        let period = max(3.4, bodyW * 1.15)
        let thick = period * 0.44
        ctx.setFillColor(stripeCol)
        var sy = -extent
        while sy <= extent {
            ctx.fill(CGRect(x: -extent, y: sy, width: extent * 2.0, height: thick))
            sy += period
        }
        ctx.restoreGState()

        // 4. Specular highlight sheen clipped to body
        ctx.saveGState()
        ctx.addPath(widened)
        ctx.clip()
        ctx.translateBy(x: -bodyW * 0.16, y: -bodyW * 0.16)
        ctx.addPath(center)
        ctx.setStrokeColor(cgColor(0xFFFFFF, alpha: 128.0 / 255.0))
        ctx.setLineWidth(max(0.9, bodyW * 0.24))
        ctx.setLineCap(.round)
        ctx.setLineJoin(.round)
        ctx.strokePath()
        ctx.restoreGState()

        ctx.restoreGState()
    }

    private static func strokeAndGradientFill(
        in ctx: CGContext, path: CGPath,
        outlineColor: CGColor, outlineWidth: CGFloat,
        gradStart: CGPoint, gradEnd: CGPoint,
        colorStart: CGColor, colorEnd: CGColor
    ) {
        ctx.saveGState()
        ctx.addPath(path)
        ctx.setStrokeColor(outlineColor)
        ctx.setLineWidth(outlineWidth)
        ctx.setLineJoin(.round)
        ctx.strokePath()
        ctx.restoreGState()

        fillGradientPath(in: ctx, path: path, start: gradStart, end: gradEnd, colStart: colorStart, colEnd: colorEnd)
    }

    private static func fillGradientPath(
        in ctx: CGContext, path: CGPath,
        start: CGPoint, end: CGPoint,
        colStart: CGColor, colEnd: CGColor
    ) {
        let cs = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
        guard let grad = CGGradient(colorsSpace: cs, colors: [colStart, colEnd] as CFArray, locations: [0.0, 1.0]) else { return }
        ctx.saveGState()
        ctx.addPath(path)
        ctx.clip()
        ctx.drawLinearGradient(grad, start: start, end: end, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
        ctx.restoreGState()
    }

    private static func fillLinearRectOrPuffs(
        in ctx: CGContext, band: CGRect, puffs: [CGPoint], puffRadius: CGFloat,
        gradStartY: CGFloat, gradEndY: CGFloat, colTop: CGColor, colBot: CGColor
    ) {
        let cs = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
        guard let grad = CGGradient(colorsSpace: cs, colors: [colTop, colBot] as CFArray, locations: [0.0, 1.0]) else { return }

        let clipPath = CGMutablePath()
        clipPath.addRect(band)
        for c in puffs {
            clipPath.addEllipse(in: CGRect(x: c.x - puffRadius, y: c.y - puffRadius, width: puffRadius * 2.0, height: puffRadius * 2.0))
        }

        ctx.saveGState()
        ctx.addPath(clipPath)
        ctx.clip()
        ctx.drawLinearGradient(
            grad,
            start: CGPoint(x: band.midX, y: gradStartY),
            end: CGPoint(x: band.midX, y: gradEndY),
            options: [.drawsBeforeStartLocation, .drawsAfterEndLocation]
        )
        ctx.restoreGState()
    }

    // MARK: - Color Utilities

    static func cgColor(_ hex: Int, alpha: CGFloat = 1.0) -> CGColor {
        let r = CGFloat((hex >> 16) & 0xFF) / 255.0
        let g = CGFloat((hex >> 8) & 0xFF) / 255.0
        let b = CGFloat(hex & 0xFF) / 255.0
        return srgbCG(r, g, b, alpha)
    }

    static func mixHex(_ a: Int, _ b: Int, t: CGFloat) -> Int {
        let inv = 1.0 - t
        let ar = CGFloat((a >> 16) & 0xFF), ag = CGFloat((a >> 8) & 0xFF), ab = CGFloat(a & 0xFF)
        let br = CGFloat((b >> 16) & 0xFF), bg = CGFloat((b >> 8) & 0xFF), bb = CGFloat(b & 0xFF)
        let r = max(0, min(255, Int(ar * inv + br * t)))
        let g = max(0, min(255, Int(ag * inv + bg * t)))
        let bl = max(0, min(255, Int(ab * inv + bb * t)))
        return (r << 16) | (g << 8) | bl
    }

    static func hexFromHsv(hueDeg: Double, sat: Double, val: Double) -> Int {
        let h = ((hueDeg.truncatingRemainder(dividingBy: 360.0)) + 360.0).truncatingRemainder(dividingBy: 360.0)
        let c = val * sat
        let x = c * (1.0 - abs((h / 60.0).truncatingRemainder(dividingBy: 2.0) - 1.0))
        let m = val - c
        var r1 = 0.0, g1 = 0.0, b1 = 0.0
        if h < 60 { r1 = c; g1 = x }
        else if h < 120 { r1 = x; g1 = c }
        else if h < 180 { g1 = c; b1 = x }
        else if h < 240 { g1 = x; b1 = c }
        else if h < 300 { r1 = x; b1 = c }
        else { r1 = c; b1 = x }

        let r = max(0, min(255, Int(((r1 + m) * 255.0).rounded())))
        let g = max(0, min(255, Int(((g1 + m) * 255.0).rounded())))
        let b = max(0, min(255, Int(((b1 + m) * 255.0).rounded())))
        return (r << 16) | (g << 8) | b
    }
}
