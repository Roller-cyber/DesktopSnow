import AppKit
import CoreGraphics
import QuartzCore

final class OverlayWindow: NSWindow {
    private struct DirtyRect {
        var x1: Int
        var y1: Int
        var x2: Int
        var y2: Int
    }

    let monitorIndex: Int
    let cgBounds: CGRect

    private let widthPx: Int
    private let heightPx: Int
    private let backingScale: Double
    private let pixels: UnsafeMutablePointer<UInt32>
    private let rgbColorSpace = CGColorSpaceCreateDeviceRGB()
    private let bitmapInfo = CGBitmapInfo.byteOrder32Little.rawValue | CGImageAlphaInfo.premultipliedFirst.rawValue

    private var dirtyRects: [DirtyRect]
    private var dirtyCount = 0
    private var dirtyOverflow = false
    private var clearedWhilePaused = false

    private let canvasView = NSView()

    init(monitor: ScreenMonitorInfo) {
        self.monitorIndex = monitor.monitorIndex
        self.cgBounds = monitor.cgBounds
        self.widthPx = max(1, Int(monitor.cgBounds.width))
        self.heightPx = max(1, Int(monitor.cgBounds.height))
        self.backingScale = Double(max(1.0, monitor.backingScale))

        let total = widthPx * heightPx
        self.pixels = UnsafeMutablePointer<UInt32>.allocate(capacity: total)
        self.pixels.initialize(repeating: 0, count: total)
        self.dirtyRects = [DirtyRect](repeating: DirtyRect(x1: 0, y1: 0, x2: 0, y2: 0), count: 16_384)

        super.init(
            contentRect: monitor.appKitFrame,
            styleMask: .borderless,
            backing: .buffered,
            defer: false
        )

        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        ignoresMouseEvents = true
        isReleasedWhenClosed = false
        level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.floatingWindow)) + 2)
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]

        canvasView.wantsLayer = true
        canvasView.layer?.isOpaque = false
        canvasView.layer?.backgroundColor = NSColor.clear.cgColor
        canvasView.layer?.contentsGravity = .resize
        contentView = canvasView
    }

    deinit {
        pixels.deallocate()
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    func ensureLevel() {
        orderFrontRegardless()
    }

    func renderBlank() {
        if clearedWhilePaused { return }
        clearPreviousDirtyOrAll()
        presentFrame()
        clearedWhilePaused = true
    }

    func render(sim: SnowSimulation, memoryBudgetMb: Int) {
        render(
            sim: sim,
            settings: nil,
            animTime: 0,
            memoryBudgetMb: memoryBudgetMb,
            renderSnow: true,
            cursorTrail: nil,
            hideDesktopCursor: false
        )
    }

    func render(
        sim: SnowSimulation,
        settings: SnowSettings?,
        animTime: Double,
        renderSnow: Bool = true,
        cursorTrail: CursorTrailEngine? = nil,
        hideDesktopCursor: Bool = false
    ) {
        let memMb = Int((settings?.memoryBudgetMb ?? 128).rounded())
        render(
            sim: sim,
            settings: settings,
            animTime: animTime,
            memoryBudgetMb: memMb,
            renderSnow: renderSnow,
            cursorTrail: cursorTrail,
            hideDesktopCursor: hideDesktopCursor
        )
    }

    private func render(
        sim: SnowSimulation,
        settings: SnowSettings?,
        animTime: Double,
        memoryBudgetMb: Int,
        renderSnow: Bool,
        cursorTrail: CursorTrailEngine?,
        hideDesktopCursor: Bool
    ) {
        clearedWhilePaused = false
        ensureDirtyCapacity(memoryBudgetMb: memoryBudgetMb)
        clearPreviousDirtyOrAll()

        let ox = Int(cgBounds.minX)
        let oy = Int(cgBounds.minY)

        if let s = settings, s.garlandEnabled {
            GarlandRenderer.shared.renderMonitorGarland(
                monitorIndex: monitorIndex,
                pixels: pixels,
                widthPx: widthPx,
                heightPx: heightPx,
                backingScale: backingScale,
                settings: s,
                animTime: animTime,
                pushDirtyRect: { x1, y1, x2, y2 in
                    self.pushDirtyRect(x1: x1, y1: y1, x2: x2, y2: y2)
                }
            )
        }

        if renderSnow {
            // 1. Accumulated snowdrifts on visible ledges
            for s in sim.monitorSurfaces(monitorIndex) where !s.beingDragged {
                drawSurfaceDrift(ox: ox, oy: oy, s: s)
            }

            // 2. Crisp falling snowflakes (no semi-transparent trailing smudge)
            sim.withFlakes { flakes in
                for f in flakes where f.monitorIndex == monitorIndex {
                    let sp = f.isCrystal
                        ? SpriteCache.shared.crystal(for: Double(f.angle))
                        : SpriteCache.shared.radial(at: Int(f.spriteIndex))
                    let half = sp.size >> 1
                    let lx = Int(f.x.rounded()) - ox - half
                    let ly = Int(f.y.rounded()) - oy - half
                    blitSprite(x0: lx, y0: ly, sprite: sp, flakeAlpha: f.alpha)
                }
            }

            // 3. Crumbling snowman / shed snow chunks
            if sim.activeDebrisCount > 0 {
                drawDebris(sim.debris, ox: ox, oy: oy)
            }
        }

        // 4. Festive cursor trail
        if let trail = cursorTrail, let s = settings, s.cursorTrailEnabled, trail.activeCount > 0 {
            drawCursorTrail(ox: ox, oy: oy, trail: trail)
        }

        // 5. Desktop festive cursor overlay when user hovers outside Settings window
        if let s = settings, s.cursorThemeEnabled, !hideDesktopCursor {
            drawDesktopCursor(ox: ox, oy: oy, settings: s)
        }

        presentFrame()
    }

    private func drawDesktopCursor(ox: Int, oy: Int, settings: SnowSettings) {
        let mouseCG = WindowTracker.appKitPointToCG(NSEvent.mouseLocation)
        guard cgBounds.contains(mouseCG) else { return }

        let sp = CursorEngine.shared.overlayCursorSprite(for: settings)
        let lx = Int(mouseCG.x.rounded()) - ox - sp.hotX
        let ly = Int(mouseCG.y.rounded()) - oy - sp.hotY
        blitPremulBuffer(x0: lx, y0: ly, pixelsSrc: sp.pixels, srcSize: sp.size, alpha: 255)
    }

    private func drawCursorTrail(ox: Int, oy: Int, trail: CursorTrailEngine) {
        let items = trail.particles

        // Pass 1: Garland wire connecting linked bulbs along cursor path
        for i in 0..<items.count {
            let p = items[i]
            guard p.active && p.monitorIndex == monitorIndex && p.hasWirePrev else { continue }
            let prevSlot = p.wirePrevSlot
            guard prevSlot >= 0 && prevSlot < items.count else { continue }
            let prev = items[prevSlot]
            guard prev.active && prev.emitId == p.wirePrevEmitId else { continue }

            let alpha = min(p.alpha, prev.alpha)
            if alpha < 12 { continue }
            let wa = UInt8((Int(alpha) * 200) / 255)
            let wCol = premul(a: wa, r: 34, g: 96, b: 56)
            drawWireSegment(
                x0: Int(prev.x.rounded()) - ox,
                y0: Int(prev.y.rounded()) - oy,
                x1: Int(p.x.rounded()) - ox,
                y1: Int(p.y.rounded()) - oy,
                color: wCol
            )
        }

        // Pass 2: Trail stamps
        for i in 0..<items.count {
            let p = items[i]
            guard p.active && p.monitorIndex == monitorIndex && p.alpha > 0 else { continue }
            guard let sp = TrailSpriteCache.getSprite(kind: p.kind, variant: p.variant) else { continue }
            let half = sp.size >> 1
            let lx = Int(p.x.rounded()) - ox - half
            let ly = Int(p.y.rounded()) - oy - half
            blitPremulBuffer(x0: lx, y0: ly, pixelsSrc: sp.pixels, srcSize: sp.size, alpha: p.alpha)
        }
    }

    private func drawWireSegment(x0: Int, y0: Int, x1: Int, y1: Int, color: UInt32) {
        let minX = max(0, min(x0, x1) - 2)
        let minY = max(0, min(y0, y1) - 2)
        let maxX = min(widthPx, max(x0, x1) + 3)
        let maxY = min(heightPx, max(y0, y1) + 3)
        if maxX <= minX || maxY <= minY { return }
        pushDirtyRect(x1: minX, y1: minY, x2: maxX, y2: maxY)

        let dx = x1 - x0
        let dy = y1 - y0
        let steps = max(abs(dx), abs(dy))
        if steps <= 0 { return }

        for s in 0...steps {
            let t = Double(s) / Double(steps)
            let px = x0 + Int((Double(dx) * t).rounded())
            let py = y0 + Int((Double(dy) * t).rounded())
            for oy in 0...1 {
                let y = py + oy
                if y < 0 || y >= heightPx { continue }
                for ox in 0...1 {
                    let x = px + ox
                    if x < 0 || x >= widthPx { continue }
                    blendPixel(at: y * widthPx + x, src: color)
                }
            }
        }
    }

    private func ensureDirtyCapacity(memoryBudgetMb: Int) {
        let cap = memoryBudgetMb >= 512 ? 65_536 : (memoryBudgetMb >= 256 ? 32_768 : (memoryBudgetMb >= 128 ? 16_384 : 4_096))
        if dirtyRects.count != cap {
            clearPreviousDirtyOrAll()
            dirtyRects = [DirtyRect](repeating: DirtyRect(x1: 0, y1: 0, x2: 0, y2: 0), count: cap)
        }
    }

    private func drawSurfaceDrift(ox: Int, oy: Int, s: SurfaceState) {
        guard !s.columns.isEmpty && !s.visibleSpans.isEmpty else { return }
        let localTop = s.top - oy
        if localTop < 0 || localTop >= heightPx + 4 { return }

        for span in s.visibleSpans {
            let xStart = max(0, span.x1 - ox)
            let xEnd = min(widthPx - 1, span.x2 - ox)
            if xEnd <= xStart { continue }

            var maxLocalH: Float = 0
            let cStart = max(0, (span.x1 - s.left) / SurfaceState.stepPx)
            let cEnd = min(s.columnCount - 1, (span.x2 - s.left) / SurfaceState.stepPx)
            if cStart <= cEnd {
                for c in cStart...cEnd where s.columns[c] > maxLocalH {
                    maxLocalH = s.columns[c]
                }
            }
            if maxLocalH < 0.35 { continue }

            let dirtyTop = max(0, localTop - Int(ceil(maxLocalH)) - 3)
            let dirtyBottom = min(heightPx, localTop + 2)
            pushDirtyRect(x1: xStart, y1: dirtyTop, x2: xEnd + 1, y2: dirtyBottom)

            for lx in xStart...xEnd {
                let wx = Float(lx + ox)
                let fcol = (wx - Float(s.left)) / Float(SurfaceState.stepPx)
                let c0 = max(0, min(s.columnCount - 1, Int(fcol)))
                let c1 = min(s.columnCount - 1, c0 + 1)
                let frac = max(0, min(1, fcol - Float(c0)))

                let h = s.columns[c0] * (1 - frac) + s.columns[c1] * frac
                if h < 0.35 { continue }

                let topYf = Float(localTop) - h
                let yTop = Int(floor(topYf))
                let subCov = 1 - (topYf - Float(yTop))
                let yBase = min(heightPx - 1, localTop)

                if yTop >= 0 && yTop < heightPx {
                    let a = UInt8(min(230, max(0, Int(subCov * 210))))
                    let crestPx = premul(a: a, r: 162, g: 190, b: 220)
                    blendPixel(at: yTop * widthPx + lx, src: crestPx)
                }

                let lyStart = max(0, yTop + 1)
                if lyStart <= yBase {
                    for ly in lyStart...yBase {
                        let distFromTop = Float(ly) - topYf
                        let distFromBase = Float(localTop - ly)
                        let px: UInt32
                        if distFromTop < 1.35 {
                            px = premul(a: 246, r: 232, g: 242, b: 252)
                        } else if distFromBase <= 0.8 && h >= 3.2 {
                            px = premul(a: 242, r: 214, g: 228, b: 244)
                        } else {
                            px = premul(a: 252, r: 254, g: 255, b: 255)
                        }
                        pixels[ly * widthPx + lx] = px
                    }
                }
            }
        }
    }

    private func drawDebris(_ debris: [DebrisParticle], ox: Int, oy: Int) {
        var minX = widthPx
        var minY = heightPx
        var maxX = 0
        var maxY = 0
        var any = false

        for p in debris where p.active && p.monitorIndex == monitorIndex {
            any = true
            let lx = Int(p.x) - ox
            let ly = Int(p.y) - oy
            let pad = Int(ceil(p.size)) + 8
            minX = min(minX, lx - pad)
            minY = min(minY, ly - pad)
            maxX = max(maxX, lx + pad)
            maxY = max(maxY, ly + pad)
        }
        guard any else { return }

        minX = max(0, minX)
        minY = max(0, minY)
        maxX = min(widthPx, maxX)
        maxY = min(heightPx, maxY)
        guard maxX > minX && maxY > minY else { return }

        pushDirtyRect(x1: minX, y1: minY, x2: maxX, y2: maxY)

        guard let ctx = CGContext(
            data: pixels,
            width: widthPx,
            height: heightPx,
            bitsPerComponent: 8,
            bytesPerRow: widthPx * 4,
            space: rgbColorSpace,
            bitmapInfo: bitmapInfo) else {
            return
        }

        ctx.setAllowsAntialiasing(true)
        ctx.setShouldAntialias(true)
        ctx.translateBy(x: 0, y: CGFloat(heightPx))
        ctx.scaleBy(x: 1, y: -1)
        ctx.clip(to: CGRect(x: minX, y: minY, width: maxX - minX, height: maxY - minY))

        for p in debris where p.active && p.monitorIndex == monitorIndex {
            let ratio = p.life / p.maxLife
            let fade: CGFloat = ratio < 0.65 ? 1 : CGFloat(max(0, (1 - ratio) / 0.35))
            if fade < 0.02 { continue }

            ctx.saveGState()
            ctx.translateBy(x: CGFloat(p.x) - CGFloat(ox), y: CGFloat(p.y) - CGFloat(oy))
            ctx.rotate(by: CGFloat(p.angle))

            let mainCg = p.color.withAlphaComponent(fade).cgColor
            let accCg = p.accent.withAlphaComponent(fade).cgColor

            switch p.kind {
            case .snowChunk:
                let r = CGFloat(p.size)
                let rect = CGRect(x: -r, y: -r, width: r * 2, height: r * 2)
                ctx.setFillColor(mainCg)
                ctx.fillEllipse(in: rect)
                if r >= 3.2 {
                    ctx.setStrokeColor(accCg)
                    ctx.setLineWidth(max(1, r * 0.16))
                    ctx.strokeEllipse(in: rect)
                }

            case .carrot:
                let len = CGFloat(p.size)
                ctx.setFillColor(mainCg)
                ctx.setStrokeColor(accCg)
                ctx.setLineWidth(1)
                ctx.move(to: CGPoint(x: -len * 0.4, y: -3.2))
                ctx.addLine(to: CGPoint(x: len * 0.8, y: 0))
                ctx.addLine(to: CGPoint(x: -len * 0.4, y: 3.2))
                ctx.closePath()
                ctx.drawPath(using: .fillStroke)

            case .topHat:
                ctx.setFillColor(mainCg)
                ctx.fill(CGRect(x: -12, y: 2, width: 24, height: 4))
                ctx.fill(CGRect(x: -8, y: -12, width: 16, height: 15))
                ctx.setFillColor(accCg)
                ctx.fill(CGRect(x: -8, y: -1, width: 16, height: 3.2))

            case .beanie:
                ctx.setFillColor(mainCg)
                ctx.move(to: CGPoint(x: -9.8, y: 0.5))
                ctx.addCurve(to: CGPoint(x: 9.8, y: 0.5),
                             control1: CGPoint(x: -8.5, y: -11.5),
                             control2: CGPoint(x: 8.5, y: -11.5))
                ctx.closePath()
                ctx.fillPath()
                ctx.setFillColor(accCg)
                ctx.fill(CGRect(x: -10.5, y: -1, width: 21, height: 4.5))
                ctx.setFillColor(srgbCG(250 / 255, 252 / 255, 1, fade))
                ctx.fillEllipse(in: CGRect(x: -3.5, y: -13, width: 7, height: 7))

            case .scarfPiece:
                ctx.setFillColor(mainCg)
                let path = CGPath(roundedRect: CGRect(x: -8, y: -3, width: 16, height: 6), cornerWidth: 2, cornerHeight: 2, transform: nil)
                ctx.addPath(path)
                ctx.fillPath()
                ctx.setFillColor(accCg)
                ctx.fill(CGRect(x: -2, y: -3, width: 3, height: 6))

            case .coal:
                let r = CGFloat(p.size)
                ctx.setFillColor(mainCg)
                ctx.fillEllipse(in: CGRect(x: -r, y: -r, width: r * 2, height: r * 2))

            case .twig:
                ctx.setStrokeColor(mainCg)
                ctx.setLineWidth(2.2)
                ctx.setLineCap(.round)
                ctx.move(to: CGPoint(x: -8, y: 0))
                ctx.addLine(to: CGPoint(x: 8, y: 0))
                ctx.move(to: CGPoint(x: 2, y: 0))
                ctx.addLine(to: CGPoint(x: 7, y: -4.5))
                ctx.strokePath()
            }

            ctx.restoreGState()
        }
    }

    private func blitSprite(x0: Int, y0: Int, sprite: SnowflakeSprite, flakeAlpha: UInt8) {
        blitPremulBuffer(x0: x0, y0: y0, pixelsSrc: sprite.pixels, srcSize: sprite.size, alpha: flakeAlpha)
    }

    private func blitPremulBuffer(x0: Int, y0: Int, pixelsSrc: [UInt32], srcSize: Int, alpha: UInt8) {
        let sz = srcSize
        let xStart = x0 < 0 ? -x0 : 0
        let yStart = y0 < 0 ? -y0 : 0
        let xEnd = x0 + sz > widthPx ? widthPx - x0 : sz
        let yEnd = y0 + sz > heightPx ? heightPx - y0 : sz
        if xStart >= xEnd || yStart >= yEnd { return }

        pushDirtyRect(x1: x0 + xStart, y1: y0 + yStart, x2: x0 + xEnd, y2: y0 + yEnd)

        let alphaMul = UInt32(alpha) + 1
        pixelsSrc.withUnsafeBufferPointer { srcBuf in
            guard let srcPtr = srcBuf.baseAddress else { return }
            for sy in yStart..<yEnd {
                let rowBase = (y0 + sy) * widthPx + x0
                let srcRow = sy * sz
                for sx in xStart..<xEnd {
                    let spx = srcPtr[srcRow + sx]
                    if spx == 0 { continue }

                    let sa = ((spx >> 24) * alphaMul) >> 8
                    if sa == 0 { continue }

                    let sr = (((spx >> 16) & 0xFF) * alphaMul) >> 8
                    let sg = (((spx >> 8) & 0xFF) * alphaMul) >> 8
                    let sb = ((spx & 0xFF) * alphaMul) >> 8
                    let src = (sa << 24) | (sr << 16) | (sg << 8) | sb

                    let idx = rowBase + sx
                    let dst = pixels[idx]
                    if dst == 0 {
                        pixels[idx] = src
                    } else {
                        let inv = 256 &- sa
                        let oa = min(255, sa + (((dst >> 24) * inv) >> 8))
                        let or_ = min(oa, sr + ((((dst >> 16) & 0xFF) * inv) >> 8))
                        let og = min(oa, sg + ((((dst >> 8) & 0xFF) * inv) >> 8))
                        let ob = min(oa, sb + (((dst & 0xFF) * inv) >> 8))
                        pixels[idx] = (oa << 24) | (or_ << 16) | (og << 8) | ob
                    }
                }
            }
        }
    }

    @inline(__always)
    private func blendPixel(at index: Int, src: UInt32) {
        let dst = pixels[index]
        if dst == 0 {
            pixels[index] = src
            return
        }
        let sa = src >> 24
        if sa == 0 { return }
        let inv = 256 &- sa
        let oa = min(255, sa + (((dst >> 24) * inv) >> 8))
        let or_ = min(oa, ((src >> 16) & 0xFF) + ((((dst >> 16) & 0xFF) * inv) >> 8))
        let og = min(oa, ((src >> 8) & 0xFF) + ((((dst >> 8) & 0xFF) * inv) >> 8))
        let ob = min(oa, (src & 0xFF) + (((dst & 0xFF) * inv) >> 8))
        pixels[index] = (oa << 24) | (or_ << 16) | (og << 8) | ob
    }

    @inline(__always)
    private func premul(a: UInt8, r: UInt8, g: UInt8, b: UInt8) -> UInt32 {
        let mul = UInt32(a) + 1
        let pr = (UInt32(r) * mul) >> 8
        let pg = (UInt32(g) * mul) >> 8
        let pb = (UInt32(b) * mul) >> 8
        return (UInt32(a) << 24) | (pr << 16) | (pg << 8) | pb
    }

    private func pushDirtyRect(x1: Int, y1: Int, x2: Int, y2: Int) {
        if dirtyOverflow { return }
        if dirtyCount >= dirtyRects.count {
            dirtyOverflow = true
            return
        }
        dirtyRects[dirtyCount] = DirtyRect(
            x1: max(0, x1),
            y1: max(0, y1),
            x2: min(widthPx, x2),
            y2: min(heightPx, y2)
        )
        dirtyCount += 1
    }

    private func clearPreviousDirtyOrAll() {
        if dirtyOverflow {
            pixels.assign(repeating: 0, count: widthPx * heightPx)
            dirtyOverflow = false
            dirtyCount = 0
            return
        }

        for i in 0..<dirtyCount {
            let r = dirtyRects[i]
            let len = r.x2 - r.x1
            if len <= 0 { continue }
            for y in r.y1..<r.y2 {
                let row = pixels.advanced(by: y * widthPx + r.x1)
                row.assign(repeating: 0, count: len)
            }
        }
        dirtyCount = 0
    }

    private func presentFrame() {
        autoreleasepool {
            guard let ctx = CGContext(
                data: pixels,
                width: widthPx,
                height: heightPx,
                bitsPerComponent: 8,
                bytesPerRow: widthPx * 4,
                space: rgbColorSpace,
                bitmapInfo: bitmapInfo),
                  let image = ctx.makeImage() else {
                return
            }
            CATransaction.begin()
            CATransaction.setDisableActions(true)
            canvasView.layer?.contents = image
            CATransaction.commit()
        }
    }
}
