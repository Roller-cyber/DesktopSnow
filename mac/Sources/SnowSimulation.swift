import AppKit
import CoreGraphics
import Foundation

enum DebrisKind {
    case snowChunk
    case carrot
    case topHat
    case beanie
    case scarfPiece
    case coal
    case twig
}

struct Snowflake {
    var x: Float
    var y: Float
    var prevX: Float
    var prevY: Float
    var baseVy: Float
    var vxDrift: Float
    var mouseVx: Float
    var mouseVy: Float
    var phase: Float
    var freq: Float
    var phase2: Float
    var freq2: Float
    var swayAmp: Float
    var angle: Float
    var spinSpeed: Float
    var isCrystal: Bool
    var spriteIndex: UInt8
    var layer: UInt8
    var baseAlpha: UInt8
    var alpha: UInt8
    var monitorIndex: Int
    var ignoreLedgeUntilY: Float
}

struct DebrisParticle {
    var active: Bool
    var kind: DebrisKind
    var monitorIndex: Int
    var x: Float
    var y: Float
    var vx: Float
    var vy: Float
    var angle: Float
    var angularVel: Float
    var size: Float
    var life: Float
    var maxLife: Float
    var color: NSColor
    var accent: NSColor
    var bouncesLeft: UInt8
    var ignoreLedgeUntilY: Float
}

struct SnowmanStyle {
    var hasTopHat: Bool
    var hatColor: NSColor
    var hatRibbonColor: NSColor
    var scarfColor: NSColor
    var scarfStripeColor: NSColor
    var beanieColor: NSColor
}

final class SurfaceState {
    static let stepPx = 2

    let key: Int64
    var windowId: Int64
    var monitorIndex: Int
    var left: Int
    var top: Int
    var right: Int
    var bottom: Int
    var isBottomDock: Bool
    var seenThisScan: Bool = true
    var beingDragged: Bool = false

    var columns: [Float]
    var visibleMask: [Bool]
    var visibleSpans: [LedgeSpan]

    var columnCount: Int { columns.count }

    init(
        key: Int64,
        windowId: Int64,
        monitorIndex: Int,
        left: Int,
        top: Int,
        right: Int,
        bottom: Int,
        isBottomDock: Bool,
        colCount: Int,
        visibleSpans: [LedgeSpan]
    ) {
        self.key = key
        self.windowId = windowId
        self.monitorIndex = monitorIndex
        self.left = left
        self.top = top
        self.right = right
        self.bottom = bottom
        self.isBottomDock = isBottomDock
        self.columns = [Float](repeating: 0, count: max(1, colCount))
        self.visibleMask = [Bool](repeating: false, count: max(1, colCount))
        self.visibleSpans = visibleSpans
    }
}

struct SimConfigSnapshot {
    var densityPercent: Double
    var flakeSize: Double
    var fallSpeed: Double
    var wind: Double
    var turbulence: Double
    var maxWindowPile: Int
    var maxBottomPile: Int
    var mouseSwirl: Bool
    var memoryBudgetMb: Int
}

final class SnowSimulation {
    private(set) var monitors: [ScreenMonitorInfo]
    private var monitorPaused: [Bool]
    private var surfaces: [Int64: SurfaceState] = [:]
    private var surfacesByMonitor: [[SurfaceState]]

    private var flakes: [Snowflake] = []
    private var monitorFlakeTargets: [Int]

    private(set) var debris: [DebrisParticle] = []
    private(set) var activeDebrisCount: Int = 0
    var activeFlakeCount: Int { flakes.count }

    private var config: SimConfigSnapshot
    private var time: Float = 0
    private var currentWind: Float = 0
    private var gustPulse: Float = 0

    private var prevCursorX: Float = 0
    private var prevCursorY: Float = 0
    private var hasPrevCursor = false
    private var cursorVx: Float = 0
    private var cursorVy: Float = 0

    init(monitors: [ScreenMonitorInfo], config: SimConfigSnapshot) {
        self.monitors = monitors
        self.monitorPaused = [Bool](repeating: false, count: monitors.count)
        self.surfacesByMonitor = [[SurfaceState]](repeating: [], count: monitors.count)
        self.monitorFlakeTargets = [Int](repeating: 0, count: monitors.count)
        self.config = config

        let debrisCap = Self.debrisCapacity(for: config.memoryBudgetMb)
        self.debris = [DebrisParticle](repeating: Self.emptyDebris(), count: debrisCap)
        SpriteCache.shared.ensureBuilt(sizeScale: config.flakeSize, memoryBudgetMb: config.memoryBudgetMb)
        resizeFlakePool(preserveExisting: false)
    }

