import AppKit
import CoreGraphics
import Foundation

struct TelemetrySnapshot {
    var actualFps: Double = 0
    var ramMb: Double = 0
    var flakeCount: Int = 0
    var debrisCapacity: Int = 384
}

// MARK: - Cursor Support

private enum CursorTrackingManager {
    static func arrowCursor() -> NSCursor? {
        let s = SnowSettings.shared
        guard s.cursorThemeEnabled else { return nil }
        return CursorEngine.shared.buildArrowCursor(for: s)
    }

    static func handCursor() -> NSCursor? {
        let s = SnowSettings.shared
        guard s.cursorReplaceHand else { return nil }
        return CursorEngine.shared.buildHandCursor(for: s)
    }
}

// MARK: - Helpers

private final class FlippedView: NSView {
    var applyArrowCursor = false
    override var isFlipped: Bool { true }

    override func resetCursorRects() {
        super.resetCursorRects()
        if applyArrowCursor, let c = CursorTrackingManager.arrowCursor() {
            addCursorRect(bounds, cursor: c)
        }
    }
}

private final class CursorCheckBox: NSButton {
    override func resetCursorRects() {
        super.resetCursorRects()
        if let c = CursorTrackingManager.handCursor() {
            addCursorRect(bounds, cursor: c)
        }
    }
}

private final class CursorPopUpButton: NSPopUpButton {
    override func resetCursorRects() {
        super.resetCursorRects()
        if let c = CursorTrackingManager.handCursor() {
            addCursorRect(bounds, cursor: c)
        }
    }
}

private final class CursorColorWell: NSColorWell {
    override func resetCursorRects() {
        super.resetCursorRects()
        if let c = CursorTrackingManager.handCursor() {
            addCursorRect(bounds, cursor: c)
        }
    }
}

private final class FlatButton: NSButton {
    var fillColor: NSColor = srgbColor(42 / 255, 52 / 255, 68 / 255) {
        didSet { needsDisplay = true }
    }
    var strokeColor: NSColor = srgbColor(68 / 255, 84 / 255, 108 / 255) {
        didSet { needsDisplay = true }
    }
    var cornerRadiusPx: CGFloat = 4
    var labelColor: NSColor = srgbColor(236 / 255, 242 / 255, 250 / 255) {
        didSet { needsDisplay = true }
    }
    var labelFont: NSFont = NSFont.systemFont(ofSize: 12.5) {
        didSet { needsDisplay = true }
    }

    override var isFlipped: Bool { true }
    override var isEnabled: Bool {
        didSet { needsDisplay = true }
    }

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        isBordered = false
        title = ""
    }

    required init?(coder: NSCoder) { nil }

    override func draw(_ dirtyRect: NSRect) {
        let rect = bounds.insetBy(dx: 0.5, dy: 0.5)
        let path = NSBezierPath(roundedRect: rect, xRadius: cornerRadiusPx, yRadius: cornerRadiusPx)
        let alphaScale: CGFloat = isEnabled ? 1.0 : 0.42
        fillColor.withAlphaComponent(fillColor.alphaComponent * alphaScale).setFill()
        path.fill()
        strokeColor.withAlphaComponent(strokeColor.alphaComponent * alphaScale).setStroke()
        path.lineWidth = 1
        path.stroke()

        if !title.isEmpty {
            let para = NSMutableParagraphStyle()
            para.alignment = .center
            let attrs: [NSAttributedString.Key: Any] = [
                .font: labelFont,
                .foregroundColor: isEnabled ? labelColor : labelColor.withAlphaComponent(0.48),
                .paragraphStyle: para
            ]
            let size = (title as NSString).size(withAttributes: attrs)
            let y = (bounds.height - size.height) * 0.5 - 0.5
            (title as NSString).draw(in: CGRect(x: 4, y: y, width: bounds.width - 8, height: size.height + 2), withAttributes: attrs)
        }
    }

    override func resetCursorRects() {
        super.resetCursorRects()
        if isEnabled, let c = CursorTrackingManager.handCursor() {
            addCursorRect(bounds, cursor: c)
        }
    }
}

private final class ModernSliderView: NSView {
    var minimum: Double = 0
    var maximum: Double = 100
    var value: Double = 50 {
        didSet {
            let clamped = min(maximum, max(minimum, value))
            if clamped != value { value = clamped }
            needsDisplay = true
        }
    }
    var step: Double = 1
    var minLabel: String = ""
    var maxLabel: String = ""
    var onChanged: ((Double) -> Void)?

    private var dragging = false
    private var hovering = false
    private var trackingAreaRef: NSTrackingArea?

    override var isFlipped: Bool { true }
    override var acceptsFirstResponder: Bool { true }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let ta = trackingAreaRef { removeTrackingArea(ta) }
        let ta = NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self, userInfo: nil)
        addTrackingArea(ta)
        trackingAreaRef = ta
    }

    override func mouseEntered(with event: NSEvent) { hovering = true; needsDisplay = true }
    override func mouseExited(with event: NSEvent) { hovering = false; needsDisplay = true }

    override func resetCursorRects() {
        super.resetCursorRects()
        if let c = CursorTrackingManager.handCursor() {
            addCursorRect(bounds, cursor: c)
        }
    }

    override func mouseDown(with event: NSEvent) {
        window?.makeFirstResponder(self)
        dragging = true
        updateValue(from: convert(event.locationInWindow, from: nil).x)
    }

    override func mouseDragged(with event: NSEvent) {
        if dragging {
            updateValue(from: convert(event.locationInWindow, from: nil).x)
        }
    }

    override func mouseUp(with event: NSEvent) {
        dragging = false
        needsDisplay = true
    }

    override func scrollWheel(with event: NSEvent) {
        let delta = event.scrollingDeltaY != 0 ? event.scrollingDeltaY : -event.scrollingDeltaX
        if abs(delta) > 0.05 {
            setSnapped(value + (delta > 0 ? step : -step))
        }
    }

    override func keyDown(with event: NSEvent) {
        switch event.keyCode {
        case 123, 125: setSnapped(value - step) // Left / Down
        case 124, 126: setSnapped(value + step) // Right / Up
        default: super.keyDown(with: event)
        }
    }

    private func updateValue(from x: CGFloat) {
        let padX: CGFloat = 9
        let trackW = max(10, bounds.width - padX * 2)
        let t = min(1, max(0, Double((x - padX) / trackW)))
        setSnapped(minimum + t * (maximum - minimum))
    }

    private func setSnapped(_ raw: Double) {
        let s = max(0.0001, step)
        let snapped = (raw / s).rounded() * s
        let clamped = min(maximum, max(minimum, snapped))
        if abs(clamped - value) > 0.0001 {
            value = clamped
            onChanged?(clamped)
        } else {
            needsDisplay = true
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        let padX: CGFloat = 9
        let trackW = max(10, bounds.width - padX * 2)
        let trackY: CGFloat = 10
        let trackH: CGFloat = 4
        let span = max(0.0001, maximum - minimum)
        let t = CGFloat(min(1, max(0, (value - minimum) / span)))
        let thumbX = padX + t * trackW

        let railRect = CGRect(x: padX, y: trackY - trackH * 0.5, width: trackW, height: trackH)
        srgbColor(52 / 255, 65 / 255, 86 / 255).setFill()
        NSBezierPath(roundedRect: railRect, xRadius: 2, yRadius: 2).fill()

        let fillW = max(0, thumbX - padX)
        if fillW > 1 {
            let fillRect = CGRect(x: padX, y: trackY - trackH * 0.5, width: fillW, height: trackH)
            srgbColor(72 / 255, 152 / 255, 242 / 255).setFill()
            NSBezierPath(roundedRect: fillRect, xRadius: 2, yRadius: 2).fill()
        }

        // Visible tick marks
        srgbColor(128 / 255, 152 / 255, 184 / 255).setStroke()
        for i in 0...4 {
            let tx = padX + (CGFloat(i) / 4.0) * trackW
            let p = NSBezierPath()
            p.lineWidth = 1.1
            p.move(to: CGPoint(x: tx, y: trackY + 6))
            p.line(to: CGPoint(x: tx, y: (i == 0 || i == 4) ? trackY + 11 : trackY + 9))
            p.stroke()
        }

        // Thumb
        let r: CGFloat = dragging ? 7.2 : (hovering ? 6.8 : 6.2)
        let glowAlpha: CGFloat = (dragging || hovering) ? 0.30 : 0.14
        srgbColor(110 / 255, 185 / 255, 255 / 255, glowAlpha).setFill()
        NSBezierPath(ovalIn: CGRect(x: thumbX - r - 2.5, y: trackY - r - 2.5, width: (r + 2.5) * 2, height: (r + 2.5) * 2)).fill()

        let thumbRect = CGRect(x: thumbX - r, y: trackY - r, width: r * 2, height: r * 2)
        srgbColor(236 / 255, 246 / 255, 1).setFill()
        NSBezierPath(ovalIn: thumbRect).fill()
        srgbColor(58 / 255, 138 / 255, 232 / 255).setStroke()
        let border = NSBezierPath(ovalIn: thumbRect)
        border.lineWidth = 1.8
        border.stroke()

        // Min & max limit labels
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 10),
            .foregroundColor: srgbColor(158 / 255, 182 / 255, 212 / 255)
        ]
        if !minLabel.isEmpty {
            (minLabel as NSString).draw(at: CGPoint(x: padX - 4, y: trackY + 12), withAttributes: attrs)
        }
        if !maxLabel.isEmpty {
            let sz = (maxLabel as NSString).size(withAttributes: attrs)
            (maxLabel as NSString).draw(at: CGPoint(x: max(padX, bounds.width - padX + 4 - sz.width), y: trackY + 12), withAttributes: attrs)
        }
    }
}

private final class SnowmanPreviewNSView: NSView {
    private var animTime: Float = 0
    private var timer: Timer?
    var lightBackground = false { didSet { needsDisplay = true } }

    override var isFlipped: Bool { true }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        if window != nil && timer == nil {
            timer = Timer.scheduledTimer(withTimeInterval: 0.04, repeats: true) { [weak self] _ in
                guard let self = self else { return }
                self.animTime += 0.04
                self.needsDisplay = true
            }
        } else if window == nil {
            timer?.invalidate()
            timer = nil
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        let bg = lightBackground
            ? srgbCG(245 / 255, 247 / 255, 250 / 255)
            : srgbCG(26 / 255, 33 / 255, 46 / 255)
        ctx.setFillColor(bg)
        ctx.fill(bounds)

        // Snow ground strip
        ctx.setFillColor(srgbCG(240 / 255, 246 / 255, 1))
        ctx.fill(CGRect(x: 0, y: 174, width: bounds.width, height: 34))
        ctx.setStrokeColor(srgbCG(162 / 255, 190 / 255, 220 / 255))
        ctx.setLineWidth(1.2)
        ctx.move(to: CGPoint(x: 0, y: 174))
        ctx.addLine(to: CGPoint(x: bounds.width, y: 174))
        ctx.strokePath()

        let style = SnowmanController.buildPreviewStyle(SnowSettings.shared)
        SnowmanPainter.paint(
            in: ctx,
            anchorX: bounds.width * 0.5,
            anchorBaseY: 182,
            scale: 1.45,
            animTime: animTime,
            nearMouse: true,
            fadeAlpha: 1,
            style: style
        )
    }
}

private final class GarlandPreviewNSView: NSView {
    private var animTime: Double = 0
    private var timer: Timer?

    override var isFlipped: Bool { true }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        if window != nil && timer == nil {
            timer = Timer.scheduledTimer(withTimeInterval: 0.04, repeats: true) { [weak self] _ in
                guard let self = self else { return }
                self.animTime += 0.04
                self.needsDisplay = true
            }
        } else if window == nil {
            timer?.invalidate()
            timer = nil
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        ctx.setFillColor(srgbCG(16 / 255, 21 / 255, 30 / 255))
        ctx.fill(bounds)

        let s = SnowSettings.shared
        if !s.garlandEnabled {
            let para = NSMutableParagraphStyle()
            para.alignment = .center
            let attrs: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(ofSize: 12),
                .foregroundColor: srgbColor(130 / 255, 150 / 255, 175 / 255),
                .paragraphStyle: para
            ]
            ("Гирлянда выключена" as NSString).draw(in: CGRect(x: 0, y: (bounds.height - 16) * 0.5, width: bounds.width, height: 20), withAttributes: attrs)
            return
        }

        let palettes: [[(CGFloat, CGFloat, CGFloat)]] = [
            [(1.0, 59/255, 48/255), (1.0, 184/255, 32/255), (40/255, 212/255, 88/255), (58/255, 142/255, 1.0)],
            [(1.0, 210/255, 122/255), (1.0, 229/255, 173/255), (1.0, 192/255, 88/255), (1.0, 238/255, 184/255)],
            [(114/255, 210/255, 1.0), (1.0, 1.0, 1.0), (86/255, 164/255, 1.0), (184/255, 234/255, 1.0)],
            [(1.0, 70/255, 184/255), (54/255, 236/255, 1.0), (158/255, 1.0, 60/255), (1.0, 210/255, 60/255)]
        ]
        let customHex = s.garlandCustomColorHex
        let custRgb = (
            CGFloat((customHex >> 16) & 0xFF) / 255.0,
            CGFloat((customHex >> 8) & 0xFF) / 255.0,
            CGFloat(customHex & 0xFF) / 255.0
        )

        let w = bounds.width
        let bulbs = 11
        let step = w / CGFloat(bulbs)
        let archW = step * 4.0
        let bright = CGFloat(s.garlandBrightness / 100.0)

        ctx.setStrokeColor(srgbCG(32 / 255, 46 / 255, 40 / 255, 0.9))
        ctx.setLineWidth(2.2)
        for i in 0...120 {
            let px = CGFloat(i) * w / 120.0
            let u = px.truncatingRemainder(dividingBy: archW) / archW
            let py = 6.0 + 13.0 * sin(u * .pi)
            if i == 0 {
                ctx.move(to: CGPoint(x: px, y: py))
            } else {
                ctx.addLine(to: CGPoint(x: px, y: py))
            }
        }
        ctx.strokePath()

        for i in 0..<bulbs {
            let bx = (CGFloat(i) + 0.5) * step
            let u = bx.truncatingRemainder(dividingBy: archW) / archW
            let wy = 6.0 + 13.0 * sin(u * .pi)
            let level = CGFloat(GarlandRenderer.computeBulbBrightness(index: i, effectMode: s.garlandEffectMode, t: animTime))
            let rgb = (s.garlandColorMode >= 0 && s.garlandColorMode < palettes.count)
                ? palettes[s.garlandColorMode][i & 3]
                : custRgb

            ctx.setFillColor(srgbCG(40 / 255, 54 / 255, 48 / 255))
            ctx.fill(CGRect(x: bx - 2.5, y: wy, width: 5, height: 7))

            let cy = wy + 13.0
            let ha = min(0.7, max(0.0, level * bright * 0.45))
            ctx.setFillColor(srgbCG(rgb.0, rgb.1, rgb.2, ha))
            ctx.fillEllipse(in: CGRect(x: bx - 16, y: cy - 16, width: 32, height: 32))

            let ba = min(1.0, max(0.28, 0.3 + 0.7 * level))
            ctx.setFillColor(srgbCG(rgb.0, rgb.1, rgb.2, ba))
            ctx.fillEllipse(in: CGRect(x: bx - 5.5, y: cy - 6.5, width: 11, height: 13))

            ctx.setFillColor(srgbCG(1, 1, 1, min(0.9, ba)))
            ctx.fillEllipse(in: CGRect(x: bx - 2.5, y: cy - 3.5, width: 5, height: 5))
        }
    }
}