    private static func emptyDebris() -> DebrisParticle {
        DebrisParticle(
            active: false,
            kind: .snowChunk,
            monitorIndex: 0,
            x: 0, y: 0, vx: 0, vy: 0,
            angle: 0, angularVel: 0, size: 0,
            life: 0, maxLife: 1,
            color: .white, accent: .white,
            bouncesLeft: 0, ignoreLedgeUntilY: -100_000
        )
    }

    private static func debrisCapacity(for memoryBudgetMb: Int) -> Int {
        if memoryBudgetMb >= 512 { return 2048 }
        if memoryBudgetMb >= 256 { return 1024 }
        if memoryBudgetMb >= 128 { return 384 }
        return 128
    }

    func updateConfig(_ newConfig: SimConfigSnapshot) {
        config = newConfig
        SpriteCache.shared.ensureBuilt(sizeScale: config.flakeSize, memoryBudgetMb: config.memoryBudgetMb)

        let targetDebris = Self.debrisCapacity(for: config.memoryBudgetMb)
        if debris.count != targetDebris {
            var next = [DebrisParticle](repeating: Self.emptyDebris(), count: targetDebris)
            let copyCount = min(debris.count, targetDebris)
            for i in 0..<copyCount { next[i] = debris[i] }
            debris = next
            activeDebrisCount = debris.reduce(0) { $0 + ($1.active ? 1 : 0) }
        }

        resizeFlakePool(preserveExisting: true)
    }

    func setMovingWindow(_ windowId: Int64) {
        guard windowId != 0 else { return }
        for s in surfaces.values where s.windowId == windowId && !s.beingDragged {
            s.beingDragged = true
            shedSurfaceSnow(s, stride: 4)
            for i in 0..<s.columns.count { s.columns[i] = 0 }
        }
    }

    func clearAllDraggingFlags() {
        for s in surfaces.values {
            s.beingDragged = false
        }
    }

    func shakeAllSnow() {
        for s in surfaces.values {
            var i = 0
            while i < s.columns.count {
                if s.columns[i] > 2.5 && s.visibleMask[i] {
                    let wx = Float(s.left + i * SurfaceState.stepPx)
                    let vx = (Bool.random() ? -1.0 : Float(1.0)) * Float.random(in: 25...70)
                    spawnLooseFlake(monitorIndex: s.monitorIndex, x: wx, y: Float(s.top) - s.columns[i], vx: vx, vy: 25, ignoreUntilY: Float(s.top) + 6)
                }
                s.columns[i] = 0
                if i + 1 < s.columns.count { s.columns[i + 1] = 0 }
                if i + 2 < s.columns.count { s.columns[i + 2] = 0 }
                i += 3
            }
        }
    }

    private func resizeFlakePool(preserveExisting: Bool) {
        guard !monitors.isEmpty else {
            flakes = []
            return
        }

        var newTargets = [Int](repeating: 0, count: monitors.count)
        var total = 0
        for m in 0..<monitors.count {
            let mb = monitors[m].cgBounds
            let megapixels = Double(mb.width * mb.height) / 1_000_000.0
            let cnt = max(16, Int((megapixels * 90.0 * (config.densityPercent / 100.0)).rounded()))
            newTargets[m] = cnt
            total += cnt
        }
        monitorFlakeTargets = newTargets

        if !preserveExisting || flakes.isEmpty {
            var built: [Snowflake] = []
            built.reserveCapacity(total)
            for m in 0..<monitors.count {
                let mb = monitors[m].cgBounds
                for _ in 0..<newTargets[m] {
                    built.append(createFlake(monitorIndex: m, bounds: mb, randomY: true))
                }
            }
            flakes = built
            return
        }

        var byMon = [[Snowflake]](repeating: [], count: monitors.count)
        for f in flakes where f.monitorIndex >= 0 && f.monitorIndex < monitors.count {
            byMon[f.monitorIndex].append(f)
        }

        var rebuilt: [Snowflake] = []
        rebuilt.reserveCapacity(total)
        for m in 0..<monitors.count {
            let mb = monitors[m].cgBounds
            let existing = byMon[m]
            let keep = min(existing.count, newTargets[m])
            if keep > 0 { rebuilt.append(contentsOf: existing[0..<keep]) }
            if keep < newTargets[m] {
                for _ in keep..<newTargets[m] {
                    rebuilt.append(createFlake(monitorIndex: m, bounds: mb, randomY: true))
                }
            }
        }
        flakes = rebuilt
    }

    private func createFlake(monitorIndex: Int, bounds: CGRect, randomY: Bool) -> Snowflake {
        let roll = Int.random(in: 0..<100)
        let layer: UInt8
        let sprite: UInt8
        let isCrystal: Bool
        let baseAlpha: UInt8
        let baseVy: Float
        let sway: Float

        if roll < 38 {
            layer = 0
            sprite = UInt8.random(in: 0...3)
            baseAlpha = UInt8.random(in: 100...165)
            baseVy = Float.random(in: 34...60)
            sway = Float.random(in: 14...30)
        } else if roll < 78 {
            layer = 1
            sprite = UInt8.random(in: 4...8)
            baseAlpha = UInt8.random(in: 175...232)
            baseVy = Float.random(in: 58...92)
            sway = Float.random(in: 20...44)
        } else {
            layer = 2
            isCrystal = Int.random(in: 0..<100) < 32
            sprite = UInt8.random(in: 8...11)
            baseAlpha = UInt8.random(in: 215...255)
            baseVy = Float.random(in: 82...126)
            sway = Float.random(in: 26...56)
            let x = Float(bounds.minX) + Float.random(in: 0...1) * Float(bounds.width)
            let y = randomY
                ? Float(bounds.minY) + Float.random(in: 0...1) * Float(bounds.height)
                : Float(bounds.minY) - Float.random(in: 10...42)
            return Snowflake(
                x: x, y: y, prevX: x, prevY: y,
                baseVy: baseVy,
                vxDrift: Float.random(in: -7...7),
                mouseVx: 0, mouseVy: 0,
                phase: Float.random(in: 0...(2 * .pi)),
                freq: Float.random(in: 1.1...3.0),
                phase2: Float.random(in: 0...(2 * .pi)),
                freq2: Float.random(in: 0.55...1.65),
                swayAmp: sway,
                angle: Float.random(in: 0...(.pi)),
                spinSpeed: Float.random(in: -1.3...1.3),
                isCrystal: isCrystal,
                spriteIndex: sprite,
                layer: layer,
                baseAlpha: baseAlpha,
                alpha: baseAlpha,
                monitorIndex: monitorIndex,
                ignoreLedgeUntilY: -100_000
            )
        }

        let x = Float(bounds.minX) + Float.random(in: 0...1) * Float(bounds.width)
        let y = randomY
            ? Float(bounds.minY) + Float.random(in: 0...1) * Float(bounds.height)
            : Float(bounds.minY) - Float.random(in: 10...42)
        return Snowflake(
            x: x, y: y, prevX: x, prevY: y,
            baseVy: baseVy,
            vxDrift: Float.random(in: -7...7),
            mouseVx: 0, mouseVy: 0,
            phase: Float.random(in: 0...(2 * .pi)),
            freq: Float.random(in: 1.1...3.0),
            phase2: Float.random(in: 0...(2 * .pi)),
            freq2: Float.random(in: 0.55...1.65),
            swayAmp: sway,
            angle: 0,
            spinSpeed: 0,
            isCrystal: false,
            spriteIndex: sprite,
            layer: layer,
            baseAlpha: baseAlpha,
            alpha: baseAlpha,
            monitorIndex: monitorIndex,
            ignoreLedgeUntilY: -100_000
        )
    }

    private func spawnLooseFlake(monitorIndex: Int, x: Float, y: Float, vx: Float, vy: Float, ignoreUntilY: Float) {
        let scaleClamped = Float(min(1.6, max(0.7, config.flakeSize)))
        spawnDebris(DebrisParticle(
            active: true,
            kind: .snowChunk,
            monitorIndex: monitorIndex,
            x: x, y: y, vx: vx, vy: vy,
            angle: 0,
            angularVel: Float.random(in: -2...2),
            size: Float.random(in: 2.4...4.8) * scaleClamped,
            life: 0,
            maxLife: Float.random(in: 1.6...2.6),
            color: NSColor(white: 1, alpha: 0.94),
            accent: NSColor(srgbRed: 184 / 255, green: 208 / 255, blue: 232 / 255, alpha: 0.69),
            bouncesLeft: 0,
            ignoreLedgeUntilY: ignoreUntilY
        ))
    }