private final class CursorPreviewNSView: NSView {
    private struct Stamp {
        var x: CGFloat
        var y: CGFloat
        var kind: TrailParticleKind
        var variant: UInt8
        var alpha: CGFloat
    }

    private var timer: Timer?
    private var animTime: Double = 0
    private var trackingAreaRef: NSTrackingArea?
    private var hoverPoint: NSPoint?

    private var cachedSpriteKey = ""
    private var cachedImages: [Int: NSImage] = [:]

    override var isFlipped: Bool { true }

    override func resetCursorRects() {
        super.resetCursorRects()
        if let c = CursorTrackingManager.arrowCursor() {
            addCursorRect(bounds, cursor: c)
        }
    }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let ta = trackingAreaRef { removeTrackingArea(ta) }
        let ta = NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .mouseMoved, .activeAlways, .inVisibleRect], owner: self, userInfo: nil)
        addTrackingArea(ta)
        trackingAreaRef = ta
    }

    override func mouseMoved(with event: NSEvent) {
        hoverPoint = convert(event.locationInWindow, from: nil)
        needsDisplay = true
    }

    override func mouseExited(with event: NSEvent) {
        hoverPoint = nil
        needsDisplay = true
    }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        if window != nil && timer == nil {
            timer = Timer.scheduledTimer(withTimeInterval: 0.04, repeats: true) { [weak self] _ in
                guard let self = self, !self.isHiddenOrHasHiddenAncestor else { return }
                self.animTime += 0.04
                self.needsDisplay = true
            }
        } else if window == nil {
            timer?.invalidate()
            timer = nil
        }
    }

    func invalidateCache() {
        cachedSpriteKey = ""
        cachedImages.removeAll()
        needsDisplay = true
    }

    private func previewSpriteImage(kind: TrailParticleKind, variant: UInt8, settings s: SnowSettings) -> NSImage? {
        TrailSpriteCache.ensureBuilt(s)
        let res = TrailSpriteCache.resolvePalette(s)
        let key = "\(s.cursorTrailStyle)|\(s.activeTrailUseCustom() ? 1 : 0)|\(s.activeTrailTheme())|\(res.palette4[0])|\(res.palette4[1])|\(res.palette4[2])|\(res.palette4[3])|\(s.cursorTrailSizePercent)"
        if key != cachedSpriteKey {
            cachedSpriteKey = key
            cachedImages.removeAll()
        }

        let k = kind.rawValue * 4 + Int(variant & 3)
        if let cached = cachedImages[k] {
            return cached
        }
        guard let sp = TrailSpriteCache.getSprite(kind: kind, variant: variant) else { return nil }
        var px = sp.pixels
        let cs = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
        let bitmapInfo = CGBitmapInfo.byteOrder32Little.rawValue | CGImageAlphaInfo.premultipliedFirst.rawValue
        if let ctx = CGContext(
            data: &px,
            width: sp.size,
            height: sp.size,
            bitsPerComponent: 8,
            bytesPerRow: sp.size * 4,
            space: cs,
            bitmapInfo: bitmapInfo
        ), let cgImg = ctx.makeImage() {
            let img = NSImage(cgImage: cgImg, size: NSSize(width: sp.size, height: sp.size))
            cachedImages[k] = img
            return img
        }
        return nil
    }

    private static func pickPreviewKind(style: Int, seq: Int) -> TrailParticleKind {
        switch style {
        case 0: return .bulb
        case 1: return .candyCane
        case 2:
            let c = seq % 3
            return c == 0 ? .cookieMan : (c == 1 ? .cookieStar : .cookieTree)
        case 3: return .snowflake
        case 4: return .sparkle
        case 5: return .ornament
        default:
            switch seq % 8 {
            case 0: return .bulb
            case 1: return .candyCane
            case 2: return .cookieMan
            case 3: return .ornament
            case 4: return .sparkle
            case 5: return .cookieStar
            case 6: return .snowflake
            default: return .cookieTree
            }
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        let s = SnowSettings.shared
        let halfW = bounds.width * 0.5

        ctx.setFillColor(srgbCG(16 / 255, 21 / 255, 30 / 255))
        ctx.fill(CGRect(x: 0, y: 0, width: halfW, height: bounds.height))

        ctx.setFillColor(srgbCG(234 / 255, 241 / 255, 249 / 255))
        ctx.fill(CGRect(x: halfW, y: 0, width: bounds.width - halfW, height: bounds.height))

        ctx.setStrokeColor(srgbCG(54 / 255, 70 / 255, 96 / 255))
        ctx.setLineWidth(1)
        ctx.move(to: CGPoint(x: halfW, y: 0))
        ctx.addLine(to: CGPoint(x: halfW, y: bounds.height))
        ctx.strokePath()

        let darkLblAttrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 10),
            .foregroundColor: srgbColor(140 / 255, 162 / 255, 194 / 255)
        ]
        let lightLblAttrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 10),
            .foregroundColor: srgbColor(72 / 255, 96 / 255, 128 / 255)
        ]
        ("Тёмный фон" as NSString).draw(at: CGPoint(x: 8, y: 6), withAttributes: darkLblAttrs)
        ("Светлый фон" as NSString).draw(at: CGPoint(x: halfW + 8, y: 6), withAttributes: lightLblAttrs)

        if s.cursorTrailEnabled {
            let count = 14
            var stamps: [Stamp] = []
            stamps.reserveCapacity(count)

            let headPhase = animTime * 2.1
            let rx = bounds.width * 0.36
            let ry = bounds.height * 0.25
            let centerX = bounds.width * 0.5
            let centerY = bounds.height * 0.56

            for idx in 0..<count {
                let frac = Double(idx) / Double(count - 1)
                let ph = headPhase - (1.0 - frac) * 1.45
                let px = centerX + CGFloat(sin(ph)) * rx
                let py = centerY + CGFloat(sin(ph * 2.0)) * ry * 0.65
                let absSeq = max(0, Int(floor(ph * 4.5)) + idx)
                let kind = Self.pickPreviewKind(style: s.cursorTrailStyle, seq: absSeq)
                let variant: UInt8 = s.cursorTrailRandomOrderEnabled
                    ? UInt8(((absSeq * 7 + 3) % 4 + 4) % 4)
                    : UInt8(absSeq & 3)
                let alpha = CGFloat(0.25 + 0.75 * frac)
                stamps.append(Stamp(x: px, y: py, kind: kind, variant: variant, alpha: alpha))
            }

            if s.cursorTrailStyle == 0 {
                ctx.saveGState()
                ctx.setLineWidth(1.6)
                for i in 1..<stamps.count {
                    let a = min(stamps[i - 1].alpha, stamps[i].alpha) * 0.78
                    ctx.setStrokeColor(srgbCG(34 / 255, 96 / 255, 56 / 255, a))
                    ctx.move(to: CGPoint(x: stamps[i - 1].x, y: stamps[i - 1].y))
                    ctx.addLine(to: CGPoint(x: stamps[i].x, y: stamps[i].y))
                    ctx.strokePath()
                }
                ctx.restoreGState()
            }

            for st in stamps {
                if let img = previewSpriteImage(kind: st.kind, variant: st.variant, settings: s) {
                    let drawSz = max(12.0, min(28.0, img.size.width * 0.76))
                    let r = NSRect(x: st.x - drawSz * 0.5, y: st.y - drawSz * 0.5, width: drawSz, height: drawSz)
                    img.draw(in: r, from: .zero, operation: .sourceOver, fraction: st.alpha)
                }
            }
        }

        let curSz = max(24, min(46, s.cursorSizePx))
        let img = CursorEngine.shared.renderPreviewImage(for: s, size: curSz)
        let leftRect = NSRect(x: halfW * 0.5 - CGFloat(curSz) * 0.5, y: bounds.height * 0.54 - CGFloat(curSz) * 0.45, width: CGFloat(curSz), height: CGFloat(curSz))
        let rightRect = NSRect(x: halfW + halfW * 0.5 - CGFloat(curSz) * 0.5, y: bounds.height * 0.54 - CGFloat(curSz) * 0.45, width: CGFloat(curSz), height: CGFloat(curSz))
        img.draw(in: leftRect, from: .zero, operation: .sourceOver, fraction: 1.0)
        img.draw(in: rightRect, from: .zero, operation: .sourceOver, fraction: 1.0)
    }
}

// MARK: - Main Settings Window Controller (100% Pure AppKit, macOS 10.13+)

final class SettingsWindowController: NSWindowController, NSTextFieldDelegate {
    private let settings = SnowSettings.shared
    private let onSpawnSnowman: () -> Void
    private let onQuitApp: () -> Void
    private let getTelemetry: () -> TelemetrySnapshot
    private let onRestartForUpdate: () -> Void

    private var telemetryTimer: Timer?
    private var suppressUI = false
    private var pendingUpdate: UpdateInfo?
    private var isUpdateBusy = false

    private var tabButtons: [FlatButton] = []
    private var pages: [NSView] = []
    private var selectedTab = 0
    private var btnToggleSnow: FlatButton!
    private var lblSnowStatus: NSTextField!
    private var dirtyRecovered = false

    // Tab 1 controls
    private var slDensity: ModernSliderView!
    private var tfDensity: NSTextField!
    private var slSize: ModernSliderView!
    private var lblSizeVal: NSTextField!
    private var slSpeed: ModernSliderView!
    private var lblSpeedVal: NSTextField!
    private var slWind: ModernSliderView!
    private var lblWindVal: NSTextField!
    private var slTurb: ModernSliderView!
    private var lblTurbVal: NSTextField!
    private var slWinPile: ModernSliderView!
    private var lblWinPileVal: NSTextField!
    private var slBotPile: ModernSliderView!
    private var lblBotPileVal: NSTextField!
    private var chkWindows: NSButton!
    private var chkBottom: NSButton!
    private var chkMouse: NSButton!
    private var chkFullscreen: NSButton!

    // Tab 2 controls
    private var tfFps: NSTextField!
    private var chkUncapped: NSButton!
    private var tfMem: NSTextField!
    private var slMem: ModernSliderView!
    private var lblMemVal: NSTextField!
    private var lblMemDetails: NSTextField!
    private var lblTelemetry: NSTextField!

    // Tab 3 (Garland) controls
    private var garlandPreviewView: GarlandPreviewNSView!
    private var chkGarlandEnabled: NSButton!
    private var popGarlandEffect: NSPopUpButton!
    private var popGarlandColor: NSPopUpButton!
    private var wellGarlandColor: NSColorWell!
    private var slGarlandBright: ModernSliderView!
    private var lblGarlandBrightVal: NSTextField!
    private var chkGarlandAutoRes: NSButton!
    private var popGarlandResPreset: NSPopUpButton!
    private var tfGarlandW: NSTextField!
    private var tfGarlandH: NSTextField!
    private var lblGarlandResInfo: NSTextField!

    // Tab 4 (Snowman) controls
    private var previewView: SnowmanPreviewNSView!
    private var btnPreviewBg: FlatButton!
    private var chkSnowman: NSButton!
    private var popHatMode: NSPopUpButton!
    private var chkRandomColors: NSButton!
    private var wellHat: NSColorWell!
    private var wellScarf: NSColorWell!
    private var wellStripe: NSColorWell!
    private var tfMinSec: NSTextField!
    private var tfMaxSec: NSTextField!
    private var tfLifeSec: NSTextField!

    // Tab 5 (Cursor & Trail) controls
    private var cursorPreviewView: CursorPreviewNSView!
    private var chkCursorThemeEnabled: NSButton!
    private var chkCursorReplaceHand: NSButton!
    private var chkCursorRandomEnabled: NSButton!
    private var popCursorKind: NSPopUpButton!
    private var popCursorTheme: NSPopUpButton!
    private var slCursorSize: ModernSliderView!
    private var lblCursorSizeVal: NSTextField!
    private var pnlCursorShapeBox: NSView!
    private var btnCursorCustomize: FlatButton!
    private var pnlCursorCustom: NSView!
    private var lblCursorHintBox: NSTextField!
    private var wellCursorPrim: NSColorWell!
    private var wellCursorAcc: NSColorWell!
    private var popCursorDecor: NSPopUpButton!
    private var pnlCursorFile: NSView!
    private var lblCursorFileName: NSTextField!
    private var popCursorHotspot: NSPopUpButton!
    private var isCursorCustomOpen = false

    private var chkTrailEnabled: NSButton!
    private var chkTrailRandomColors: NSButton!
    private var chkTrailRandomOrder: NSButton!
    private var popTrailStyle: NSPopUpButton!
    private var popTrailTheme: NSPopUpButton!
    private var btnTrailCustomMode: FlatButton!
    private var pnlTrailThemeSwatches: NSView!
    private var lblTrailPaletteTitle: NSTextField!
    private var trailSwatchBoxes: [FlippedView] = []
    private var pnlTrailCustomColors: NSView!
    private var wellTrail1: NSColorWell!
    private var wellTrail2: NSColorWell!
    private var wellTrail3: NSColorWell!
    private var wellTrail4: NSColorWell!
    private var slTrailSize: ModernSliderView!
    private var lblTrailSizeVal: NSTextField!
    private var slTrailLength: ModernSliderView!
    private var lblTrailLengthVal: NSTextField!
    private var slTrailDensity: ModernSliderView!
    private var lblTrailDensityVal: NSTextField!
    private var isTrailCustomOpen = false

    // Tab 6 (Updates) controls
    private var chkAutoCheckUpdates: NSButton!
    private var chkAutoInstallUpdates: NSButton!
    private var tfUpdateSource: NSTextField!
    private var lblUpdateStatus: NSTextField!
    private var pbUpdate: NSProgressIndicator!
    private var btnCheckUpdates: FlatButton!
    private var btnDownloadUpdate: FlatButton!

    private let bgMain = srgbColor(22 / 255, 28 / 255, 38 / 255)
    private let bgDark = srgbColor(16 / 255, 21 / 255, 30 / 255)
    private let textMain = srgbColor(236 / 255, 242 / 255, 250 / 255)
    private let textSub = srgbColor(162 / 255, 192 / 255, 224 / 255)
    private let accentBlue = srgbColor(145 / 255, 195 / 255, 250 / 255)