    func applyWindowSnapshot(_ snapshot: WindowScanSnapshot) {
        for m in 0..<min(monitors.count, snapshot.monitors.count) {
            monitorPaused[m] = snapshot.monitors[m].isFullscreenCovered
            surfacesByMonitor[m].removeAll(keepingCapacity: true)
        }

        for s in surfaces.values { s.seenThisScan = false }

        for det in snapshot.ledges {
            let width = det.right - det.left
            let colCount = max(1, (width + SurfaceState.stepPx - 1) / SurfaceState.stepPx)

            if let existing = surfaces[det.key] {
                existing.seenThisScan = true
                let dx = det.left - existing.left
                let dy = det.top - existing.top
                let dw = (det.right - det.left) - (existing.right - existing.left)
                let smoothMove = abs(dx) <= 45 && abs(dy) <= 35 && abs(dw) <= 6

                if smoothMove && existing.columnCount == colCount {
                    let moveDist = abs(dx) + abs(dy)
                    if moveDist > 16 {
                        let shedRatio = min(0.45, Float(moveDist - 12) * 0.015)
                        for c in 0..<colCount where existing.columns[c] > 3 {
                            let shed = existing.columns[c] * shedRatio
                            existing.columns[c] -= shed
                            if c % 5 == 0 && Int.random(in: 0..<100) < 45 {
                                spawnLooseFlake(
                                    monitorIndex: det.monitorIndex,
                                    x: Float(det.left + c * SurfaceState.stepPx),
                                    y: Float(det.top) - existing.columns[c],
                                    vx: Float(-dx) * 1.8 + Float.random(in: -17.5...17.5),
                                    vy: Float.random(in: 15...45),
                                    ignoreUntilY: Float(det.top) + 8
                                )
                            }
                        }
                    }
                } else {
                    shedSurfaceSnow(existing, stride: 7)
                    existing.columns = [Float](repeating: 0, count: colCount)
                    existing.visibleMask = [Bool](repeating: false, count: colCount)
                }

                existing.left = det.left
                existing.top = det.top
                existing.right = det.right
                existing.bottom = det.bottom
                existing.isBottomDock = det.isBottomDock
                existing.monitorIndex = det.monitorIndex
                existing.visibleSpans = det.visibleSpans
                existing.beingDragged = false
                updateVisibilityMask(existing)

                if existing.monitorIndex >= 0 && existing.monitorIndex < monitors.count {
                    surfacesByMonitor[existing.monitorIndex].append(existing)
                }
            } else {
                let created = SurfaceState(
                    key: det.key,
                    windowId: det.windowId,
                    monitorIndex: det.monitorIndex,
                    left: det.left,
                    top: det.top,
                    right: det.right,
                    bottom: det.bottom,
                    isBottomDock: det.isBottomDock,
                    colCount: colCount,
                    visibleSpans: det.visibleSpans
                )
                updateVisibilityMask(created)
                surfaces[det.key] = created
                if created.monitorIndex >= 0 && created.monitorIndex < monitors.count {
                    surfacesByMonitor[created.monitorIndex].append(created)
                }
            }
        }

        let deadKeys = surfaces.compactMap { $0.value.seenThisScan ? nil : $0.key }
        for k in deadKeys {
            if let s = surfaces.removeValue(forKey: k) {
                shedSurfaceSnow(s, stride: 8)
            }
        }
    }

    private func updateVisibilityMask(_ s: SurfaceState) {
        let len = s.visibleMask.count
        let oldMask = s.visibleMask
        for i in 0..<len { s.visibleMask[i] = false }

        for span in s.visibleSpans {
            let c1 = max(0, (span.x1 - s.left) / SurfaceState.stepPx)
            let c2 = min(len - 1, (span.x2 - s.left) / SurfaceState.stepPx)
            if c1 <= c2 {
                for c in c1...c2 { s.visibleMask[c] = true }
            }
        }

        for c in 0..<len where oldMask[c] && !s.visibleMask[c] {
            if s.columns[c] > 4 && c % 8 == 0 {
                spawnLooseFlake(
                    monitorIndex: s.monitorIndex,
                    x: Float(s.left + c * SurfaceState.stepPx),
                    y: Float(s.top) - s.columns[c] * 0.5,
                    vx: Float.random(in: -20...20),
                    vy: 18,
                    ignoreUntilY: Float(s.top) + 6
                )
            }
            s.columns[c] = 0
        }
    }

    private func shedSurfaceSnow(_ s: SurfaceState, stride: Int) {
        var c = 0
        while c < s.columns.count {
            if s.visibleMask[c] && s.columns[c] > 2.2 {
                spawnLooseFlake(
                    monitorIndex: s.monitorIndex,
                    x: Float(s.left + c * SurfaceState.stepPx),
                    y: Float(s.top) - s.columns[c],
                    vx: Float.random(in: -17.5...17.5),
                    vy: Float.random(in: 15...40),
                    ignoreUntilY: Float(s.top) + 6
                )
            }
            c += stride
        }
    }

    func isMonitorPaused(_ m: Int) -> Bool {
        guard m >= 0 && m < monitorPaused.count else { return false }
        return monitorPaused[m]
    }

    func monitorSurfaces(_ m: Int) -> [SurfaceState] {
        guard m >= 0 && m < surfacesByMonitor.count else { return [] }
        return surfacesByMonitor[m]
    }

    func findSurface(byKey key: Int64) -> SurfaceState? {
        surfaces[key]
    }

    func snowmanCandidateLedges(requiredWidth: Int, requiredHeadroom: Int) -> [SurfaceState] {
        var res: [SurfaceState] = []
        for s in surfaces.values where !isMonitorPaused(s.monitorIndex) && !s.beingDragged {
            let mb = monitors[s.monitorIndex].cgBounds
            if s.top - Int(mb.minY) < requiredHeadroom { continue }
            if s.visibleSpans.contains(where: { $0.x2 - $0.x1 >= requiredWidth }) {
                res.append(s)
            }
        }
        return res
    }