    init(
        onSpawnSnowman: @escaping () -> Void,
        onQuitApp: @escaping () -> Void,
        getTelemetry: @escaping () -> TelemetrySnapshot,
        onRestartForUpdate: @escaping () -> Void = {}
    ) {
        self.onSpawnSnowman = onSpawnSnowman
        self.onQuitApp = onQuitApp
        self.getTelemetry = getTelemetry
        self.onRestartForUpdate = onRestartForUpdate

        let win = NSWindow(
            contentRect: CGRect(x: 0, y: 0, width: 620, height: 655),
            styleMask: [.titled, .closable, .miniaturizable],
            backing: .buffered,
            defer: false
        )
        win.title = "Настройки — DesktopSnow"
        win.isReleasedWhenClosed = false
        win.backgroundColor = bgMain
        if #available(macOS 10.14, *) {
            win.appearance = NSAppearance(named: .darkAqua)
        }

        super.init(window: win)
        buildUI()
        loadValues()
        selectTab(0)
        win.center()
    }

    func isMouseInsideWindow() -> Bool {
        guard let win = window, win.isVisible else { return false }
        return win.frame.contains(NSEvent.mouseLocation)
    }

    func refreshCursorThemes() {
        cursorPreviewView?.invalidateCache()
        invalidateCursorRectsRecursively(window?.contentView)
    }

    private func invalidateCursorRectsRecursively(_ view: NSView?) {
        guard let v = view, let win = window else { return }
        win.invalidateCursorRects(for: v)
        for sub in v.subviews {
            invalidateCursorRectsRecursively(sub)
        }
    }

    required init?(coder: NSCoder) { nil }

    func showAndFocus(tabIndex: Int? = nil, triggerUpdateCheck: Bool = false, knownUpdate: UpdateInfo? = nil) {
        loadValues()
        if telemetryTimer == nil {
            telemetryTimer = Timer.scheduledTimer(withTimeInterval: 0.5, repeats: true) { [weak self] _ in
                self?.refreshTelemetry()
            }
        }
        if let idx = tabIndex {
            selectTab(idx)
        }
        refreshTelemetry()
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
        if let known = knownUpdate {
            showFoundUpdate(known)
        } else if triggerUpdateCheck {
            startUpdateCheck()
        }
    }

    private func buildUI() {
        guard let win = window else { return }
        let root = FlippedView(frame: CGRect(x: 0, y: 0, width: 620, height: 655))
        root.applyArrowCursor = true
        root.wantsLayer = true
        root.layer?.backgroundColor = bgMain.cgColor
        win.contentView = root

        // Top tab bar
        let tabBar = FlippedView(frame: CGRect(x: 0, y: 0, width: 620, height: 48))
        tabBar.wantsLayer = true
        tabBar.layer?.backgroundColor = bgDark.cgColor
        root.addSubview(tabBar)

        let titles = ["Снег и физика", "FPS и память", "Гирлянда", "Снеговик", "Курсор", "Обновления"]
        let tabRects: [CGRect] = [
            CGRect(x: 12, y: 9, width: 114, height: 30),
            CGRect(x: 131, y: 9, width: 104, height: 30),
            CGRect(x: 240, y: 9, width: 84, height: 30),
            CGRect(x: 329, y: 9, width: 86, height: 30),
            CGRect(x: 420, y: 9, width: 82, height: 30),
            CGRect(x: 507, y: 9, width: 101, height: 30)
        ]
        for (i, title) in titles.enumerated() {
            let b = FlatButton(frame: tabRects[i])
            b.title = title
            b.labelFont = NSFont.systemFont(ofSize: 12)
            b.tag = i
            b.target = self
            b.action = #selector(tabTapped(_:))
            tabBar.addSubview(b)
            tabButtons.append(b)
        }

        // Global Snow Start/Pause bar (always visible across all tabs)
        let snowBar = FlippedView(frame: CGRect(x: 0, y: 48, width: 620, height: 40))
        snowBar.wantsLayer = true
        snowBar.layer?.backgroundColor = srgbCG(19 / 255, 25 / 255, 36 / 255)
        root.addSubview(snowBar)

        btnToggleSnow = FlatButton(frame: CGRect(x: 14, y: 5, width: 168, height: 30))
        btnToggleSnow.labelFont = NSFont.boldSystemFont(ofSize: 12)
        btnToggleSnow.target = self
        btnToggleSnow.action = #selector(toggleSnowTapped)
        snowBar.addSubview(btnToggleSnow)

        lblSnowStatus = makeLabel("", frame: CGRect(x: 192, y: 11, width: 414, height: 18), size: 11.5, color: textSub)
        snowBar.addSubview(lblSnowStatus)

        let snowSep = FlippedView(frame: CGRect(x: 0, y: 39, width: 620, height: 1))
        snowSep.wantsLayer = true
        snowSep.layer?.backgroundColor = srgbCG(38 / 255, 48 / 255, 66 / 255)
        snowBar.addSubview(snowSep)

        // Pages
        let pageRect = CGRect(x: 0, y: 88, width: 620, height: 513)
        let p0 = FlippedView(frame: pageRect)
        let p1 = FlippedView(frame: pageRect)
        let p2 = FlippedView(frame: pageRect)
        let p3 = FlippedView(frame: pageRect)
        let p4 = FlippedView(frame: pageRect)
        let p5 = FlippedView(frame: pageRect)
        buildSnowPage(p0)
        buildPerfPage(p1)
        buildGarlandPage(p2)
        buildSnowmanPage(p3)
        buildCursorPage(p4)
        buildUpdatesPage(p5)
        root.addSubview(p0)
        root.addSubview(p1)
        root.addSubview(p2)
        root.addSubview(p3)
        root.addSubview(p4)
        root.addSubview(p5)
        pages = [p0, p1, p2, p3, p4, p5]

        // Footer
        let footer = FlippedView(frame: CGRect(x: 0, y: 601, width: 620, height: 54))
        footer.wantsLayer = true
        footer.layer?.backgroundColor = srgbCG(18 / 255, 23 / 255, 33 / 255)
        root.addSubview(footer)

        let btnQuit = FlatButton(frame: CGRect(x: 14, y: 12, width: 150, height: 30))
        btnQuit.title = "Выйти из программы"
        btnQuit.fillColor = srgbColor(88 / 255, 36 / 255, 46 / 255)
        btnQuit.strokeColor = srgbColor(132 / 255, 58 / 255, 70 / 255)
        btnQuit.labelFont = NSFont.systemFont(ofSize: 12)
        btnQuit.target = self
        btnQuit.action = #selector(quitTapped)
        footer.addSubview(btnQuit)

        let hint = makeLabel("Применяется сразу.\nСнег идёт и без окна", frame: CGRect(x: 172, y: 9, width: 216, height: 36), size: 10.5, color: srgbColor(135 / 255, 175 / 255, 215 / 255))
        footer.addSubview(hint)

        let btnReset = FlatButton(frame: CGRect(x: 402, y: 12, width: 96, height: 30))
        btnReset.title = "Сбросить"
        btnReset.target = self
        btnReset.action = #selector(resetTapped)
        footer.addSubview(btnReset)

        let btnClose = FlatButton(frame: CGRect(x: 506, y: 12, width: 100, height: 30))
        btnClose.title = "Закрыть"
        btnClose.fillColor = srgbColor(46 / 255, 124 / 255, 212 / 255)
        btnClose.strokeColor = srgbColor(76 / 255, 148 / 255, 232 / 255)
        btnClose.target = self
        btnClose.action = #selector(closeTapped)
        footer.addSubview(btnClose)
    }

    private func buildSnowPage(_ p: NSView) {
        var y: CGFloat = 14
        addHeader(p, "Параметры снегопада", y: &y)

        p.addSubview(makeLabel("Количество снежинок (%):", frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        slDensity = ModernSliderView(frame: CGRect(x: 215, y: y, width: 214, height: 36))
        slDensity.minimum = 10; slDensity.maximum = 500; slDensity.step = 10
        slDensity.minLabel = "10%"; slDensity.maxLabel = "500%"
        slDensity.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            self.suppressUI = true
            self.tfDensity.stringValue = "\(Int(v.rounded()))"
            self.suppressUI = false
            self.settings.density = v
            self.settings.notifyChanged()
        }
        p.addSubview(slDensity)

        tfDensity = makeField(frame: CGRect(x: 438, y: y + 2, width: 72, height: 24))
        p.addSubview(tfDensity)
        y += 42

        (slSize, lblSizeVal) = addSliderRow(p, "Размер падающего снега:", min: 0.4, max: 3.0, step: 0.1, minLbl: "0.4x", maxLbl: "3.0x", y: &y) { [weak self] v in
            self?.settings.flakeSize = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slSpeed, lblSpeedVal) = addSliderRow(p, "Скорость падения:", min: 0.3, max: 2.5, step: 0.1, minLbl: "0.3x", maxLbl: "2.5x", y: &y) { [weak self] v in
            self?.settings.fallSpeed = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slWind, lblWindVal) = addSliderRow(p, "Сила ветра:", min: 0.0, max: 3.0, step: 0.1, minLbl: "0.0x", maxLbl: "3.0x", y: &y) { [weak self] v in
            self?.settings.wind = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slTurb, lblTurbVal) = addSliderRow(p, "Динамичность и порывы:", min: 0.0, max: 3.0, step: 0.1, minLbl: "0.0x", maxLbl: "3.0x", y: &y) { [weak self] v in
            self?.settings.turbulence = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slWinPile, lblWinPileVal) = addSliderRow(p, "Макс. сугроб (окна):", min: 4, max: 32, step: 1, minLbl: "4 px", maxLbl: "32 px", y: &y) { [weak self] v in
            self?.settings.maxWindowPile = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slBotPile, lblBotPileVal) = addSliderRow(p, "Макс. сугроб (Dock / низ):", min: 6, max: 40, step: 1, minLbl: "6 px", maxLbl: "40 px", y: &y) { [weak self] v in
            self?.settings.maxBottomPile = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }

        y += 8
        addHeader(p, "Взаимодействие", y: &y)
        chkWindows = addCheckbox(p, "Снег остаётся на окнах и программах", y: &y, action: #selector(checkboxChanged))
        chkBottom = addCheckbox(p, "Снег остаётся у Dock и внизу экрана", y: &y, action: #selector(checkboxChanged))
        chkMouse = addCheckbox(p, "Снежинки закручиваются от курсора", y: &y, action: #selector(checkboxChanged))
        chkFullscreen = addCheckbox(p, "Пауза в полноэкранных играх и видео", y: &y, action: #selector(checkboxChanged))
    }

    private func buildPerfPage(_ p: NSView) {
        var y: CGFloat = 14
        addHeader(p, "Частота кадров (FPS)", y: &y)

        p.addSubview(makeLabel("Целевой FPS:", frame: CGRect(x: 18, y: y + 4, width: 170, height: 20), size: 12.5, color: textMain))
        tfFps = makeField(frame: CGRect(x: 205, y: y + 1, width: 78, height: 24))
        p.addSubview(tfFps)

        let presets = [30, 60, 120, 144, 240]
        for (idx, fps) in presets.enumerated() {
            let chip = FlatButton(frame: CGRect(x: CGFloat(294 + idx * 43), y: y + 1, width: 39, height: 24))
            chip.title = "\(fps)"
            chip.tag = fps
            chip.labelFont = NSFont.systemFont(ofSize: 11.5)
            chip.fillColor = srgbColor(36 / 255, 45 / 255, 60 / 255)
            chip.target = self
            chip.action = #selector(fpsChipTapped(_:))
            p.addSubview(chip)
        }
        y += 34

        chkUncapped = addCheckbox(p, "Не ограничивать FPS (максимально возможная частота)", y: &y, action: #selector(checkboxChanged))
        p.addSubview(makeLabel("Можно ввести любое значение FPS или снять лимит полностью.", frame: CGRect(x: 20, y: y, width: 490, height: 18), size: 11, color: srgbColor(145 / 255, 165 / 255, 192 / 255)))
        y += 28

        let btnOldMac = FlatButton(frame: CGRect(x: 18, y: y, width: 320, height: 28))
        btnOldMac.title = "Экономный режим для старых Mac (30 FPS / 64 МБ)"
        btnOldMac.fillColor = srgbColor(38 / 255, 62 / 255, 92 / 255)
        btnOldMac.labelFont = NSFont.systemFont(ofSize: 11.8)
        btnOldMac.target = self
        btnOldMac.action = #selector(lowSpecPresetTapped)
        p.addSubview(btnOldMac)
        y += 42

        addHeader(p, "Оперативная память (RAM) и буферы", y: &y)

        p.addSubview(makeLabel("Бюджет памяти (МБ):", frame: CGRect(x: 18, y: y + 4, width: 175, height: 20), size: 12.5, color: textMain))
        tfMem = makeField(frame: CGRect(x: 205, y: y + 1, width: 78, height: 24))
        p.addSubview(tfMem)

        let memPresets = [64, 128, 256, 512, 1024]
        for (idx, mb) in memPresets.enumerated() {
            let chip = FlatButton(frame: CGRect(x: CGFloat(294 + idx * 46), y: y + 1, width: 42, height: 24))
            chip.title = "\(mb)"
            chip.tag = mb
            chip.labelFont = NSFont.systemFont(ofSize: 11.5)
            chip.fillColor = srgbColor(36 / 255, 45 / 255, 60 / 255)
            chip.target = self
            chip.action = #selector(memChipTapped(_:))
            p.addSubview(chip)
        }
        y += 32

        p.addSubview(makeLabel("Ползунок RAM:", frame: CGRect(x: 18, y: y + 4, width: 175, height: 20), size: 12, color: textSub))
        slMem = ModernSliderView(frame: CGRect(x: 205, y: y, width: 292, height: 36))
        slMem.minimum = 64; slMem.maximum = 1024; slMem.step = 16
        slMem.minLabel = "64 МБ"; slMem.maxLabel = "1024 МБ"
        slMem.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            self.settings.memoryBudgetMb = v
            self.suppressUI = true
            self.tfMem.stringValue = "\(Int(v.rounded()))"
            self.suppressUI = false
            self.refreshLabels()
            self.settings.notifyChanged()
        }
        p.addSubview(slMem)

        lblMemVal = makeLabel("", frame: CGRect(x: 504, y: y + 4, width: 82, height: 20), size: 12.5, color: textSub)
        lblMemVal.alignment = .right
        p.addSubview(lblMemVal)
        y += 40

        lblMemDetails = makeLabel("", frame: CGRect(x: 20, y: y + 2, width: 572, height: 22), size: 11.5, color: textSub)
        p.addSubview(lblMemDetails)
        y += 32

        addHeader(p, "Мониторинг в реальном времени", y: &y)

        let telBox = FlippedView(frame: CGRect(x: 18, y: y, width: 584, height: 70))
        telBox.wantsLayer = true
        telBox.layer?.backgroundColor = bgDark.cgColor
        telBox.layer?.cornerRadius = 6
        p.addSubview(telBox)

        lblTelemetry = makeLabel("", frame: CGRect(x: 14, y: 12, width: 556, height: 46), size: 12.5, color: srgbColor(185 / 255, 225 / 255, 255 / 255))
        lblTelemetry.font = NSFont.userFixedPitchFont(ofSize: 12.5) ?? NSFont.systemFont(ofSize: 12.5)
        telBox.addSubview(lblTelemetry)
    }

    private func buildGarlandPage(_ p: NSView) {
        var y: CGFloat = 14
        addHeader(p, "Гирлянда наверху экрана", y: &y)

        chkGarlandEnabled = addCheckbox(p, "Показывать праздничную гирлянду наверху экрана", y: &y, action: #selector(checkboxChanged))

        garlandPreviewView = GarlandPreviewNSView(frame: CGRect(x: 18, y: y, width: 584, height: 64))
        garlandPreviewView.wantsLayer = true
        garlandPreviewView.layer?.cornerRadius = 5
        garlandPreviewView.layer?.borderWidth = 1
        garlandPreviewView.layer?.borderColor = srgbCG(46 / 255, 58 / 255, 78 / 255)
        p.addSubview(garlandPreviewView)
        y += 76

        p.addSubview(makeLabel("Режим свечения:", frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        popGarlandEffect = NSPopUpButton(frame: CGRect(x: 222, y: y, width: 320, height: 26), pullsDown: false)
        popGarlandEffect.addItems(withTitles: [
            "Постоянное мягкое свечение",
            "Мягкое переливание",
            "Бегущие огоньки",
            "Волна яркости",
            "Искристое мерцание"
        ])
        popGarlandEffect.target = self
        popGarlandEffect.action = #selector(garlandEffectChanged)
        p.addSubview(popGarlandEffect)
        y += 32

        p.addSubview(makeLabel("Цвет лампочек:", frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        popGarlandColor = NSPopUpButton(frame: CGRect(x: 222, y: y, width: 320, height: 26), pullsDown: false)
        popGarlandColor.addItems(withTitles: [
            "Разноцветная (Классика)",
            "Тёплый белый (Уют)",
            "Холодная зима (Лёд)",
            "Праздничный неон",
            "Свой цвет"
        ])
        popGarlandColor.target = self
        popGarlandColor.action = #selector(garlandColorModeChanged)
        p.addSubview(popGarlandColor)
        y += 34

        p.addSubview(makeLabel("Свой цвет:", frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        wellGarlandColor = NSColorWell(frame: CGRect(x: 222, y: y, width: 48, height: 24))
        wellGarlandColor.tag = 4
        wellGarlandColor.target = self
        wellGarlandColor.action = #selector(colorWellChanged(_:))
        p.addSubview(wellGarlandColor)

        let garlandPresets = [0xFFAA3B, 0xFF3B30, 0x28D458, 0x3A8EFF, 0xFF46B8]
        for (i, hex) in garlandPresets.enumerated() {
            let sw = FlatButton(frame: CGRect(x: CGFloat(280 + i * 31), y: y + 1, width: 25, height: 22))
            sw.fillColor = SnowSettings.nsColor(hex: hex)
            sw.strokeColor = srgbColor(120 / 255, 145 / 255, 175 / 255)
            sw.tag = (4 << 24) | hex
            sw.target = self
            sw.action = #selector(swatchTapped(_:))
            p.addSubview(sw)
        }
        y += 34

        (slGarlandBright, lblGarlandBrightVal) = addSliderRow(p, "Яркость свечения:", min: 30, max: 100, step: 5, minLbl: "30%", maxLbl: "100%", y: &y) { [weak self] v in
            self?.settings.garlandBrightness = v
            self?.refreshLabels()
            self?.garlandPreviewView.needsDisplay = true
            self?.settings.notifyChanged()
        }

        y += 4
        addHeader(p, "Подстройка под разрешение экрана", y: &y)

        chkGarlandAutoRes = addCheckbox(p, "Автоматически подстраивать под разрешение монитора", y: &y, action: #selector(checkboxChanged))

        p.addSubview(makeLabel("Пресет разрешения:", frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        popGarlandResPreset = NSPopUpButton(frame: CGRect(x: 222, y: y, width: 320, height: 26), pullsDown: false)
        popGarlandResPreset.addItems(withTitles: [
            "Авто (по монитору)",
            "1280 × 720 (HD)",
            "1366 × 768 (Ноутбук)",
            "1920 × 1080 (Full HD)",
            "2560 × 1440 (2K QHD)",
            "3840 × 2160 (4K UHD)",
            "Своё разрешение"
        ])
        popGarlandResPreset.target = self
        popGarlandResPreset.action = #selector(garlandResPresetChanged)
        p.addSubview(popGarlandResPreset)
        y += 32

        p.addSubview(makeLabel("Разрешение (Ш × В, px):", frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        tfGarlandW = makeField(frame: CGRect(x: 222, y: y, width: 78, height: 24))
        p.addSubview(tfGarlandW)
        p.addSubview(makeLabel("×", frame: CGRect(x: 305, y: y + 4, width: 16, height: 20), size: 12.5, color: textMain))
        tfGarlandH = makeField(frame: CGRect(x: 322, y: y, width: 78, height: 24))
        p.addSubview(tfGarlandH)
        y += 34

        let resBox = FlippedView(frame: CGRect(x: 18, y: y, width: 524, height: 46))
        resBox.wantsLayer = true
        resBox.layer?.backgroundColor = bgDark.cgColor
        resBox.layer?.cornerRadius = 5
        p.addSubview(resBox)

        lblGarlandResInfo = makeLabel("", frame: CGRect(x: 12, y: 6, width: 500, height: 34), size: 11.5, color: textSub)
        resBox.addSubview(lblGarlandResInfo)
    }

    private func buildSnowmanPage(_ p: NSView) {
        let previewBox = FlippedView(frame: CGRect(x: 18, y: 16, width: 168, height: 256))
        previewBox.wantsLayer = true
        previewBox.layer?.backgroundColor = bgDark.cgColor
        previewBox.layer?.cornerRadius = 6
        p.addSubview(previewBox)

        previewView = SnowmanPreviewNSView(frame: CGRect(x: 8, y: 8, width: 152, height: 206))
        previewBox.addSubview(previewView)

        btnPreviewBg = FlatButton(frame: CGRect(x: 8, y: 220, width: 152, height: 28))
        btnPreviewBg.title = "Фон: тёмный"
        btnPreviewBg.labelFont = NSFont.systemFont(ofSize: 11.5)
        btnPreviewBg.target = self
        btnPreviewBg.action = #selector(togglePreviewBg)
        previewBox.addSubview(btnPreviewBg)

        let rx: CGFloat = 202
        var ry: CGFloat = 16

        chkSnowman = makeCheckbox("Показывать случайного снеговика", frame: CGRect(x: rx, y: ry, width: 310, height: 22), action: #selector(checkboxChanged))
        p.addSubview(chkSnowman)
        ry += 30

        p.addSubview(makeLabel("Головной убор:", frame: CGRect(x: rx, y: ry + 4, width: 120, height: 20), size: 12.5, color: textMain))
        popHatMode = NSPopUpButton(frame: CGRect(x: rx + 124, y: ry, width: 184, height: 26), pullsDown: false)
        popHatMode.addItems(withTitles: ["Случайный выбор", "Цилиндр", "Вязаная шапка"])
        popHatMode.target = self
        popHatMode.action = #selector(hatModeChanged)
        p.addSubview(popHatMode)
        ry += 34

        chkRandomColors = makeCheckbox("Случайная палитра при появлении", frame: CGRect(x: rx, y: ry, width: 310, height: 22), action: #selector(checkboxChanged))
        p.addSubview(chkRandomColors)
        ry += 32

        wellHat = addColorRow(p, title: "Цвет цилиндра / шапки:", x: rx, y: &ry, tag: 1,
                              presets: [0x222630, 0x1E3A6E, 0x7E1F32, 0x1F5E4B, 0xE4ECF6])
        wellScarf = addColorRow(p, title: "Цвет шарфа и ленты:", x: rx, y: &ry, tag: 2,
                                presets: [0xD73038, 0x2098A2, 0x306CCD, 0xD89624, 0x9A3EA4])
        wellStripe = addColorRow(p, title: "Цвет полос и отворота:", x: rx, y: &ry, tag: 3,
                                 presets: [0xF8E1C3, 0xFFFFFF, 0xFAD455, 0xA5E4FA, 0x2E3644])

        var ty: CGFloat = 312
        addHeader(p, "Появление на экране", y: &ty)

        p.addSubview(makeLabel("Интервал появления (сек):", frame: CGRect(x: 20, y: ty + 3, width: 195, height: 20), size: 12.5, color: textMain))
        tfMinSec = makeField(frame: CGRect(x: 220, y: ty, width: 68, height: 24))
        p.addSubview(tfMinSec)
        p.addSubview(makeLabel("—", frame: CGRect(x: 294, y: ty + 3, width: 18, height: 20), size: 12.5, color: textMain))
        tfMaxSec = makeField(frame: CGRect(x: 314, y: ty, width: 68, height: 24))
        p.addSubview(tfMaxSec)
        ty += 34

        p.addSubview(makeLabel("Время до таяния без клика (сек):", frame: CGRect(x: 20, y: ty + 3, width: 225, height: 20), size: 12.5, color: textMain))
        tfLifeSec = makeField(frame: CGRect(x: 250, y: ty, width: 74, height: 24))
        p.addSubview(tfLifeSec)
        ty += 42

        let btnSummon = FlatButton(frame: CGRect(x: 18, y: ty, width: 320, height: 32))
        btnSummon.title = "Позвать / обновить снеговика на экране"
        btnSummon.fillColor = srgbColor(40 / 255, 96 / 255, 158 / 255)
        btnSummon.target = self
        btnSummon.action = #selector(summonTapped)
        p.addSubview(btnSummon)
    }

    private func buildCursorPage(_ p: NSView) {
        // Left column: Festive Cursor (x: 16..272, width: 256)
        let lx: CGFloat = 16
        let lw: CGFloat = 256
        var ly: CGFloat = 10

        p.addSubview(makeLabel("Новогодний курсор", frame: CGRect(x: lx, y: ly, width: lw, height: 20), size: 13, bold: true, color: accentBlue))
        ly += 22

        cursorPreviewView = CursorPreviewNSView(frame: CGRect(x: lx, y: ly, width: lw, height: 108))
        cursorPreviewView.wantsLayer = true
        cursorPreviewView.layer?.cornerRadius = 5
        cursorPreviewView.layer?.borderWidth = 1
        cursorPreviewView.layer?.borderColor = srgbCG(46 / 255, 58 / 255, 78 / 255)
        p.addSubview(cursorPreviewView)
        ly += 114

        chkCursorThemeEnabled = makeCheckbox("Заменить курсор (новогодний)", frame: CGRect(x: lx, y: ly, width: lw, height: 20), action: #selector(checkboxChanged))
        p.addSubview(chkCursorThemeEnabled)
        ly += 22

        chkCursorReplaceHand = makeCheckbox("Заменять также курсор «рука»", frame: CGRect(x: lx, y: ly, width: lw, height: 20), action: #selector(checkboxChanged))
        p.addSubview(chkCursorReplaceHand)
        ly += 22

        chkCursorRandomEnabled = makeCheckbox("Случайный курсор", frame: CGRect(x: lx, y: ly, width: lw, height: 20), action: #selector(checkboxChanged))
        p.addSubview(chkCursorRandomEnabled)
        ly += 26

        p.addSubview(makeLabel("Форма:", frame: CGRect(x: lx, y: ly + 3, width: 58, height: 18), size: 12, color: textMain))
        popCursorKind = CursorPopUpButton(frame: CGRect(x: lx + 60, y: ly, width: lw - 60, height: 24), pullsDown: false)
        popCursorKind.addItems(withTitles: [
            "Ледяной кристалл",
            "Шапка Санты",
            "Волшебная палочка",
            "Карамельная трость",
            "Новогодняя ёлочка",
            "Зимняя варежка",
            "Свой файл (.png/.ico/.cur)"
        ])
        popCursorKind.target = self
        popCursorKind.action = #selector(cursorKindChanged)
        p.addSubview(popCursorKind)
        ly += 30

        p.addSubview(makeLabel("Тема:", frame: CGRect(x: lx, y: ly + 3, width: 58, height: 18), size: 12, color: textMain))
        popCursorTheme = CursorPopUpButton(frame: CGRect(x: lx + 60, y: ly, width: lw - 60, height: 24), pullsDown: false)
        popCursorTheme.target = self
        popCursorTheme.action = #selector(cursorThemeChanged)
        p.addSubview(popCursorTheme)
        ly += 30

        p.addSubview(makeLabel("Размер:", frame: CGRect(x: lx, y: ly + 4, width: 56, height: 18), size: 12, color: textMain))
        slCursorSize = ModernSliderView(frame: CGRect(x: lx + 58, y: ly, width: 148, height: 32))
        slCursorSize.minimum = 24; slCursorSize.maximum = 64; slCursorSize.step = 2
        slCursorSize.minLabel = "24"; slCursorSize.maxLabel = "64"
        slCursorSize.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            self.settings.cursorSizePx = Int(v.rounded())
            self.refreshLabels()
            self.cursorPreviewView.needsDisplay = true
            self.refreshCursorThemes()
            self.settings.notifyChanged()
        }
        p.addSubview(slCursorSize)

        lblCursorSizeVal = makeLabel("", frame: CGRect(x: lx + 210, y: ly + 4, width: 46, height: 18), size: 12, color: textSub)
        lblCursorSizeVal.alignment = .right
        p.addSubview(lblCursorSizeVal)
        ly += 36

        pnlCursorShapeBox = FlippedView(frame: CGRect(x: lx, y: ly, width: lw, height: 190))
        p.addSubview(pnlCursorShapeBox)

        btnCursorCustomize = FlatButton(frame: CGRect(x: 0, y: 0, width: lw, height: 26))
        btnCursorCustomize.title = "Настроить в конструкторе..."
        btnCursorCustomize.labelFont = NSFont.systemFont(ofSize: 12)
        btnCursorCustomize.target = self
        btnCursorCustomize.action = #selector(cursorCustomizeTapped)
        pnlCursorShapeBox.addSubview(btnCursorCustomize)

        lblCursorHintBox = makeLabel(
            "Выбери готовую тему курсора или открой конструктор для своих цветов и декора.\n\nНа Mac форма и «рука» заменяются внутри окна, а новогодний курсор поверх стола следует за мышью.",
            frame: CGRect(x: 0, y: 34, width: lw, height: 140),
            size: 11,
            color: textSub
        )
        pnlCursorShapeBox.addSubview(lblCursorHintBox)

        pnlCursorCustom = FlippedView(frame: CGRect(x: 0, y: 32, width: lw, height: 152))
        pnlCursorCustom.wantsLayer = true
        pnlCursorCustom.layer?.backgroundColor = bgDark.cgColor
        pnlCursorCustom.layer?.cornerRadius = 5
        pnlCursorCustom.layer?.borderWidth = 1
        pnlCursorCustom.layer?.borderColor = srgbCG(46 / 255, 58 / 255, 78 / 255)
        pnlCursorCustom.isHidden = true
        pnlCursorShapeBox.addSubview(pnlCursorCustom)

        pnlCursorCustom.addSubview(makeLabel("Основной:", frame: CGRect(x: 8, y: 12, width: 70, height: 18), size: 11.5, color: textMain))
        let cwPrim = CursorColorWell(frame: CGRect(x: 82, y: 10, width: 44, height: 22))
        cwPrim.tag = 10
        cwPrim.target = self
        cwPrim.action = #selector(colorWellChanged(_:))
        pnlCursorCustom.addSubview(cwPrim)
        wellCursorPrim = cwPrim

        for (i, hex) in [0x42B8FF, 0xDA2A38, 0x1EAE52, 0xFFCC3E].enumerated() {
            let sw = FlatButton(frame: CGRect(x: CGFloat(134 + i * 28), y: 11, width: 24, height: 20))
            sw.fillColor = SnowSettings.nsColor(hex: hex)
            sw.strokeColor = srgbColor(120 / 255, 145 / 255, 175 / 255)
            sw.tag = (10 << 24) | hex
            sw.target = self
            sw.action = #selector(swatchTapped(_:))
            pnlCursorCustom.addSubview(sw)
        }

        pnlCursorCustom.addSubview(makeLabel("Акцент:", frame: CGRect(x: 8, y: 42, width: 70, height: 18), size: 11.5, color: textMain))
        let cwAcc = CursorColorWell(frame: CGRect(x: 82, y: 40, width: 44, height: 22))
        cwAcc.tag = 11
        cwAcc.target = self
        cwAcc.action = #selector(colorWellChanged(_:))
        pnlCursorCustom.addSubview(cwAcc)
        wellCursorAcc = cwAcc

        for (i, hex) in [0xFFFFFF, 0xFFE464, 0xA8E8FF, 0xFFD8D8].enumerated() {
            let sw = FlatButton(frame: CGRect(x: CGFloat(134 + i * 28), y: 41, width: 24, height: 20))
            sw.fillColor = SnowSettings.nsColor(hex: hex)
            sw.strokeColor = srgbColor(120 / 255, 145 / 255, 175 / 255)
            sw.tag = (11 << 24) | hex
            sw.target = self
            sw.action = #selector(swatchTapped(_:))
            pnlCursorCustom.addSubview(sw)
        }

        pnlCursorCustom.addSubview(makeLabel("Декор:", frame: CGRect(x: 8, y: 74, width: 58, height: 18), size: 11.5, color: textMain))
        popCursorDecor = CursorPopUpButton(frame: CGRect(x: 70, y: 71, width: lw - 78, height: 24), pullsDown: false)
        for d in 0...4 { popCursorDecor.addItem(withTitle: CursorEngine.decorDisplayName(d)) }
        popCursorDecor.target = self
        popCursorDecor.action = #selector(cursorDecorChanged)
        pnlCursorCustom.addSubview(popCursorDecor)

        let btnCurReset = FlatButton(frame: CGRect(x: 8, y: 108, width: lw - 16, height: 26))
        btnCurReset.title = "Вернуть готовую тему"
        btnCurReset.labelFont = NSFont.systemFont(ofSize: 11.5)
        btnCurReset.target = self
        btnCurReset.action = #selector(cursorResetThemeTapped)
        pnlCursorCustom.addSubview(btnCurReset)

        pnlCursorFile = FlippedView(frame: CGRect(x: lx, y: ly, width: lw, height: 150))
        pnlCursorFile.isHidden = true
        p.addSubview(pnlCursorFile)

        let btnBrowse = FlatButton(frame: CGRect(x: 0, y: 0, width: lw, height: 28))
        btnBrowse.title = "Выбрать файл (.png/.ico/.cur/.icns)..."
        btnBrowse.target = self
        btnBrowse.action = #selector(cursorBrowseTapped)
        pnlCursorFile.addSubview(btnBrowse)

        lblCursorFileName = makeLabel("Файл не выбран", frame: CGRect(x: 0, y: 34, width: lw, height: 34), size: 11, color: textSub)
        pnlCursorFile.addSubview(lblCursorFileName)

        pnlCursorFile.addSubview(makeLabel("Точка клика:", frame: CGRect(x: 0, y: 76, width: 88, height: 18), size: 12, color: textMain))
        popCursorHotspot = CursorPopUpButton(frame: CGRect(x: 92, y: 73, width: lw - 92, height: 24), pullsDown: false)
        popCursorHotspot.addItems(withTitles: ["Левый верхний угол", "По центру", "Верхний центр"])
        popCursorHotspot.target = self
        popCursorHotspot.action = #selector(cursorHotspotChanged)
        pnlCursorFile.addSubview(popCursorHotspot)

        // Right column: Festive Cursor Trail (x: 288..604, width: 316)
        let rx: CGFloat = 288
        let rw: CGFloat = 316
        var ry: CGFloat = 10

        p.addSubview(makeLabel("Новогодний след за курсором", frame: CGRect(x: rx, y: ry, width: rw, height: 20), size: 13, bold: true, color: accentBlue))
        ry += 24

        chkTrailEnabled = makeCheckbox("Включить след от курсора", frame: CGRect(x: rx, y: ry, width: rw, height: 20), action: #selector(checkboxChanged))
        p.addSubview(chkTrailEnabled)
        ry += 22

        chkTrailRandomColors = makeCheckbox("Случайный след (4 разных цвета)", frame: CGRect(x: rx, y: ry, width: rw, height: 20), action: #selector(checkboxChanged))
        p.addSubview(chkTrailRandomColors)
        ry += 22

        chkTrailRandomOrder = makeCheckbox("Случайный порядок цветов", frame: CGRect(x: rx, y: ry, width: rw, height: 20), action: #selector(checkboxChanged))
        p.addSubview(chkTrailRandomOrder)
        ry += 28

        p.addSubview(makeLabel("Вид следа:", frame: CGRect(x: rx, y: ry + 3, width: 82, height: 18), size: 12, color: textMain))
        popTrailStyle = CursorPopUpButton(frame: CGRect(x: rx + 84, y: ry, width: rw - 84, height: 24), pullsDown: false)
        popTrailStyle.addItems(withTitles: [
            "Гирлянда (огоньки на проводе)",
            "Карамельные трости",
            "Имбирные пряники",
            "Морозные снежинки",
            "Звёздные искры",
            "Ёлочные шарики и игрушки",
            "Новогодний микс"
        ])
        popTrailStyle.target = self
        popTrailStyle.action = #selector(trailStyleChanged)
        p.addSubview(popTrailStyle)
        ry += 30

        p.addSubview(makeLabel("Тема следа:", frame: CGRect(x: rx, y: ry + 3, width: 82, height: 18), size: 12, color: textMain))
        popTrailTheme = CursorPopUpButton(frame: CGRect(x: rx + 84, y: ry, width: rw - 84, height: 24), pullsDown: false)
        popTrailTheme.target = self
        popTrailTheme.action = #selector(trailThemeChanged)
        p.addSubview(popTrailTheme)
        ry += 30

        btnTrailCustomMode = FlatButton(frame: CGRect(x: rx, y: ry, width: rw, height: 26))
        btnTrailCustomMode.title = "Сделать по-своему (свои 4 цвета)..."
        btnTrailCustomMode.labelFont = NSFont.systemFont(ofSize: 12)
        btnTrailCustomMode.target = self
        btnTrailCustomMode.action = #selector(trailCustomModeTapped)
        p.addSubview(btnTrailCustomMode)
        ry += 32

        pnlTrailThemeSwatches = FlippedView(frame: CGRect(x: rx, y: ry, width: rw, height: 84))
        pnlTrailThemeSwatches.wantsLayer = true
        pnlTrailThemeSwatches.layer?.backgroundColor = bgDark.cgColor
        pnlTrailThemeSwatches.layer?.cornerRadius = 5
        pnlTrailThemeSwatches.layer?.borderWidth = 1
        pnlTrailThemeSwatches.layer?.borderColor = srgbCG(46 / 255, 58 / 255, 78 / 255)
        p.addSubview(pnlTrailThemeSwatches)

        lblTrailPaletteTitle = makeLabel("Цвета темы:", frame: CGRect(x: 10, y: 6, width: rw - 20, height: 18), size: 11.5, bold: true, color: textMain)
        pnlTrailThemeSwatches.addSubview(lblTrailPaletteTitle)

        trailSwatchBoxes.removeAll()
        for i in 0..<4 {
            let box = FlippedView(frame: CGRect(x: CGFloat(10 + i * 44), y: 28, width: 34, height: 20))
            box.wantsLayer = true
            box.layer?.cornerRadius = 3
            box.layer?.borderWidth = 1
            box.layer?.borderColor = srgbCG(110 / 255, 136 / 255, 170 / 255)
            pnlTrailThemeSwatches.addSubview(box)
            trailSwatchBoxes.append(box)
        }
        pnlTrailThemeSwatches.addSubview(makeLabel(
            "У каждого вида следа своя тема. Нажми кнопку выше, чтобы выбрать свои 4 цвета.",
            frame: CGRect(x: 10, y: 52, width: rw - 20, height: 28),
            size: 10.5,
            color: textSub
        ))

        pnlTrailCustomColors = FlippedView(frame: CGRect(x: rx, y: ry, width: rw, height: 84))
        pnlTrailCustomColors.wantsLayer = true
        pnlTrailCustomColors.layer?.backgroundColor = bgDark.cgColor
        pnlTrailCustomColors.layer?.cornerRadius = 5
        pnlTrailCustomColors.layer?.borderWidth = 1
        pnlTrailCustomColors.layer?.borderColor = srgbCG(46 / 255, 58 / 255, 78 / 255)
        pnlTrailCustomColors.isHidden = true
        p.addSubview(pnlTrailCustomColors)

        pnlTrailCustomColors.addSubview(makeLabel("Свои 4 цвета следа:", frame: CGRect(x: 10, y: 7, width: 170, height: 18), size: 11.5, bold: true, color: textMain))
        let btnTrailBack = FlatButton(frame: CGRect(x: 196, y: 5, width: 110, height: 22))
        btnTrailBack.title = "Взять из темы"
        btnTrailBack.labelFont = NSFont.systemFont(ofSize: 11)
        btnTrailBack.target = self
        btnTrailBack.action = #selector(trailResetThemeTapped)
        pnlTrailCustomColors.addSubview(btnTrailBack)

        let tWell1 = CursorColorWell(frame: CGRect(x: 10, y: 32, width: 66, height: 24))
        let tWell2 = CursorColorWell(frame: CGRect(x: 86, y: 32, width: 66, height: 24))
        let tWell3 = CursorColorWell(frame: CGRect(x: 162, y: 32, width: 66, height: 24))
        let tWell4 = CursorColorWell(frame: CGRect(x: 238, y: 32, width: 66, height: 24))
        for (idx, w) in [tWell1, tWell2, tWell3, tWell4].enumerated() {
            w.tag = 20 + idx
            w.target = self
            w.action = #selector(colorWellChanged(_:))
            pnlTrailCustomColors.addSubview(w)
        }
        wellTrail1 = tWell1; wellTrail2 = tWell2; wellTrail3 = tWell3; wellTrail4 = tWell4
        pnlTrailCustomColors.addSubview(makeLabel("Нажми на квадрат, чтобы задать свой цвет", frame: CGRect(x: 10, y: 61, width: rw - 20, height: 16), size: 10.5, color: textSub))
        ry += 92

        // 3 Trail sliders
        p.addSubview(makeLabel("Размер:", frame: CGRect(x: rx, y: ry + 4, width: 92, height: 18), size: 12, color: textMain))
        slTrailSize = ModernSliderView(frame: CGRect(x: rx + 94, y: ry, width: 170, height: 34))
        slTrailSize.minimum = 50; slTrailSize.maximum = 200; slTrailSize.step = 5
        slTrailSize.minLabel = "50%"; slTrailSize.maxLabel = "200%"
        slTrailSize.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            self.settings.cursorTrailSizePercent = Int(v.rounded())
            self.refreshLabels()
            self.cursorPreviewView.invalidateCache()
            self.settings.notifyChanged()
        }
        p.addSubview(slTrailSize)
        lblTrailSizeVal = makeLabel("", frame: CGRect(x: rx + 266, y: ry + 4, width: 50, height: 18), size: 12, color: textSub)
        lblTrailSizeVal.alignment = .right
        p.addSubview(lblTrailSizeVal)
        ry += 38

        p.addSubview(makeLabel("Длина следа:", frame: CGRect(x: rx, y: ry + 4, width: 92, height: 18), size: 12, color: textMain))
        slTrailLength = ModernSliderView(frame: CGRect(x: rx + 94, y: ry, width: 170, height: 34))
        slTrailLength.minimum = 40; slTrailLength.maximum = 250; slTrailLength.step = 5
        slTrailLength.minLabel = "40%"; slTrailLength.maxLabel = "250%"
        slTrailLength.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            self.settings.cursorTrailLengthPercent = Int(v.rounded())
            self.refreshLabels()
            self.settings.notifyChanged()
        }
        p.addSubview(slTrailLength)
        lblTrailLengthVal = makeLabel("", frame: CGRect(x: rx + 266, y: ry + 4, width: 50, height: 18), size: 12, color: textSub)
        lblTrailLengthVal.alignment = .right
        p.addSubview(lblTrailLengthVal)
        ry += 38

        p.addSubview(makeLabel("Плотность:", frame: CGRect(x: rx, y: ry + 4, width: 92, height: 18), size: 12, color: textMain))
        slTrailDensity = ModernSliderView(frame: CGRect(x: rx + 94, y: ry, width: 170, height: 34))
        slTrailDensity.minimum = 40; slTrailDensity.maximum = 200; slTrailDensity.step = 5
        slTrailDensity.minLabel = "40%"; slTrailDensity.maxLabel = "200%"
        slTrailDensity.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            self.settings.cursorTrailDensityPercent = Int(v.rounded())
            self.refreshLabels()
            self.settings.notifyChanged()
        }
        p.addSubview(slTrailDensity)
        lblTrailDensityVal = makeLabel("", frame: CGRect(x: rx + 266, y: ry + 4, width: 50, height: 18), size: 12, color: textSub)
        lblTrailDensityVal.alignment = .right
        p.addSubview(lblTrailDensityVal)
        ry += 40

        p.addSubview(makeLabel(
            "• След работает даже при выключенном снеге.\n• Галочки случайности перемешивают цвета при включении и при запуске.",
            frame: CGRect(x: rx, y: ry, width: rw, height: 48),
            size: 11,
            color: textSub
        ))
    }

    private func buildUpdatesPage(_ p: NSView) {
        var y: CGFloat = 18
        addHeader(p, "Обновления по сети", y: &y)

        p.addSubview(makeLabel(
            "Текущая установленная версия: v\(Updater.currentVersion)",
            frame: CGRect(x: 20, y: y, width: 490, height: 20),
            size: 12.5,
            bold: true,
            color: textMain
        ))
        y += 28

        chkAutoCheckUpdates = addCheckbox(p, "Автоматически проверять обновления при запуске", y: &y, action: #selector(checkboxChanged))
        chkAutoInstallUpdates = addCheckbox(p, "Скачивать и устанавливать обновления автоматически", y: &y, action: #selector(checkboxChanged))

        y += 6
        p.addSubview(makeLabel(
            "Источник обновлений (репозиторий GitHub или HTTPS URL на version.json):",
            frame: CGRect(x: 20, y: y, width: 490, height: 18),
            size: 12,
            color: textSub
        ))
        y += 22

        tfUpdateSource = makeField(frame: CGRect(x: 20, y: y, width: 490, height: 24))
        p.addSubview(tfUpdateSource)
        y += 36

        let statusBox = FlippedView(frame: CGRect(x: 20, y: y, width: 490, height: 132))
        statusBox.wantsLayer = true
        statusBox.layer?.backgroundColor = bgDark.cgColor
        statusBox.layer?.cornerRadius = 5
        statusBox.layer?.borderWidth = 1
        statusBox.layer?.borderColor = srgbCG(46 / 255, 58 / 255, 78 / 255)
        p.addSubview(statusBox)

        lblUpdateStatus = makeLabel(
            "Нажмите «Проверить сейчас», чтобы проверить наличие новой версии.",
            frame: CGRect(x: 12, y: 12, width: 466, height: 88),
            size: 12,
            color: textMain
        )
        statusBox.addSubview(lblUpdateStatus)

        pbUpdate = NSProgressIndicator(frame: CGRect(x: 12, y: 106, width: 466, height: 14))
        pbUpdate.style = .bar
        pbUpdate.isIndeterminate = false
        pbUpdate.minValue = 0
        pbUpdate.maxValue = 100
        pbUpdate.doubleValue = 0
        pbUpdate.isHidden = true
        statusBox.addSubview(pbUpdate)
        y += 146

        btnCheckUpdates = FlatButton(frame: CGRect(x: 20, y: y, width: 182, height: 32))
        btnCheckUpdates.title = "Проверить сейчас"
        btnCheckUpdates.target = self
        btnCheckUpdates.action = #selector(checkUpdatesTapped)
        p.addSubview(btnCheckUpdates)

        btnDownloadUpdate = FlatButton(frame: CGRect(x: 214, y: y, width: 204, height: 32))
        btnDownloadUpdate.title = "Скачать и установить"
        btnDownloadUpdate.fillColor = srgbColor(44 / 255, 122 / 255, 77 / 255)
        btnDownloadUpdate.strokeColor = srgbColor(64 / 255, 152 / 255, 98 / 255)
        btnDownloadUpdate.isEnabled = false
        btnDownloadUpdate.target = self
        btnDownloadUpdate.action = #selector(downloadUpdateTapped)
        p.addSubview(btnDownloadUpdate)
        y += 46

        p.addSubview(makeLabel(
            "Обновления загружаются по HTTPS с GitHub с проверкой SHA-256. Для автоматической установки приложение должно находиться в папке «Программы» (/Applications), а не в «Загрузках».",
            frame: CGRect(x: 20, y: y, width: 490, height: 60),
            size: 11.5,
            color: textSub
        ))
    }

    // MARK: Row Builders

    private func addHeader(_ p: NSView, _ title: String, y: inout CGFloat) {
        p.addSubview(makeLabel(title, frame: CGRect(x: 18, y: y, width: 400, height: 20), size: 13, bold: true, color: accentBlue))
        y += 24
    }

    private func addSliderRow(
        _ p: NSView,
        _ title: String,
        min: Double,
        max: Double,
        step: Double,
        minLbl: String,
        maxLbl: String,
        y: inout CGFloat,
        onChange: @escaping (Double) -> Void
    ) -> (ModernSliderView, NSTextField) {
        p.addSubview(makeLabel(title, frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        let sl = ModernSliderView(frame: CGRect(x: 215, y: y, width: 222, height: 36))
        sl.minimum = min; sl.maximum = max; sl.step = step
        sl.minLabel = minLbl; sl.maxLabel = maxLbl
        sl.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            onChange(v)
        }
        p.addSubview(sl)

        let valLbl = makeLabel("", frame: CGRect(x: 442, y: y + 4, width: 68, height: 20), size: 12.5, color: textSub)
        valLbl.alignment = .right
        p.addSubview(valLbl)
        y += 40
        return (sl, valLbl)
    }

    private func addCheckbox(_ p: NSView, _ title: String, y: inout CGFloat, action: Selector) -> NSButton {
        let chk = makeCheckbox(title, frame: CGRect(x: 20, y: y, width: 490, height: 22), action: action)
        p.addSubview(chk)
        y += 26
        return chk
    }

    private func makeCheckbox(_ title: String, frame: CGRect, action: Selector) -> NSButton {
        let chk = CursorCheckBox(checkboxWithTitle: title, target: self, action: action)
        chk.frame = frame
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 12.5),
            .foregroundColor: textMain
        ]
        chk.attributedTitle = NSAttributedString(string: title, attributes: attrs)
        return chk
    }

    private func addColorRow(_ p: NSView, title: String, x: CGFloat, y: inout CGFloat, tag: Int, presets: [Int]) -> NSColorWell {
        p.addSubview(makeLabel(title, frame: CGRect(x: x, y: y, width: 280, height: 18), size: 12.5, color: textMain))
        y += 22

        let well = CursorColorWell(frame: CGRect(x: x, y: y, width: 48, height: 24))
        well.tag = tag
        well.target = self
        well.action = #selector(colorWellChanged(_:))
        p.addSubview(well)

        for (i, hex) in presets.enumerated() {
            let sw = FlatButton(frame: CGRect(x: x + 58 + CGFloat(i) * 30, y: y + 1, width: 25, height: 22))
            sw.fillColor = SnowSettings.nsColor(hex: hex)
            sw.strokeColor = srgbColor(120 / 255, 145 / 255, 175 / 255)
            sw.tag = (tag << 24) | hex
            sw.target = self
            sw.action = #selector(swatchTapped(_:))
            p.addSubview(sw)
        }
        y += 34
        return well
    }

    private func makeLabel(_ text: String, frame: CGRect, size: CGFloat, bold: Bool = false, color: NSColor) -> NSTextField {
        let lbl = NSTextField(labelWithString: text)
        lbl.frame = frame
        lbl.font = bold ? NSFont.boldSystemFont(ofSize: size) : NSFont.systemFont(ofSize: size)
        lbl.textColor = color
        lbl.lineBreakMode = .byWordWrapping
        return lbl
    }

    private func makeField(frame: CGRect) -> NSTextField {
        let tf = NSTextField(frame: frame)
        tf.font = NSFont.systemFont(ofSize: 12.5)
        tf.textColor = .white
        tf.backgroundColor = srgbColor(36 / 255, 44 / 255, 58 / 255)
        tf.drawsBackground = true
        tf.isBezeled = true
        tf.bezelStyle = .roundedBezel
        tf.delegate = self
        return tf
    }

    // MARK: State Binding

    private func loadValues() {
        suppressUI = true
        defer { suppressUI = false }

        slDensity.value = min(500, max(10, settings.density))
        tfDensity.stringValue = "\(Int(settings.density.rounded()))"
        slSize.value = settings.flakeSize
        slSpeed.value = settings.fallSpeed
        slWind.value = settings.wind
        slTurb.value = settings.turbulence
        slWinPile.value = settings.maxWindowPile
        slBotPile.value = settings.maxBottomPile

        chkWindows.state = settings.settleOnWindows ? .on : .off
        chkBottom.state = settings.settleOnBottom ? .on : .off
        chkMouse.state = settings.mouseSwirl ? .on : .off
        chkFullscreen.state = settings.pauseOnFullscreen ? .on : .off

        tfFps.stringValue = "\(Int(settings.targetFps.rounded()))"
        tfFps.isEnabled = !settings.uncappedFps
        chkUncapped.state = settings.uncappedFps ? .on : .off
        tfMem.stringValue = "\(Int(settings.memoryBudgetMb.rounded()))"
        slMem.value = settings.memoryBudgetMb

        chkSnowman.state = settings.snowmanEnabled ? .on : .off
        popHatMode.selectItem(at: max(0, min(2, settings.hatMode)))
        chkRandomColors.state = settings.randomColors ? .on : .off
        wellHat.color = SnowSettings.nsColor(hex: settings.hatColorHex)
        wellScarf.color = SnowSettings.nsColor(hex: settings.scarfColorHex)
        wellStripe.color = SnowSettings.nsColor(hex: settings.stripeColorHex)
        tfMinSec.stringValue = "\(Int(settings.snowmanMinInterval.rounded()))"
        tfMaxSec.stringValue = "\(Int(settings.snowmanMaxInterval.rounded()))"
        tfLifeSec.stringValue = "\(Int(settings.snowmanLifetime.rounded()))"

        chkGarlandEnabled.state = settings.garlandEnabled ? .on : .off
        popGarlandEffect.selectItem(at: max(0, min(4, settings.garlandEffectMode)))
        popGarlandColor.selectItem(at: max(0, min(4, settings.garlandColorMode)))
        wellGarlandColor.color = SnowSettings.nsColor(hex: settings.garlandCustomColorHex)
        slGarlandBright.value = settings.garlandBrightness
        chkGarlandAutoRes.state = settings.garlandAutoResolution ? .on : .off
        let screenInfo = currentPrimaryScreenMetrics()
        if settings.garlandAutoResolution {
            tfGarlandW.stringValue = "\(screenInfo.physW)"
            tfGarlandH.stringValue = "\(screenInfo.physH)"
            popGarlandResPreset.selectItem(at: 0)
        } else {
            tfGarlandW.stringValue = "\(settings.garlandTargetWidth)"
            tfGarlandH.stringValue = "\(settings.garlandTargetHeight)"
            selectMatchingGarlandResPreset(w: settings.garlandTargetWidth, h: settings.garlandTargetHeight)
        }
        tfGarlandW.isEnabled = !settings.garlandAutoResolution
        tfGarlandH.isEnabled = !settings.garlandAutoResolution

        chkAutoCheckUpdates.state = settings.autoCheckUpdates ? .on : .off
        chkAutoInstallUpdates.state = settings.autoInstallUpdates ? .on : .off
        tfUpdateSource.stringValue = settings.updateSource

        syncCursorControlsToSettings()
        syncTrailControlsToSettings()
        refreshSnowToggleBanner()
        refreshLabels()
        previewView.needsDisplay = true
        garlandPreviewView.needsDisplay = true
        cursorPreviewView.invalidateCache()
        refreshCursorThemes()
    }

    private func syncCursorControlsToSettings() {
        chkCursorThemeEnabled.state = settings.cursorThemeEnabled ? .on : .off
        chkCursorReplaceHand.state = settings.cursorReplaceHand ? .on : .off
        chkCursorRandomEnabled.state = settings.cursorRandomEnabled ? .on : .off

        let kind = max(0, min(SnowSettings.cursorShapeCount, settings.cursorKind))
        popCursorKind.selectItem(at: kind)
        slCursorSize.value = Double(settings.cursorSizePx)

        let isFile = (kind == 6)
        pnlCursorShapeBox.isHidden = isFile
        pnlCursorFile.isHidden = !isFile
        popCursorTheme.isEnabled = !isFile

        if isFile {
            let fileName = (settings.cursorCustomFilePath as NSString).lastPathComponent
            lblCursorFileName.stringValue = fileName.isEmpty ? "Файл не выбран" : fileName
            popCursorHotspot.selectItem(at: max(0, min(2, settings.cursorCustomHotspot)))
        } else {
            popCursorTheme.removeAllItems()
            popCursorTheme.addItems(withTitles: CursorEngine.themeNames(forShape: kind))
            if settings.activeCursorUseCustom() {
                popCursorTheme.addItem(withTitle: "Свой стиль (из конструктора)")
                popCursorTheme.selectItem(at: 5)
                isCursorCustomOpen = true
            } else {
                popCursorTheme.selectItem(at: settings.activeCursorTheme())
            }
            let spec = CursorEngine.resolveVisualSpec(settings)
            wellCursorPrim.color = SnowSettings.nsColor(hex: spec.primaryHex)
            wellCursorAcc.color = SnowSettings.nsColor(hex: spec.accentHex)
            popCursorDecor.selectItem(at: max(0, min(4, spec.decor)))

            pnlCursorCustom.isHidden = !isCursorCustomOpen
            lblCursorHintBox.isHidden = isCursorCustomOpen
            btnCursorCustomize.title = isCursorCustomOpen ? "Скрыть конструктор" : "Настроить в конструкторе..."
        }
    }

    private func syncTrailControlsToSettings() {
        chkTrailEnabled.state = settings.cursorTrailEnabled ? .on : .off
        chkTrailRandomColors.state = settings.cursorTrailRandomEnabled ? .on : .off
        chkTrailRandomOrder.state = settings.cursorTrailRandomOrderEnabled ? .on : .off

        let style = max(0, min(SnowSettings.trailStyleCount - 1, settings.cursorTrailStyle))
        popTrailStyle.selectItem(at: style)

        popTrailTheme.removeAllItems()
        let themeNames = TrailSpriteCache.themeNames(forStyle: style)
        popTrailTheme.addItems(withTitles: themeNames)
        let useCustom = settings.activeTrailUseCustom()
        if useCustom {
            popTrailTheme.addItem(withTitle: "Свои цвета")
            popTrailTheme.selectItem(at: 5)
            isTrailCustomOpen = true
        } else {
            popTrailTheme.selectItem(at: settings.activeTrailTheme())
        }

        let pal = TrailSpriteCache.resolvePalette(settings).palette4
        for i in 0..<min(4, trailSwatchBoxes.count) {
            trailSwatchBoxes[i].layer?.backgroundColor = CursorEngine.cgColor(pal[i])
        }
        if useCustom {
            lblTrailPaletteTitle.stringValue = "Свои 4 цвета:"
        } else {
            let th = settings.activeTrailTheme()
            let tName = th < themeNames.count ? themeNames[th] : ""
            lblTrailPaletteTitle.stringValue = "Цвета «\(tName)»:"
        }

        wellTrail1.color = SnowSettings.nsColor(hex: settings.activeTrailColorHex(slot: 0))
        wellTrail2.color = SnowSettings.nsColor(hex: settings.activeTrailColorHex(slot: 1))
        wellTrail3.color = SnowSettings.nsColor(hex: settings.activeTrailColorHex(slot: 2))
        wellTrail4.color = SnowSettings.nsColor(hex: settings.activeTrailColorHex(slot: 3))

        pnlTrailThemeSwatches.isHidden = isTrailCustomOpen
        pnlTrailCustomColors.isHidden = !isTrailCustomOpen
        btnTrailCustomMode.title = isTrailCustomOpen ? "Скрыть свои цвета" : "Сделать по-своему (свои 4 цвета)..."

        slTrailSize.value = Double(settings.cursorTrailSizePercent)
        slTrailLength.value = Double(settings.cursorTrailLengthPercent)
        slTrailDensity.value = Double(settings.cursorTrailDensityPercent)
    }

    private func refreshLabels() {
        lblSizeVal.stringValue = String(format: "%.1fx", settings.flakeSize)
        lblSpeedVal.stringValue = String(format: "%.1fx", settings.fallSpeed)
        lblWindVal.stringValue = String(format: "%.1fx", settings.wind)
        lblTurbVal.stringValue = String(format: "%.1fx", settings.turbulence)
        lblWinPileVal.stringValue = "\(Int(settings.maxWindowPile.rounded())) px"
        lblBotPileVal.stringValue = "\(Int(settings.maxBottomPile.rounded())) px"
        lblCursorSizeVal.stringValue = "\(settings.cursorSizePx) px"
        lblTrailSizeVal.stringValue = "\(settings.cursorTrailSizePercent)%"
        lblTrailLengthVal.stringValue = "\(settings.cursorTrailLengthPercent)%"
        lblTrailDensityVal.stringValue = "\(settings.cursorTrailDensityPercent)%"

        let mem = Int(settings.memoryBudgetMb.rounded())
        lblMemVal.stringValue = "\(mem) МБ"
        let rotFrames = mem >= 512 ? 60 : (mem >= 256 ? 36 : (mem >= 128 ? 18 : 6))
        let debrisCap = mem >= 512 ? 2048 : (mem >= 256 ? 1024 : (mem >= 128 ? 384 : 128))
        let dirtyCap = mem >= 512 ? 65_536 : (mem >= 256 ? 32_768 : (mem >= 128 ? 16_384 : 4_096))
        lblMemDetails.stringValue = "Кристаллов в кэше: \(rotFrames) ракурсов  •  Пул осколков: \(debrisCap)  •  Буфер: \(dirtyCap)"

        lblGarlandBrightVal.stringValue = "\(Int(settings.garlandBrightness.rounded()))%"
        let scr = currentPrimaryScreenMetrics()
        let gl = GarlandRenderer.computeLayout(
            monitorWidthPx: scr.canvasW,
            monitorHeightPx: scr.canvasH,
            backingScale: scr.backingScale,
            autoResolution: settings.garlandAutoResolution,
            targetWidth: settings.garlandTargetWidth,
            targetHeight: settings.garlandTargetHeight
        )
        let resMode = settings.garlandAutoResolution
            ? "Авто (\(gl.referenceWidth)×\(gl.referenceHeight))"
            : "\(gl.referenceWidth)×\(gl.referenceHeight)"
        lblGarlandResInfo.stringValue = String(
            format: "Твой экран: %d×%d  •  Расчёт под: %@\nМасштаб гирлянды: %.2fx  •  Лампочек на экране: %d",
            scr.physW, scr.physH, resMode, gl.scale, gl.bulbX.count
        )
    }

    private func currentPrimaryScreenMetrics() -> (canvasW: Int, canvasH: Int, backingScale: Double, physW: Int, physH: Int) {
        let scr = NSScreen.main ?? NSScreen.screens.first
        let cw = max(320, Int((scr?.frame.width ?? 1440).rounded()))
        let ch = max(240, Int((scr?.frame.height ?? 900).rounded()))
        let bs = Double(max(1.0, scr?.backingScaleFactor ?? 1.0))
        let pw = Int((Double(cw) * bs).rounded())
        let ph = Int((Double(ch) * bs).rounded())
        return (cw, ch, bs, pw, ph)
    }

    private func selectMatchingGarlandResPreset(w: Int, h: Int) {
        if w == 1280 && h == 720 { popGarlandResPreset.selectItem(at: 1) }
        else if w == 1366 && h == 768 { popGarlandResPreset.selectItem(at: 2) }
        else if w == 1920 && h == 1080 { popGarlandResPreset.selectItem(at: 3) }
        else if w == 2560 && h == 1440 { popGarlandResPreset.selectItem(at: 4) }
        else if w == 3840 && h == 2160 { popGarlandResPreset.selectItem(at: 5) }
        else { popGarlandResPreset.selectItem(at: 6) }
    }

    private func refreshTelemetry() {
        guard selectedTab == 1, window?.isVisible == true else { return }
        let t = getTelemetry()
        lblTelemetry.stringValue = String(
            format: "FPS: %.1f   |   RAM: %.1f МБ\nСнежинок: %d   |   Ёмкость осколков: %d",
            t.actualFps, t.ramMb, t.flakeCount, t.debrisCapacity
        )
    }

    func selectTab(_ index: Int) {
        selectedTab = index
        for (i, p) in pages.enumerated() { p.isHidden = (i != index) }
        for (i, b) in tabButtons.enumerated() {
            let active = (i == index)
            b.fillColor = active ? srgbColor(44 / 255, 106 / 255, 184 / 255) : srgbColor(28 / 255, 35 / 255, 48 / 255)
            b.labelColor = active ? .white : srgbColor(185 / 255, 200 / 255, 222 / 255)
        }
        refreshTelemetry()
    }

    // MARK: Actions

    func setDirtyRecovered(_ dirty: Bool) {
        dirtyRecovered = dirty
        refreshSnowToggleBanner()
    }

    func refreshSnowToggleExternal() {
        if settings.enabled {
            dirtyRecovered = false
        }
        refreshSnowToggleBanner()
    }

    private func refreshSnowToggleBanner() {
        guard btnToggleSnow != nil, lblSnowStatus != nil else { return }
        if settings.enabled {
            btnToggleSnow.title = "Остановить снег"
            btnToggleSnow.fillColor = srgbColor(46 / 255, 86 / 255, 134 / 255)
            btnToggleSnow.strokeColor = srgbColor(74 / 255, 132 / 255, 198 / 255)
            lblSnowStatus.stringValue = "Снег идёт поверх окон (пауза не мешает настройкам)"
            lblSnowStatus.textColor = srgbColor(145 / 255, 210 / 255, 250 / 255)
        } else if dirtyRecovered {
            btnToggleSnow.title = "Включить снег"
            btnToggleSnow.fillColor = srgbColor(38 / 255, 128 / 255, 78 / 255)
            btnToggleSnow.strokeColor = srgbColor(60 / 255, 168 / 255, 108 / 255)
            lblSnowStatus.stringValue = "Прошлый сеанс прервался — снег поставлен на паузу"
            lblSnowStatus.textColor = srgbColor(245 / 255, 195 / 255, 110 / 255)
        } else {
            btnToggleSnow.title = "Включить снег"
            btnToggleSnow.fillColor = srgbColor(38 / 255, 128 / 255, 78 / 255)
            btnToggleSnow.strokeColor = srgbColor(60 / 255, 168 / 255, 108 / 255)
            lblSnowStatus.stringValue = "Снег выключен — настройте параметры и включите"
            lblSnowStatus.textColor = srgbColor(170 / 255, 192 / 255, 218 / 255)
        }
    }

    @objc private func toggleSnowTapped() {
        dirtyRecovered = false
        settings.enabled = !settings.enabled
        refreshSnowToggleBanner()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func tabTapped(_ sender: NSButton) {
        selectTab(sender.tag)
    }

    @objc private func checkboxChanged(_ sender: NSButton) {
        guard !suppressUI else { return }
        settings.settleOnWindows = chkWindows.state == .on
        settings.settleOnBottom = chkBottom.state == .on
        settings.mouseSwirl = chkMouse.state == .on
        settings.pauseOnFullscreen = chkFullscreen.state == .on
        settings.uncappedFps = chkUncapped.state == .on
        tfFps.isEnabled = !settings.uncappedFps
        settings.snowmanEnabled = chkSnowman.state == .on
        settings.randomColors = chkRandomColors.state == .on
        settings.garlandEnabled = chkGarlandEnabled.state == .on
        let wasAuto = settings.garlandAutoResolution
        let nextAuto = chkGarlandAutoRes.state == .on
        settings.garlandAutoResolution = nextAuto
        if nextAuto && !wasAuto {
            let scr = currentPrimaryScreenMetrics()
            suppressUI = true
            popGarlandResPreset.selectItem(at: 0)
            tfGarlandW.stringValue = "\(scr.physW)"
            tfGarlandH.stringValue = "\(scr.physH)"
            suppressUI = false
        } else if !nextAuto && wasAuto {
            suppressUI = true
            selectMatchingGarlandResPreset(w: settings.garlandTargetWidth, h: settings.garlandTargetHeight)
            tfGarlandW.stringValue = "\(settings.garlandTargetWidth)"
            tfGarlandH.stringValue = "\(settings.garlandTargetHeight)"
            suppressUI = false
        }
        tfGarlandW.isEnabled = !nextAuto
        tfGarlandH.isEnabled = !nextAuto
        settings.autoCheckUpdates = chkAutoCheckUpdates.state == .on
        settings.autoInstallUpdates = chkAutoInstallUpdates.state == .on

        let prevRandCur = settings.cursorRandomEnabled
        let prevRandTrail = settings.cursorTrailRandomEnabled
        settings.cursorThemeEnabled = chkCursorThemeEnabled.state == .on
        settings.cursorReplaceHand = chkCursorReplaceHand.state == .on
        settings.cursorRandomEnabled = chkCursorRandomEnabled.state == .on
        settings.cursorTrailEnabled = chkTrailEnabled.state == .on
        settings.cursorTrailRandomEnabled = chkTrailRandomColors.state == .on
        settings.cursorTrailRandomOrderEnabled = chkTrailRandomOrder.state == .on

        if settings.cursorRandomEnabled && !prevRandCur {
            CursorEngine.randomizeCursor(into: settings)
        }
        if settings.cursorTrailRandomEnabled && !prevRandTrail {
            TrailSpriteCache.randomizeTrailAndFourColors(into: settings)
        }

        suppressUI = true
        syncCursorControlsToSettings()
        syncTrailControlsToSettings()
        suppressUI = false

        previewView.needsDisplay = true
        garlandPreviewView.needsDisplay = true
        cursorPreviewView.invalidateCache()
        refreshCursorThemes()
        refreshLabels()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func cursorKindChanged() {
        guard !suppressUI else { return }
        settings.cursorKind = max(0, min(SnowSettings.cursorShapeCount, popCursorKind.indexOfSelectedItem))
        settings.cursorRandomEnabled = false
        suppressUI = true
        syncCursorControlsToSettings()
        suppressUI = false
        cursorPreviewView.needsDisplay = true
        refreshCursorThemes()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func cursorThemeChanged() {
        guard !suppressUI else { return }
        let idx = popCursorTheme.indexOfSelectedItem
        guard idx >= 0 && idx < 5 else { return }
        settings.cursorRandomEnabled = false
        settings.setActiveCursorTheme(idx)
        settings.setActiveCursorUseCustom(false)
        isCursorCustomOpen = false
        suppressUI = true
        syncCursorControlsToSettings()
        suppressUI = false
        cursorPreviewView.needsDisplay = true
        refreshCursorThemes()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func cursorCustomizeTapped() {
        isCursorCustomOpen = !isCursorCustomOpen
        if isCursorCustomOpen && !settings.activeCursorUseCustom() {
            let spec = CursorEngine.resolveVisualSpec(settings)
            settings.setActiveCursorPrimaryHex(spec.primaryHex)
            settings.setActiveCursorAccentHex(spec.accentHex)
            settings.setActiveCursorDecor(spec.decor)
            settings.setActiveCursorUseCustom(true)
        }
        suppressUI = true
        syncCursorControlsToSettings()
        suppressUI = false
        cursorPreviewView.needsDisplay = true
        refreshCursorThemes()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func cursorResetThemeTapped() {
        settings.cursorRandomEnabled = false
        settings.setActiveCursorUseCustom(false)
        isCursorCustomOpen = false
        suppressUI = true
        syncCursorControlsToSettings()
        suppressUI = false
        cursorPreviewView.needsDisplay = true
        refreshCursorThemes()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func cursorDecorChanged() {
        guard !suppressUI else { return }
        settings.cursorRandomEnabled = false
        settings.setActiveCursorUseCustom(true)
        settings.setActiveCursorDecor(max(0, min(4, popCursorDecor.indexOfSelectedItem)))
        suppressUI = true
        syncCursorControlsToSettings()
        suppressUI = false
        cursorPreviewView.needsDisplay = true
        refreshCursorThemes()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func cursorBrowseTapped() {
        let panel = NSOpenPanel()
        panel.canChooseFiles = true
        panel.canChooseDirectories = false
        panel.allowsMultipleSelection = false
        panel.allowedFileTypes = ["png", "ico", "cur", "icns", "jpg", "jpeg", "tiff", "gif"]
        if panel.runModal() == .OK, let url = panel.url {
            settings.cursorKind = 6
            settings.cursorCustomFilePath = url.path
            settings.cursorRandomEnabled = false
            suppressUI = true
            syncCursorControlsToSettings()
            suppressUI = false
            cursorPreviewView.needsDisplay = true
            refreshCursorThemes()
            settings.notifyChanged(saveImmediately: true)
        }
    }

    @objc private func cursorHotspotChanged() {
        guard !suppressUI else { return }
        settings.cursorCustomHotspot = max(0, min(2, popCursorHotspot.indexOfSelectedItem))
        cursorPreviewView.needsDisplay = true
        refreshCursorThemes()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func trailStyleChanged() {
        guard !suppressUI else { return }
        settings.cursorTrailRandomEnabled = false
        settings.cursorTrailStyle = max(0, min(SnowSettings.trailStyleCount - 1, popTrailStyle.indexOfSelectedItem))
        isTrailCustomOpen = settings.activeTrailUseCustom()
        suppressUI = true
        syncTrailControlsToSettings()
        suppressUI = false
        cursorPreviewView.invalidateCache()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func trailThemeChanged() {
        guard !suppressUI else { return }
        let idx = popTrailTheme.indexOfSelectedItem
        guard idx >= 0 && idx < 5 else { return }
        settings.cursorTrailRandomEnabled = false
        settings.setActiveTrailTheme(idx)
        settings.setActiveTrailUseCustom(false)
        isTrailCustomOpen = false
        suppressUI = true
        syncTrailControlsToSettings()
        suppressUI = false
        cursorPreviewView.invalidateCache()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func trailCustomModeTapped() {
        isTrailCustomOpen = !isTrailCustomOpen
        if isTrailCustomOpen && !settings.activeTrailUseCustom() {
            let pal = TrailSpriteCache.resolvePalette(settings).palette4
            for i in 0..<4 { settings.setActiveTrailColorHex(slot: i, hex: pal[i]) }
            settings.setActiveTrailUseCustom(true)
        }
        settings.cursorTrailRandomEnabled = false
        suppressUI = true
        syncTrailControlsToSettings()
        suppressUI = false
        cursorPreviewView.invalidateCache()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func trailResetThemeTapped() {
        settings.cursorTrailRandomEnabled = false
        settings.setActiveTrailUseCustom(false)
        isTrailCustomOpen = false
        suppressUI = true
        syncTrailControlsToSettings()
        suppressUI = false
        cursorPreviewView.invalidateCache()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func garlandEffectChanged() {
        guard !suppressUI else { return }
        settings.garlandEffectMode = max(0, min(4, popGarlandEffect.indexOfSelectedItem))
        garlandPreviewView.needsDisplay = true
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func garlandColorModeChanged() {
        guard !suppressUI else { return }
        settings.garlandColorMode = max(0, min(4, popGarlandColor.indexOfSelectedItem))
        garlandPreviewView.needsDisplay = true
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func garlandResPresetChanged() {
        guard !suppressUI else { return }
        let idx = popGarlandResPreset.indexOfSelectedItem
        suppressUI = true
        if idx == 0 {
            settings.garlandAutoResolution = true
            chkGarlandAutoRes.state = .on
            let scr = currentPrimaryScreenMetrics()
            tfGarlandW.stringValue = "\(scr.physW)"
            tfGarlandH.stringValue = "\(scr.physH)"
            tfGarlandW.isEnabled = false
            tfGarlandH.isEnabled = false
        } else {
            settings.garlandAutoResolution = false
            chkGarlandAutoRes.state = .off
            tfGarlandW.isEnabled = true
            tfGarlandH.isEnabled = true
            switch idx {
            case 1: settings.garlandTargetWidth = 1280; settings.garlandTargetHeight = 720
            case 2: settings.garlandTargetWidth = 1366; settings.garlandTargetHeight = 768
            case 3: settings.garlandTargetWidth = 1920; settings.garlandTargetHeight = 1080
            case 4: settings.garlandTargetWidth = 2560; settings.garlandTargetHeight = 1440
            case 5: settings.garlandTargetWidth = 3840; settings.garlandTargetHeight = 2160
            default: break
            }
            tfGarlandW.stringValue = "\(settings.garlandTargetWidth)"
            tfGarlandH.stringValue = "\(settings.garlandTargetHeight)"
        }
        suppressUI = false
        refreshLabels()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func fpsChipTapped(_ sender: NSButton) {
        suppressUI = true
        chkUncapped.state = .off
        tfFps.isEnabled = true
        tfFps.stringValue = "\(sender.tag)"
        suppressUI = false

        settings.uncappedFps = false
        settings.targetFps = Double(sender.tag)
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func memChipTapped(_ sender: NSButton) {
        settings.memoryBudgetMb = Double(sender.tag)
        settings.clamp()
        suppressUI = true
        tfMem.stringValue = "\(Int(settings.memoryBudgetMb.rounded()))"
        slMem.value = settings.memoryBudgetMb
        suppressUI = false
        refreshLabels()
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func lowSpecPresetTapped() {
        settings.applyLowSpecPreset()
        loadValues()
    }

    @objc private func togglePreviewBg() {
        previewView.lightBackground.toggle()
        btnPreviewBg.title = previewView.lightBackground ? "Фон: светлый" : "Фон: тёмный"
    }

    @objc private func hatModeChanged() {
        guard !suppressUI else { return }
        settings.hatMode = popHatMode.indexOfSelectedItem
        previewView.needsDisplay = true
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func colorWellChanged(_ sender: NSColorWell) {
        guard !suppressUI else { return }
        let hex = SnowSettings.hex(from: sender.color)
        switch sender.tag {
        case 1: settings.hatColorHex = hex
        case 2: settings.scarfColorHex = hex
        case 3: settings.stripeColorHex = hex
        case 4:
            settings.garlandCustomColorHex = hex
            settings.garlandColorMode = 4
            suppressUI = true
            popGarlandColor.selectItem(at: 4)
            suppressUI = false
            garlandPreviewView.needsDisplay = true
        case 10:
            settings.cursorRandomEnabled = false
            settings.setActiveCursorUseCustom(true)
            settings.setActiveCursorPrimaryHex(hex)
            suppressUI = true; syncCursorControlsToSettings(); suppressUI = false
            cursorPreviewView.needsDisplay = true
            refreshCursorThemes()
            settings.notifyChanged()
            return
        case 11:
            settings.cursorRandomEnabled = false
            settings.setActiveCursorUseCustom(true)
            settings.setActiveCursorAccentHex(hex)
            suppressUI = true; syncCursorControlsToSettings(); suppressUI = false
            cursorPreviewView.needsDisplay = true
            refreshCursorThemes()
            settings.notifyChanged()
            return
        case 20, 21, 22, 23:
            settings.cursorTrailRandomEnabled = false
            settings.setActiveTrailUseCustom(true)
            settings.setActiveTrailColorHex(slot: sender.tag - 20, hex: hex)
            suppressUI = true; syncTrailControlsToSettings(); suppressUI = false
            cursorPreviewView.invalidateCache()
            settings.notifyChanged()
            return
        default: break
        }
        if sender.tag <= 3 {
            settings.randomColors = false
            chkRandomColors.state = .off
            previewView.needsDisplay = true
        }
        settings.notifyChanged()
    }

    @objc private func swatchTapped(_ sender: NSButton) {
        let rowTag = (sender.tag >> 24) & 0xFF
        let hex = sender.tag & 0xFFFFFF
        let col = SnowSettings.nsColor(hex: hex)
        switch rowTag {
        case 1: settings.hatColorHex = hex; wellHat.color = col
        case 2: settings.scarfColorHex = hex; wellScarf.color = col
        case 3: settings.stripeColorHex = hex; wellStripe.color = col
        case 4:
            settings.garlandCustomColorHex = hex
            settings.garlandColorMode = 4
            wellGarlandColor.color = col
            suppressUI = true
            popGarlandColor.selectItem(at: 4)
            suppressUI = false
            garlandPreviewView.needsDisplay = true
            settings.notifyChanged(saveImmediately: true)
            return
        case 10:
            settings.cursorRandomEnabled = false
            settings.setActiveCursorUseCustom(true)
            settings.setActiveCursorPrimaryHex(hex)
            suppressUI = true; syncCursorControlsToSettings(); suppressUI = false
            cursorPreviewView.needsDisplay = true
            refreshCursorThemes()
            settings.notifyChanged(saveImmediately: true)
            return
        case 11:
            settings.cursorRandomEnabled = false
            settings.setActiveCursorUseCustom(true)
            settings.setActiveCursorAccentHex(hex)
            suppressUI = true; syncCursorControlsToSettings(); suppressUI = false
            cursorPreviewView.needsDisplay = true
            refreshCursorThemes()
            settings.notifyChanged(saveImmediately: true)
            return
        default: break
        }
        settings.randomColors = false
        chkRandomColors.state = .off
        previewView.needsDisplay = true
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func summonTapped() {
        onSpawnSnowman()
    }

    @objc private func checkUpdatesTapped() {
        startUpdateCheck()
    }

    @objc private func downloadUpdateTapped() {
        startUpdateDownloadAndApply()
    }

    func showFoundUpdate(_ info: UpdateInfo) {
        pendingUpdate = info
        pbUpdate.isHidden = true
        pbUpdate.doubleValue = 0
        btnDownloadUpdate.isEnabled = true
        let notes = info.releaseNotes.trimmingCharacters(in: .whitespacesAndNewlines)
        let previewNotes = notes.isEmpty ? "" : "\n\nЧто нового:\n" + String(notes.prefix(240))
        lblUpdateStatus.stringValue = "Доступна новая версия: \(info.version) (установлена v\(Updater.currentVersion)).\(previewNotes)"
    }

    func startUpdateCheck() {
        guard !isUpdateBusy else { return }
        let src = tfUpdateSource.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        settings.updateSource = src
        settings.notifyChanged(saveImmediately: true)

        isUpdateBusy = true
        pendingUpdate = nil
        btnCheckUpdates.isEnabled = false
        btnDownloadUpdate.isEnabled = false
        pbUpdate.isHidden = true
        lblUpdateStatus.stringValue = "Проверяем наличие обновлений..."

        Updater.checkForUpdate(source: src) { [weak self] res in
            guard let self = self else { return }
            self.isUpdateBusy = false
            self.btnCheckUpdates.isEnabled = true

            if !res.hasSource || !res.errorMessage.isEmpty {
                self.lblUpdateStatus.stringValue = res.errorMessage.isEmpty
                    ? "Не удалось проверить обновления."
                    : res.errorMessage
                return
            }

            if res.updateAvailable, let info = res.info {
                self.showFoundUpdate(info)
            } else {
                let ver = res.info?.version ?? Updater.currentVersion
                self.lblUpdateStatus.stringValue = "Установлена актуальная версия (v\(Updater.currentVersion), последняя на сервере: \(ver))."
            }
        }
    }

    func startUpdateDownloadAndApply() {
        guard !isUpdateBusy, let info = pendingUpdate else { return }
        isUpdateBusy = true
        btnCheckUpdates.isEnabled = false
        btnDownloadUpdate.isEnabled = false
        pbUpdate.doubleValue = 0
        pbUpdate.isHidden = false
        lblUpdateStatus.stringValue = "Скачиваем обновление \(info.version)..."

        Updater.downloadVerifyAndStage(
            info: info,
            progress: { [weak self] pct in
                guard let self = self else { return }
                self.pbUpdate.doubleValue = Double(pct)
                self.lblUpdateStatus.stringValue = "Скачиваем обновление \(info.version): \(pct)%"
            },
            completion: { [weak self] result in
                guard let self = self else { return }
                switch result {
                case .failure(let err):
                    self.isUpdateBusy = false
                    self.btnCheckUpdates.isEnabled = true
                    self.btnDownloadUpdate.isEnabled = (self.pendingUpdate != nil)
                    self.pbUpdate.isHidden = true
                    self.lblUpdateStatus.stringValue = err
                case .success(let stagedAppUrl):
                    self.lblUpdateStatus.stringValue = "Проверка SHA-256 пройдена. Перезапускаем DesktopSnow..."
                    if Updater.launchApplyUpdateAndQuit(stagedAppUrl: stagedAppUrl) {
                        self.settings.save()
                        self.onRestartForUpdate()
                    } else {
                        self.isUpdateBusy = false
                        self.btnCheckUpdates.isEnabled = true
                        self.btnDownloadUpdate.isEnabled = true
                        self.lblUpdateStatus.stringValue = "Не удалось запустить установщик обновления. Проверьте права на запись в папку с приложением."
                    }
                }
            }
        )
    }

    @objc private func resetTapped() {
        let keepEnabled = settings.enabled
        settings.resetDefaults()
        settings.enabled = keepEnabled
        settings.notifyChanged(saveImmediately: true)
        loadValues()
    }

    @objc private func closeTapped() {
        settings.save()
        window?.close()
    }

    @objc private func quitTapped() {
        settings.save()
        onQuitApp()
    }

    func controlTextDidChange(_ obj: Notification) {
        applyTextField(obj.object as? NSTextField, clampBack: false)
    }

    func controlTextDidEndEditing(_ obj: Notification) {
        applyTextField(obj.object as? NSTextField, clampBack: true)
    }

    private func applyTextField(_ tf: NSTextField?, clampBack: Bool) {
        guard let tf = tf, !suppressUI else { return }
        if tf === tfUpdateSource {
            settings.updateSource = tfUpdateSource.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
            settings.notifyChanged(saveImmediately: clampBack)
            return
        }
        let val = Double(tf.stringValue.trimmingCharacters(in: .whitespaces))
        guard let v = val else { return }

        if tf === tfDensity {
            settings.density = v
            settings.clamp()
            suppressUI = true
            slDensity.value = min(500, max(10, settings.density))
            if clampBack { tf.stringValue = "\(Int(settings.density.rounded()))" }
            suppressUI = false
            settings.notifyChanged()
        } else if tf === tfFps {
            settings.targetFps = v
            settings.clamp()
            if clampBack {
                suppressUI = true
                tf.stringValue = "\(Int(settings.targetFps.rounded()))"
                suppressUI = false
            }
            settings.notifyChanged()
        } else if tf === tfMem {
            settings.memoryBudgetMb = v
            settings.clamp()
            suppressUI = true
            slMem.value = settings.memoryBudgetMb
            if clampBack { tf.stringValue = "\(Int(settings.memoryBudgetMb.rounded()))" }
            suppressUI = false
            refreshLabels()
            settings.notifyChanged()
        } else if tf === tfMinSec {
            settings.snowmanMinInterval = v
            settings.clamp()
            if clampBack {
                suppressUI = true
                tfMinSec.stringValue = "\(Int(settings.snowmanMinInterval.rounded()))"
                tfMaxSec.stringValue = "\(Int(settings.snowmanMaxInterval.rounded()))"
                suppressUI = false
            }
            settings.notifyChanged()
        } else if tf === tfMaxSec {
            settings.snowmanMaxInterval = v
            settings.clamp()
            if clampBack {
                suppressUI = true
                tfMaxSec.stringValue = "\(Int(settings.snowmanMaxInterval.rounded()))"
                suppressUI = false
            }
            settings.notifyChanged()
        } else if tf === tfLifeSec {
            settings.snowmanLifetime = v
            settings.clamp()
            if clampBack {
                suppressUI = true
                tfLifeSec.stringValue = "\(Int(settings.snowmanLifetime.rounded()))"
                suppressUI = false
            }
            settings.notifyChanged()
        } else if tf === tfGarlandW {
            settings.garlandAutoResolution = false
            settings.garlandTargetWidth = Int(v.rounded())
            settings.clamp()
            suppressUI = true
            chkGarlandAutoRes.state = .off
            selectMatchingGarlandResPreset(w: settings.garlandTargetWidth, h: settings.garlandTargetHeight)
            if clampBack { tfGarlandW.stringValue = "\(settings.garlandTargetWidth)" }
            suppressUI = false
            refreshLabels()
            settings.notifyChanged(saveImmediately: clampBack)
        } else if tf === tfGarlandH {
            settings.garlandAutoResolution = false
            settings.garlandTargetHeight = Int(v.rounded())
            settings.clamp()
            suppressUI = true
            chkGarlandAutoRes.state = .off
            selectMatchingGarlandResPreset(w: settings.garlandTargetWidth, h: settings.garlandTargetHeight)
            if clampBack { tfGarlandH.stringValue = "\(settings.garlandTargetHeight)" }
            suppressUI = false
            refreshLabels()
            settings.notifyChanged(saveImmediately: clampBack)
        }
    }
}