    func triggerSnowmanCrumble(monitorIndex: Int, centerX: Float, baseY: Float, style: SnowmanStyle) {
        for _ in 0..<20 {
            let a = Float.random(in: 0...(2 * .pi))
            let spd = Float.random(in: 50...205)
            spawnDebris(DebrisParticle(
                active: true, kind: .snowChunk, monitorIndex: monitorIndex,
                x: centerX + Float.random(in: -14...14),
                y: baseY - Float.random(in: 18...73),
                vx: cos(a) * spd, vy: sin(a) * spd - 70,
                angle: 0, angularVel: Float.random(in: -2.5...2.5),
                size: Float.random(in: 2.2...5.0),
                life: 0, maxLife: Float.random(in: 1.25...1.95),
                color: .white,
                accent: NSColor(srgbRed: 176 / 255, green: 204 / 255, blue: 230 / 255, alpha: 0.8),
                bouncesLeft: 1, ignoreLedgeUntilY: -100_000
            ))
        }

        let tierY: [Float] = [-18, -46, -72]
        let tierCount = [7, 5, 4]
        let tierRadius: [Float] = [9.5, 7.5, 6.0]
        for t in 0..<3 {
            for _ in 0..<tierCount[t] {
                spawnDebris(DebrisParticle(
                    active: true, kind: .snowChunk, monitorIndex: monitorIndex,
                    x: centerX + Float.random(in: -10...10),
                    y: baseY + tierY[t] + Float.random(in: -6...6),
                    vx: Float.random(in: -97...97),
                    vy: Float.random(in: -205 ... -75),
                    angle: 0, angularVel: Float.random(in: -4...4),
                    size: tierRadius[t] * Float.random(in: 0.7...1.25),
                    life: 0, maxLife: Float.random(in: 1.75...2.35),
                    color: NSColor(srgbRed: 248 / 255, green: 252 / 255, blue: 1, alpha: 1),
                    accent: NSColor(srgbRed: 155 / 255, green: 184 / 255, blue: 214 / 255, alpha: 1),
                    bouncesLeft: 1, ignoreLedgeUntilY: -100_000
                ))
            }
        }

        // Carrot
        spawnDebris(DebrisParticle(
            active: true, kind: .carrot, monitorIndex: monitorIndex,
            x: centerX + 5, y: baseY - 72,
            vx: Float.random(in: 45...120), vy: Float.random(in: -200 ... -140),
            angle: 0.2, angularVel: 9, size: 11, life: 0, maxLife: 2.1,
            color: NSColor(srgbRed: 1, green: 122 / 255, blue: 26 / 255, alpha: 1),
            accent: NSColor(srgbRed: 204 / 255, green: 78 / 255, blue: 0, alpha: 1),
            bouncesLeft: 1, ignoreLedgeUntilY: -100_000
        ))

        // Hat
        spawnDebris(DebrisParticle(
            active: true, kind: style.hasTopHat ? .topHat : .beanie, monitorIndex: monitorIndex,
            x: centerX, y: baseY - 90,
            vx: Float.random(in: -45...45), vy: -175,
            angle: -0.1, angularVel: (Bool.random() ? 1 : -1) * 6.5,
            size: 16, life: 0, maxLife: 2.2,
            color: style.hasTopHat ? style.hatColor : style.beanieColor,
            accent: style.hasTopHat ? style.hatRibbonColor : style.scarfStripeColor,
            bouncesLeft: 1, ignoreLedgeUntilY: -100_000
        ))

        // Scarf pieces
        for i in 0..<2 {
            spawnDebris(DebrisParticle(
                active: true, kind: .scarfPiece, monitorIndex: monitorIndex,
                x: centerX + (i == 0 ? -8 : 10), y: baseY - 58,
                vx: (i == 0 ? -65 : 70) + Float.random(in: -20...20),
                vy: Float.random(in: -145 ... -95),
                angle: Float(i) * 0.8, angularVel: i == 0 ? -5 : 5.5,
                size: 14, life: 0, maxLife: 2.0,
                color: style.scarfColor, accent: style.scarfStripeColor,
                bouncesLeft: 1, ignoreLedgeUntilY: -100_000
            ))
        }

        // Twigs
        for i in 0..<2 {
            spawnDebris(DebrisParticle(
                active: true, kind: .twig, monitorIndex: monitorIndex,
                x: centerX + (i == 0 ? -24 : 24), y: baseY - 48,
                vx: i == 0 ? -95 : 95, vy: -110,
                angle: i == 0 ? -0.5 : 0.5, angularVel: i == 0 ? -7 : 7,
                size: 16, life: 0, maxLife: 1.9,
                color: NSColor(srgbRed: 107 / 255, green: 68 / 255, blue: 35 / 255, alpha: 1),
                accent: NSColor(srgbRed: 71 / 255, green: 44 / 255, blue: 21 / 255, alpha: 1),
                bouncesLeft: 1, ignoreLedgeUntilY: -100_000
            ))
        }

        // Coal buttons & eyes
        for i in 0..<4 {
            spawnDebris(DebrisParticle(
                active: true, kind: .coal, monitorIndex: monitorIndex,
                x: centerX + Float.random(in: -6...6), y: baseY - 35 - Float(i) * 11,
                vx: Float.random(in: -65...65), vy: Float.random(in: -190 ... -120),
                angle: 0, angularVel: Float.random(in: -5...5),
                size: 3.2, life: 0, maxLife: 1.8,
                color: NSColor(srgbRed: 34 / 255, green: 37 / 255, blue: 42 / 255, alpha: 1),
                accent: NSColor(srgbRed: 80 / 255, green: 85 / 255, blue: 96 / 255, alpha: 1),
                bouncesLeft: 1, ignoreLedgeUntilY: -100_000
            ))
        }
    }

    private func spawnDebris(_ p: DebrisParticle) {
        for i in 0..<debris.count where !debris[i].active {
            debris[i] = p
            activeDebrisCount += 1
            return
        }
        var oldest = 0
        var bestRatio: Float = -1
        for i in 0..<debris.count {
            let ratio = debris[i].life / debris[i].maxLife
            if ratio > bestRatio {
                bestRatio = ratio
                oldest = i
            }
        }
        if !debris.isEmpty { debris[oldest] = p }
    }

    func step(dt rawDt: Float) {
        guard rawDt > 0 else { return }
        let dt = min(rawDt, 0.08)
        time += dt

        let turb = Float(config.turbulence)
        let windStr = Float(config.wind)

        let gustWave = pow(max(0, sin(time * 0.23 + 0.7)), 3) * 28 * turb
        let gustDir: Float = sin(time * 0.09) >= 0 ? 1 : -1
        gustPulse += (gustWave * gustDir - gustPulse) * min(1, dt * 1.4)

        let targetWind = (sin(time * 0.19) * 22 + sin(time * 0.47 + 1.3) * 14 + sin(time * 1.32 + 2.7) * 7.5) * windStr
            + gustPulse * windStr
        currentWind += (targetWind - currentWind) * min(1, dt * 2.1)

        var curX: Float = 0
        var curY: Float = 0
        let hasCursor = config.mouseSwirl
        if hasCursor {
            let cgPt = WindowTracker.appKitPointToCG(NSEvent.mouseLocation)
            curX = Float(cgPt.x)
            curY = Float(cgPt.y)
            if hasPrevCursor {
                cursorVx = max(-650, min(650, (curX - prevCursorX) / dt))
                cursorVy = max(-650, min(650, (curY - prevCursorY) / dt))
            }
            prevCursorX = curX
            prevCursorY = curY
            hasPrevCursor = true
        }

        stepSurfaces(dt: dt)
        stepFlakes(dt: dt, hasCursor: hasCursor, curX: curX, curY: curY)
        stepDebris(dt: dt)
    }

    private func stepSurfaces(dt: Float) {
        for s in surfaces.values {
            if isMonitorPaused(s.monitorIndex) || s.beingDragged { continue }
            let maxH = Float(s.isBottomDock ? config.maxBottomPile : config.maxWindowPile)
            let invMax = 1.0 / max(1, maxH)

            for span in s.visibleSpans {
                let c1 = max(0, (span.x1 - s.left) / SurfaceState.stepPx)
                let c2 = min(s.columnCount - 1, (span.x2 - s.left) / SurfaceState.stepPx)
                if c2 <= c1 { continue }

                for c in c1...c2 {
                    var h = s.columns[c]
                    if h <= 0 { continue }
                    if h > maxH { h = max(maxH, h - 18 * dt) }

                    let norm = h * invMax
                    let meltScale: Float = s.isBottomDock ? 0.065 : 0.11
                    let melt = (0.006 * norm + meltScale * norm * norm) * dt
                    h -= melt
                    if h < 0.02 { h = 0 }

                    if h > maxH * 0.68 && abs(currentWind) > 22 && Int.random(in: 0..<2200) == 0 {
                        h -= 1.0
                        spawnLooseFlake(
                            monitorIndex: s.monitorIndex,
                            x: Float(s.left + c * SurfaceState.stepPx),
                            y: Float(s.top) - h,
                            vx: currentWind * 1.45,
                            vy: 8,
                            ignoreUntilY: Float(s.top) + 4
                        )
                    }
                    s.columns[c] = h
                }

                if c1 + 1 < c2 {
                    for c in (c1 + 1)..<c2 {
                        let h = s.columns[c]
                        if h <= 0.05 && s.columns[c - 1] <= 0.6 && s.columns[c + 1] <= 0.6 { continue }
                        let avg = (s.columns[c - 1] + h * 2 + s.columns[c + 1]) * 0.25
                        s.columns[c] += (avg - h) * min(1, dt * 1.1)
                    }
                }
            }
        }
    }

    private func stepFlakes(dt: Float, hasCursor: Bool, curX: Float, curY: Float) {
        let turb = Float(config.turbulence)
        let speedMul = Float(config.fallSpeed)
        let mouseDecay = exp(-2.4 * dt)

        for i in 0..<flakes.count {
            var f = flakes[i]
            let m = f.monitorIndex
            if isMonitorPaused(m) { continue }

            let mb = monitors[m].cgBounds
            f.prevX = f.x
            f.prevY = f.y

            let layerScale: Float = f.layer == 0 ? 0.58 : (f.layer == 1 ? 0.92 : 1.22)
            let spatialEddyX = sin(f.y * 0.0042 - time * 1.15 + f.x * 0.0011) * cos(f.x * 0.0028 + time * 0.72)
            let spatialEddyY = sin(f.x * 0.0055 + time * 1.4) * cos(f.y * 0.0048 - time * 0.85)

            let sway = sin(time * f.freq + f.phase) * f.swayAmp
                     + cos(time * f.freq2 + f.phase2) * (f.swayAmp * 0.48 * turb)

            let vx = currentWind * layerScale
                   + spatialEddyX * 26 * turb * layerScale
                   + f.vxDrift
                   + sway
                   + f.mouseVx

            var vy = f.baseVy * speedMul * (1 + (0.24 * sin(time * f.freq2 + f.phase2) + 0.18 * spatialEddyY) * turb)
            vy = max(f.baseVy * speedMul * 0.35, vy) + f.mouseVy

            if hasCursor && curX >= Float(mb.minX) && curX <= Float(mb.maxX) && curY >= Float(mb.minY) && curY <= Float(mb.maxY) {
                let dx = f.x - curX
                let dy = f.y - curY
                let d2 = dx * dx + dy * dy
                if d2 > 9 && d2 < 12_100 {
                    let dist = sqrt(d2)
                    let factor = 1 - dist / 110
                    let invD = 1 / dist
                    f.mouseVx += ((dx * invD * 85 - dy * invD * 65) * factor + cursorVx * factor * 0.35) * dt * 3.2
                    f.mouseVy += ((dy * invD * 55 + dx * invD * 45) * factor + cursorVy * factor * 0.25 - 28 * factor) * dt * 3.2
                }
            }

            f.mouseVx *= mouseDecay
            f.mouseVy *= mouseDecay
            f.x += vx * dt
            f.y += vy * dt

            if f.isCrystal {
                f.angle += (f.spinSpeed + spatialEddyX * 1.1 * turb) * dt
                let shimmer = 0.88 + 0.12 * sin(time * 4.2 + f.phase)
                f.alpha = UInt8(min(255, Int(Float(f.baseAlpha) * shimmer)))
            } else {
                f.alpha = f.baseAlpha
            }

            if f.x < Float(mb.minX) - 12 {
                f.x += Float(mb.width) + 24
                f.prevX = f.x
            } else if f.x > Float(mb.maxX) + 12 {
                f.x -= Float(mb.width) + 24
                f.prevX = f.x
            }

            var settled = false
            if f.layer > 0 && vy > 4 && f.y >= f.ignoreLedgeUntilY {
                let list = surfacesByMonitor[m]
                for s in list where !s.beingDragged {
                    if f.x < Float(s.left) || f.x >= Float(s.right) { continue }
                    if f.prevY > Float(s.top) + 3 || f.y < Float(s.top - config.maxBottomPile - 4) { continue }

                    let col = Int((f.x - Float(s.left)) / Float(SurfaceState.stepPx))
                    if col < 0 || col >= s.columnCount || !s.visibleMask[col] { continue }

                    let surfaceY = Float(s.top) - s.columns[col]
                    if f.prevY <= surfaceY + 3.5 && f.y >= surfaceY - 0.5 {
                        let localMax = computeLocalCap(s, col: col)
                        if s.columns[col] < localMax {
                            let deposit: Float = f.layer == 2 ? 5.4 : 3.6
                            depositSnow(s, col: col, amount: deposit, localCap: localMax)
                            settled = true
                            break
                        } else {
                            let dir = currentWind >= 0 ? 1 : -1
                            var slid = false
                            for step in 1...3 {
                                let nc = col + dir * step
                                if nc >= 0 && nc < s.columnCount && s.visibleMask[nc] {
                                    let nCap = computeLocalCap(s, col: nc)
                                    if s.columns[nc] + 0.5 < nCap {
                                        depositSnow(s, col: nc, amount: 1.4, localCap: nCap)
                                        slid = true
                                        settled = true
                                        break
                                    }
                                }
                            }
                            if !slid { f.ignoreLedgeUntilY = Float(s.top) + 8 }
                            break
                        }
                    }
                }
            }

            if settled || f.y > Float(mb.maxY) + 14 {
                flakes[i] = createFlake(monitorIndex: m, bounds: mb, randomY: false)
            } else {
                flakes[i] = f
            }
        }
    }

    private func computeLocalCap(_ s: SurfaceState, col: Int) -> Float {
        let maxH = Float(s.isBottomDock ? config.maxBottomPile : config.maxWindowPile)
        var distEdge = 20
        for span in s.visibleSpans {
            let c1 = (span.x1 - s.left) / SurfaceState.stepPx
            let c2 = (span.x2 - s.left) / SurfaceState.stepPx
            if col >= c1 && col <= c2 {
                distEdge = min(col - c1, c2 - col)
                break
            }
        }
        let edgeFactor: Float = distEdge >= 6 ? 1 : (0.18 + 0.82 * Float(distEdge) / 6.0)
        let wave = 0.86 + 0.14 * sin(Float(col) * 0.13 + Float(s.key & 0xFF) * 0.31)
        return maxH * edgeFactor * wave
    }

    private func depositSnow(_ s: SurfaceState, col: Int, amount: Float, localCap: Float) {
        let weights: [Float] = [0.09, 0.22, 0.38, 0.22, 0.09]
        for k in -2...2 {
            let tc = col + k
            if tc >= 0 && tc < s.columnCount && s.visibleMask[tc] {
                s.columns[tc] = min(localCap, s.columns[tc] + amount * weights[k + 2])
            }
        }

        for _ in 0..<3 {
            let start = max(1, col - 5)
            let end = min(s.columnCount - 2, col + 5)
            if start > end { continue }
            for c in start...end where s.visibleMask[c] {
                let h = s.columns[c]
                if s.visibleMask[c - 1] && h - s.columns[c - 1] > 0.85 {
                    let shift = (h - s.columns[c - 1] - 0.85) * 0.36
                    s.columns[c] -= shift
                    s.columns[c - 1] += shift
                }
                if s.visibleMask[c + 1] && h - s.columns[c + 1] > 0.85 {
                    let shift = (h - s.columns[c + 1] - 0.85) * 0.36
                    s.columns[c] -= shift
                    s.columns[c + 1] += shift
                }
            }
        }
    }

    private func stepDebris(dt: Float) {
        var active = 0
        for i in 0..<debris.count {
            var p = debris[i]
            if !p.active { continue }

            p.life += dt
            if p.life >= p.maxLife {
                p.active = false
                debris[i] = p
                continue
            }

            let mb = monitors[p.monitorIndex].cgBounds
            let prevY = p.y
            p.vy += 560 * dt
            p.vx += currentWind * 0.45 * dt
            p.x += p.vx * dt
            p.y += p.vy * dt
            p.angle += p.angularVel * dt

            if p.vy > 0 && p.y >= p.ignoreLedgeUntilY {
                let list = surfacesByMonitor[p.monitorIndex]
                for s in list where !s.beingDragged {
                    if p.x < Float(s.left) || p.x >= Float(s.right) { continue }
                    let col = Int((p.x - Float(s.left)) / Float(SurfaceState.stepPx))
                    if col < 0 || col >= s.columnCount || !s.visibleMask[col] { continue }

                    let surfaceY = Float(s.top) - s.columns[col]
                    if prevY <= surfaceY + 4 && p.y >= surfaceY - p.size * 0.35 {
                        if p.kind == .snowChunk && p.bouncesLeft == 0 {
                            let cap = computeLocalCap(s, col: col)
                            if s.columns[col] < cap {
                                depositSnow(s, col: col, amount: min(2.2, p.size * 0.45), localCap: cap)
                            }
                            p.active = false
                            break
                        } else if p.bouncesLeft > 0 {
                            p.y = surfaceY - p.size * 0.35
                            p.vy = -p.vy * 0.34
                            p.vx *= 0.62
                            p.angularVel *= 0.45
                            p.bouncesLeft -= 1
                            if p.kind == .snowChunk {
                                p.size *= 0.72
                                let cap = computeLocalCap(s, col: col)
                                if s.columns[col] < cap {
                                    depositSnow(s, col: col, amount: 1.4, localCap: cap)
                                }
                            }
                            break
                        }
                    }
                }
            }

            if p.y > Float(mb.maxY) + 30 {
                p.active = false
            }
            if p.active { active += 1 }
            debris[i] = p
        }
        activeDebrisCount = active
    }

    func withFlakes<T>(_ body: ([Snowflake]) -> T) -> T {
        body(flakes)
    }
}
