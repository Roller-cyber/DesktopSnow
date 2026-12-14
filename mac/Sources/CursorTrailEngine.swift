import Cocoa

enum TrailParticleKind: Int {
    case bulb = 0
    case candyCane = 1
    case cookieMan = 2
    case cookieStar = 3
    case cookieTree = 4
    case snowflake = 5
    case sparkle = 6
    case ornament = 7
}

struct TrailParticle {
    var active: Bool = false
    var emitId: UInt32 = 0
    var kind: TrailParticleKind = .bulb
    var monitorIndex: Int = 0
    var x: Float = 0
    var y: Float = 0
    var vx: Float = 0
    var vy: Float = 0
    var life: Float = 0
    var maxLife: Float = 1
    var variant: UInt8 = 0
    var alpha: UInt8 = 255
    var hasWirePrev: Bool = false
    var wirePrevSlot: Int = 0
    var wirePrevEmitId: UInt32 = 0
    var wirePrevX: Float = 0
    var wirePrevY: Float = 0
    var wireColor: UInt32 = 0xD220402E
}

struct TrailSprite {
    let size: Int
    var pixels: [UInt32] // Premultiplied BGRA little-endian (0xAARRGGBB)
}

private struct TrailMonitorRect {
    let monitorIndex: Int
    let bounds: CGRect
}

final class TrailSpriteCache {
    private static let lock = NSLock()
    private static var builtKey = ""

    private static var bulbs: [TrailSprite] = []
    private static var canes: [TrailSprite] = []
    private static var cookieMen: [TrailSprite] = []
    private static var cookieStars: [TrailSprite] = []
    private static var cookieTrees: [TrailSprite] = []
    private static var sparkles: [TrailSprite] = []
    private static var ornaments: [TrailSprite] = []
    private static var tintedFlakes: [TrailSprite] = []

    static func themeNames(forStyle style: Int) -> [String] {
        switch style {
        case 0: // Garland
            return [
                "Праздничное ассорти (разноцветная)",
                "Тёплый золотой уют",
                "Ледяной неон (голубой/бирюза)",
                "Красно-белая классика",
                "Изумруд и золото"
            ]
        case 1: // Candy Canes
            return [
                "Классическая (красно-белая)",
                "Мятно-снежная (мятный/белый)",
                "Зимний лёд (голубой/белый)",
                "Золотой леденец (золото/крем)",
                "Ягодная карамель (розовый/белый)"
            ]
        case 2: // Cookies
            return [
                "Пряничная классика (белая и красная глазурь)",
                "Мятный пряник (мята и золото)",
                "Зимний иней (голубая и белая)",
                "Шоколад и крем",
                "Ягодная глазурь (розовая/белая)"
            ]
        case 3: // Snowflakes
            return [
                "Морозный иней (белый/голубой)",
                "Северное сияние (голубой/мятный)",
                "Золотые кристаллы",
                "Аметистовый мороз (сиреневый)",
                "Зимний закат (розовый/белый)"
            ]
        case 4: // Sparkles
            return [
                "Золотой бенгальский огонь",
                "Праздничный салют (разноцветные)",
                "Серебристый мороз (голубой/белый)",
                "Изумрудное сияние",
                "Неоновый фейерверк"
            ]
        case 5: // Ornaments
            return [
                "Новогоднее ассорти (4 цвета)",
                "Рубин и золото",
                "Сапфир и серебро",
                "Изумруд и малахит",
                "Розовый перламутр"
            ]
        default: // 6: Holiday Mix
            return [
                "Праздничная классика",
                "Уютное золото и карамель",
                "Морозная зима",
                "Мятно-золотой микс",
                "Неоновая вечеринка"
            ]
        }
    }

    static func resolvePalette(_ s: SnowSettings) -> (palette4: [Int], primaryHex: Int, secondaryHex: Int) {
        let style = max(0, min(SnowSettings.trailStyleCount - 1, s.cursorTrailStyle))
        let useCustom = s.activeTrailUseCustom()
        let theme = max(0, min(4, s.activeTrailTheme()))

        if useCustom {
            let c0 = s.activeTrailColorHex(slot: 0)
            let c1 = s.activeTrailColorHex(slot: 1)
            let c2 = s.activeTrailColorHex(slot: 2)
            let c3 = s.activeTrailColorHex(slot: 3)
            return ([c0, c1, c2, c3], c0, c1)
        }

        switch style {
        case 1: // Candy Canes
            let prim: Int
            let sec: Int
            switch theme {
            case 1: prim = 0x24CE9B; sec = 0xFFFFFF
            case 2: prim = 0x38B2FF; sec = 0xFFFFFF
            case 3: prim = 0xF2A81D; sec = 0xFFF8DE
            case 4: prim = 0xF04E98; sec = 0xFFFFFF
            default: prim = 0xE83440; sec = 0xFFFFFF
            }
            return ([prim, sec, prim, sec], prim, sec)

        case 2: // Cookies
            let pal: [Int]
            switch theme {
            case 1: pal = [0x22DA9E, 0xFFD230, 0xFFFFFF, 0x109852]
            case 2: pal = [0x38C4FF, 0xFFFFFF, 0x2C74FF, 0xFFD648]
            case 3: pal = [0x3A180E, 0xFFF8E2, 0xEC2C44, 0xF8B03A]
            case 4: pal = [0xEE3692, 0xFFFFFF, 0xA248FF, 0x30D89E]
            default: pal = [0xE82A38, 0xFFFFFF, 0x20C456, 0xFFD230]
            }
            return (pal, pal[0], pal[1])

        case 3: // Snowflakes
            let pal: [Int]
            switch theme {
            case 1: pal = [0x40C2FF, 0x2EEEBC, 0x9A68FF, 0xFFFFFF]
            case 2: pal = [0xFFD42A, 0xFFFFFF, 0xFF8618, 0xFFE876]
            case 3: pal = [0xC45CFF, 0xFFFFFF, 0x7C44FF, 0xF8A2FF]
            case 4: pal = [0xFF529E, 0xFFFFFF, 0xFFBA6C, 0xC066FF]
            default: pal = [0xFFFFFF, 0x60E0FF, 0x205CE4, 0xC4F0FF]
            }
            return (pal, pal[0], pal[1])

        case 4: // Sparkles
            let pal: [Int]
            switch theme {
            case 1: pal = [0xFF364A, 0xFFD428, 0x2CE676, 0x38A2FF]
            case 2: pal = [0x4ED0FF, 0xFFFFFF, 0x347CFF, 0x70F8E0]
            case 3: pal = [0x24DE6C, 0xFFD834, 0xFFFFFF, 0x34ECCC]
            case 4: pal = [0xFF3EB2, 0x28EAFF, 0xAEFF30, 0xFFD22E]
            default: pal = [0xFFD62A, 0xFFFCEC, 0xFF7616, 0xEE2642]
            }
            return (pal, pal[0], pal[1])

        case 5: // Ornaments
            let pal: [Int]
            switch theme {
            case 1: pal = [0xE41C32, 0xFFCE24, 0xFFF8E1, 0xFA7222]
            case 2: pal = [0x2468FF, 0xFCFEFF, 0x38D8FF, 0x9254FF]
            case 3: pal = [0x14B250, 0xFFD42A, 0x26E2B8, 0xF8FFF4]
            case 4: pal = [0xEE2C86, 0xFFFCFF, 0xA64EFF, 0xFF9ABA]
            default: pal = [0xF22A3A, 0xFFCA1C, 0x22D45C, 0x3090FF]
            }
            return (pal, pal[0], pal[1])

        case 6: // Holiday Mix
            switch theme {
            case 1: let p = [0xFFCC2A, 0xFFF8DA, 0xFF7E18, 0x94421C]; return (p, p[2], p[1])
            case 2: let p = [0x40CAFF, 0xFFFFFF, 0x2AECC0, 0x3074FF]; return (p, p[0], 0xFFFFFF)
            case 3: let p = [0x22DA9A, 0xFFD22A, 0x14A454, 0xFFFFFF]; return (p, p[0], 0xFFFFFF)
            case 4: let p = [0xFF3EB2, 0x28EAFF, 0xA8FF30, 0xFFD22E]; return (p, p[0], 0xFFFFFF)
            default: let p = [0xF22A38, 0xFFCC18, 0x20D85A, 0x2C8EFF]; return (p, 0xE8303C, 0xFFFFFF)
            }

        default: // 0: Garland
            switch theme {
            case 1: let p = [0xFFD22C, 0xFFF8D6, 0xFF8018, 0xF64836]; return (p, p[0], p[1])
            case 2: let p = [0x3ACCFF, 0xFFFFFF, 0x20EEBC, 0x366CFF]; return (p, p[0], 0xFFFFFF)
            case 3: let p = [0xF02434, 0xFFFFFF, 0xF02434, 0xFFFFFF]; return (p, p[0], 0xFFFFFF)
            case 4: let p = [0x18C456, 0xFFD222, 0x24ECC2, 0xFFFADA]; return (p, p[0], p[1])
            default: let p = [0xF22A38, 0xFFCC18, 0x20D85A, 0x2C8EFF]; return (p, p[0], p[1])
            }
        }
    }

    static func randomizeTrailAndFourColors(into s: SnowSettings) {
        let count = SnowSettings.trailStyleCount
        var style = Int.random(in: 0..<count)
        if style == s.cursorTrailStyle && count > 1 {
            style = (style + Int.random(in: 1..<count)) % count
        }

        let cols = generateFourDistinctBrightColors(allowWhiteSlot: style != 1)
        s.cursorTrailStyle = style
        s.setActiveTrailUseCustom(true)
        for i in 0..<4 {
            s.setActiveTrailColorHex(slot: i, hex: cols[i])
        }
    }

    static func generateFourDistinctBrightColors(allowWhiteSlot: Bool) -> [Int] {
        var baseHue = Double.random(in: 0.0..<360.0)
        let offsets: [Double] = [
            Double.random(in: 0.0...22.0),
            78.0 + Double.random(in: 0.0...24.0),
            168.0 + Double.random(in: 0.0...26.0),
            258.0 + Double.random(in: 0.0...26.0)
        ]

        var cols = [Int](repeating: 0xFFFFFF, count: 4)
        for i in 0..<4 {
            let hue = (baseHue + offsets[i]).truncatingRemainder(dividingBy: 360.0)
            let sat = 0.78 + Double.random(in: 0.0...0.22)
            let val = 0.86 + Double.random(in: 0.0...0.14)
            cols[i] = CursorEngine.hexFromHsv(hueDeg: hue, sat: sat, val: val)
        }

        for i in stride(from: 3, through: 1, by: -1) {
            let j = Int.random(in: 0...i)
            cols.swapAt(i, j)
        }

        if allowWhiteSlot && Int.random(in: 0..<3) == 0 {
            cols[Int.random(in: 0..<4)] = 0xFFFFFF
        }

        for _ in 0..<12 {
            var ok = true
            for i in 0..<4 where ok {
                for j in (i + 1)..<4 {
                    let dr = abs(((cols[i] >> 16) & 0xFF) - ((cols[j] >> 16) & 0xFF))
                    let dg = abs(((cols[i] >> 8) & 0xFF) - ((cols[j] >> 8) & 0xFF))
                    let db = abs((cols[i] & 0xFF) - (cols[j] & 0xFF))
                    if dr + dg + db < 140 {
                        ok = false
                        break
                    }
                }
            }
            if ok { break }
            baseHue = (baseHue + 47.0).truncatingRemainder(dividingBy: 360.0)
            for i in 0..<4 {
                if cols[i] == 0xFFFFFF { continue }
                cols[i] = CursorEngine.hexFromHsv(
                    hueDeg: (baseHue + offsets[i]).truncatingRemainder(dividingBy: 360.0),
                    sat: 0.85,
                    val: 0.94
                )
            }
        }

        return cols
    }

    static func ensureBuilt(_ s: SnowSettings) {
        let res = resolvePalette(s)
        let pal = res.palette4
        let primary = res.primaryHex
        let secondary = res.secondaryHex
        let scale = max(0.5, min(2.0, Double(s.cursorTrailSizePercent) / 100.0))
        let useCustom = s.activeTrailUseCustom()
        let theme = s.activeTrailTheme()

        let key = String(
            format: "%d|%d|%d|%06X|%06X|%06X|%06X|%.2f",
            s.cursorTrailStyle, useCustom ? 1 : 0, theme,
            pal[0], pal[1], pal[2], pal[3], scale
        )

        lock.lock()
        if builtKey == key && !bulbs.isEmpty {
            lock.unlock()
            return
        }
        lock.unlock()

        let bulbSz = clampOdd(Int((28.0 * scale).rounded()), 17, 57)
        let caneSz = clampOdd(Int((26.0 * scale).rounded()), 17, 51)
        let cookieSz = clampOdd(Int((26.0 * scale).rounded()), 17, 51)
        let sparkSz = clampOdd(Int((22.0 * scale).rounded()), 15, 47)
        let ornSz = clampOdd(Int((25.0 * scale).rounded()), 15, 51)
        let flakeSz = clampOdd(Int((21.0 * scale).rounded()), 13, 45)

        let classicMixFlakes = (s.cursorTrailStyle == 6 && !useCustom && theme == 0)
        let flakeCols = classicMixFlakes ? [0xFFFFFF, 0x60E0FF, 0x205CE4, 0xC4F0FF] : pal

        let customCanes = (s.cursorTrailStyle == 1 && useCustom)
        let p0Sum = ((pal[0] >> 16) & 0xFF) + ((pal[0] >> 8) & 0xFF) + (pal[0] & 0xFF)
        let caneAnchor = (p0Sum <= 680) ? pal[0] : 0xE83440

        var newBulbs: [TrailSprite] = []
        var newCanes: [TrailSprite] = []
        var newMen: [TrailSprite] = []
        var newStars: [TrailSprite] = []
        var newTrees: [TrailSprite] = []
        var newSparkles: [TrailSprite] = []
        var newOrns: [TrailSprite] = []
        var newFlakes: [TrailSprite] = []

        for i in 0..<4 {
            newBulbs.append(paintBulbSprite(sz: bulbSz, colHex: pal[i]))

            var cStripe = primary
            var cBody = secondary
            if customCanes {
                let sum = ((pal[i] >> 16) & 0xFF) + ((pal[i] >> 8) & 0xFF) + (pal[i] & 0xFF)
                let slotIsWhite = sum > 680
                cStripe = slotIsWhite ? caneAnchor : pal[i]
                cBody = slotIsWhite ? pal[i] : 0xFFFFFF
            }
            newCanes.append(paintCandyCaneSprite(sz: caneSz, stripeHex: cStripe, bodyHex: cBody, rotDeg: CGFloat(Double(i) - 1.5) * 11.0))

            newSparkles.append(paintSparkleSprite(sz: sparkSz, colHex: pal[i], coreHex: 0xFFFFFF))
            newOrns.append(paintOrnamentSprite(sz: ornSz, colHex: pal[i]))
            newFlakes.append(paintFlakeSprite(sz: flakeSz, colHex: flakeCols[i]))

            let icingTrim = pal[i]
            var icingAccent = pal[(i + 1) & 3]
            let trimSum = ((icingTrim >> 16) & 0xFF) + ((icingTrim >> 8) & 0xFF) + (icingTrim & 0xFF)
            if (s.cursorTrailStyle == 2 || s.cursorTrailStyle == 6) && !useCustom && theme == 0 {
                icingAccent = (i == 0 || i == 1) ? 0xFFFFFF : 0xFFD230
            } else if trimSum < 220 {
                icingAccent = 0xFFFFFF
            }

            newMen.append(paintCookieSprite(sz: cookieSz, shapeKind: 0, icingMainHex: icingTrim, icingAccentHex: icingAccent))
            newStars.append(paintCookieSprite(sz: cookieSz, shapeKind: 1, icingMainHex: icingTrim, icingAccentHex: icingAccent))
            newTrees.append(paintCookieSprite(sz: cookieSz, shapeKind: 2, icingMainHex: icingAccent, icingAccentHex: icingTrim))
        }

        lock.lock()
        bulbs = newBulbs
        canes = newCanes
        cookieMen = newMen
        cookieStars = newStars
        cookieTrees = newTrees
        sparkles = newSparkles
        ornaments = newOrns
        tintedFlakes = newFlakes
        builtKey = key
        lock.unlock()
    }

    static func getSprite(kind: TrailParticleKind, variant: UInt8) -> TrailSprite? {
        let v = Int(variant & 3)
        lock.lock()
        defer { lock.unlock() }
        guard bulbs.count == 4 else { return nil }
        switch kind {
        case .bulb: return bulbs[v]
        case .candyCane: return canes[v]
        case .cookieMan: return cookieMen[v]
        case .cookieStar: return cookieStars[v]
        case .cookieTree: return cookieTrees[v]
        case .snowflake: return tintedFlakes[v]
        case .sparkle: return sparkles[v]
        case .ornament: return ornaments[v]
        }
    }

    // MARK: - Sprite Painting

    private static func paintBulbSprite(sz: Int, colHex: Int) -> TrailSprite {
        return renderToSprite(sz: sz) { ctx in
            let fsz = CGFloat(sz)
            let c = fsz * 0.5
            let haloR = fsz * 0.46
            let cs = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
            if let grad = CGGradient(
                colorsSpace: cs,
                colors: [CursorEngine.cgColor(colHex, alpha: 228.0 / 255.0), CursorEngine.cgColor(colHex, alpha: 0.0)] as CFArray,
                locations: [0.0, 1.0]
            ) {
                ctx.saveGState()
                ctx.addEllipse(in: CGRect(x: c - haloR, y: c - haloR, width: haloR * 2.0, height: haloR * 2.0))
                ctx.clip()
                ctx.drawRadialGradient(
                    grad,
                    startCenter: CGPoint(x: c, y: c),
                    startRadius: 0.0,
                    endCenter: CGPoint(x: c, y: c),
                    endRadius: haloR,
                    options: []
                )
                ctx.restoreGState()
            }

            let capW = fsz * 0.17
            ctx.setFillColor(CursorEngine.cgColor(0x20402C, alpha: 240.0 / 255.0))
            ctx.fill(CGRect(x: c - capW * 0.5, y: c - fsz * 0.28, width: capW, height: fsz * 0.14))

            let bw = fsz * 0.34
            let bh = fsz * 0.41
            let bx = c - bw * 0.5
            let by = c - bh * 0.36
            let rimHex = shadeJewel(colHex, factor: 0.72)

            let rect = CGRect(x: bx, y: by, width: bw, height: bh)
            ctx.setFillColor(CursorEngine.cgColor(colHex))
            ctx.fillEllipse(in: rect)

            ctx.setStrokeColor(CursorEngine.cgColor(rimHex, alpha: 150.0 / 255.0))
            ctx.setLineWidth(1.0)
            ctx.strokeEllipse(in: rect)

            ctx.setFillColor(CursorEngine.cgColor(0xFFFFFF, alpha: 220.0 / 255.0))
            ctx.fillEllipse(in: CGRect(x: c - bw * 0.22, y: by + bh * 0.17, width: bw * 0.32, height: bh * 0.25))
        }
    }

    private static func paintCandyCaneSprite(sz: Int, stripeHex: Int, bodyHex: Int, rotDeg: CGFloat) -> TrailSprite {
        return renderToSprite(sz: sz) { ctx in
            let fsz = CGFloat(sz)
            let c = fsz * 0.5
            let sc = fsz / 26.0
            ctx.saveGState()
            ctx.translateBy(x: c, y: c)
            ctx.rotate(by: rotDeg * CGFloat.pi / 180.0)
            CursorEngine.drawCandyCane(
                in: ctx,
                cx: -1.4 * sc,
                cy: -4.0 * sc,
                angleDeg: 0.0,
                hookR: 3.6 * sc,
                shaftLen: 11.6 * sc,
                bodyW: 3.9 * sc,
                outlinePad: 1.6 * sc,
                stripeCol: CursorEngine.cgColor(stripeHex),
                baseCol: CursorEngine.cgColor(bodyHex),
                darkOutline: CursorEngine.cgColor(0x18141A, alpha: 215.0 / 255.0)
            )
            ctx.restoreGState()
        }
    }

    private static func paintCookieSprite(sz: Int, shapeKind: Int, icingMainHex: Int, icingAccentHex: Int) -> TrailSprite {
        return renderToSprite(sz: sz) { ctx in
            let sc = CGFloat(sz) / 26.0
            let dough = CursorEngine.cgColor(0xC67E3E)
            let doughEdge = CursorEngine.cgColor(0x76421A, alpha: 245.0 / 255.0)
            let icingMain = CursorEngine.cgColor(icingMainHex)
            let icingAccent = CursorEngine.cgColor(icingAccentHex)

            if shapeKind == 0 { // Gingerbread Man
                ctx.saveGState()
                ctx.setLineCap(.round)
                ctx.setStrokeColor(doughEdge)
                ctx.setLineWidth(5.4 * sc)
                ctx.move(to: CGPoint(x: 5.5 * sc, y: 12.2 * sc)); ctx.addLine(to: CGPoint(x: 20.5 * sc, y: 12.2 * sc))
                ctx.move(to: CGPoint(x: 13.0 * sc, y: 15.0 * sc)); ctx.addLine(to: CGPoint(x: 8.2 * sc, y: 22.0 * sc))
                ctx.move(to: CGPoint(x: 13.0 * sc, y: 15.0 * sc)); ctx.addLine(to: CGPoint(x: 17.8 * sc, y: 22.0 * sc))
                ctx.strokePath()
                ctx.setFillColor(doughEdge)
                ctx.fillEllipse(in: CGRect(x: 8.2 * sc, y: 3.2 * sc, width: 9.6 * sc, height: 9.6 * sc))
                ctx.fillEllipse(in: CGRect(x: 8.8 * sc, y: 10.2 * sc, width: 8.4 * sc, height: 8.4 * sc))

                ctx.setStrokeColor(dough)
                ctx.setLineWidth(4.0 * sc)
                ctx.move(to: CGPoint(x: 5.5 * sc, y: 12.2 * sc)); ctx.addLine(to: CGPoint(x: 20.5 * sc, y: 12.2 * sc))
                ctx.move(to: CGPoint(x: 13.0 * sc, y: 15.0 * sc)); ctx.addLine(to: CGPoint(x: 8.2 * sc, y: 22.0 * sc))
                ctx.move(to: CGPoint(x: 13.0 * sc, y: 15.0 * sc)); ctx.addLine(to: CGPoint(x: 17.8 * sc, y: 22.0 * sc))
                ctx.strokePath()
                ctx.setFillColor(dough)
                ctx.fillEllipse(in: CGRect(x: 9.0 * sc, y: 4.0 * sc, width: 8.0 * sc, height: 8.0 * sc))
                ctx.fillEllipse(in: CGRect(x: 9.5 * sc, y: 10.8 * sc, width: 7.0 * sc, height: 7.2 * sc))
                ctx.restoreGState()

                ctx.setFillColor(icingMain)
                ctx.fillEllipse(in: CGRect(x: 10.8 * sc, y: 6.0 * sc, width: 1.7 * sc, height: 1.7 * sc))
                ctx.fillEllipse(in: CGRect(x: 13.5 * sc, y: 6.0 * sc, width: 1.7 * sc, height: 1.7 * sc))

                ctx.setFillColor(icingAccent)
                ctx.fillEllipse(in: CGRect(x: 11.7 * sc, y: 12.0 * sc, width: 2.6 * sc, height: 2.6 * sc))
                ctx.fillEllipse(in: CGRect(x: 11.7 * sc, y: 15.2 * sc, width: 2.6 * sc, height: 2.6 * sc))
            } else if shapeKind == 1 { // Star Cookie
                let c = CGFloat(sz) * 0.5
                var pts: [CGPoint] = []
                pts.reserveCapacity(10)
                for i in 0..<10 {
                    let a = -Double.pi * 0.5 + Double(i) * Double.pi / 5.0
                    let r = ((i & 1) == 0 ? 10.5 : 5.2) * sc
                    pts.append(CGPoint(x: c + CGFloat(cos(a)) * r, y: c + CGFloat(sin(a)) * r))
                }
                let gp = CGMutablePath()
                gp.addLines(between: pts)
                gp.closeSubpath()

                ctx.saveGState()
                ctx.setLineJoin(.round)
                ctx.addPath(gp); ctx.setStrokeColor(doughEdge); ctx.setLineWidth(1.8 * sc); ctx.strokePath()
                ctx.addPath(gp); ctx.setFillColor(dough); ctx.fillPath()
                ctx.addPath(gp); ctx.setStrokeColor(icingMain); ctx.setLineWidth(1.9 * sc); ctx.strokePath()
                ctx.restoreGState()

                ctx.setFillColor(icingAccent)
                ctx.fillEllipse(in: CGRect(x: c - 2.0 * sc, y: c - 2.0 * sc, width: 4.0 * sc, height: 4.0 * sc))
            } else { // Tree Cookie
                let gp = CGMutablePath()
                gp.addLines(between: [
                    CGPoint(x: 13.0 * sc, y: 2.8 * sc),
                    CGPoint(x: 21.2 * sc, y: 18.8 * sc),
                    CGPoint(x: 15.2 * sc, y: 18.8 * sc),
                    CGPoint(x: 15.2 * sc, y: 22.8 * sc),
                    CGPoint(x: 10.8 * sc, y: 22.8 * sc),
                    CGPoint(x: 10.8 * sc, y: 18.8 * sc),
                    CGPoint(x: 4.8 * sc, y: 18.8 * sc)
                ])
                gp.closeSubpath()

                ctx.saveGState()
                ctx.setLineJoin(.round)
                ctx.addPath(gp); ctx.setStrokeColor(doughEdge); ctx.setLineWidth(1.7 * sc); ctx.strokePath()
                ctx.addPath(gp); ctx.setFillColor(dough); ctx.fillPath()

                ctx.setStrokeColor(icingAccent)
                ctx.setLineWidth(2.1 * sc)
                ctx.setLineCap(.round)
                ctx.move(to: CGPoint(x: 10.2 * sc, y: 9.6 * sc))
                ctx.addLine(to: CGPoint(x: 15.8 * sc, y: 11.4 * sc))
                ctx.addLine(to: CGPoint(x: 8.6 * sc, y: 15.2 * sc))
                ctx.addLine(to: CGPoint(x: 17.8 * sc, y: 16.8 * sc))
                ctx.strokePath()
                ctx.restoreGState()

                ctx.setFillColor(icingMain)
                ctx.fillEllipse(in: CGRect(x: 11.6 * sc, y: 5.0 * sc, width: 2.8 * sc, height: 2.8 * sc))
            }
        }
    }

    private static func paintSparkleSprite(sz: Int, colHex: Int, coreHex: Int) -> TrailSprite {
        return renderToSprite(sz: sz) { ctx in
            let c = CGFloat(sz) * 0.5
            let rLong = CGFloat(sz) * 0.44
            let rInner = CGFloat(sz) * 0.13

            let gp = CGMutablePath()
            gp.addLines(between: [
                CGPoint(x: c, y: c - rLong),
                CGPoint(x: c + rInner, y: c - rInner),
                CGPoint(x: c + rLong, y: c),
                CGPoint(x: c + rInner, y: c + rInner),
                CGPoint(x: c, y: c + rLong),
                CGPoint(x: c - rInner, y: c + rInner),
                CGPoint(x: c - rLong, y: c),
                CGPoint(x: c - rInner, y: c - rInner)
            ])
            gp.closeSubpath()

            ctx.setFillColor(CursorEngine.cgColor(colHex, alpha: 135.0 / 255.0))
            ctx.fillEllipse(in: CGRect(x: c - rLong * 0.62, y: c - rLong * 0.62, width: rLong * 1.24, height: rLong * 1.24))

            ctx.saveGState()
            ctx.addPath(gp)
            ctx.setFillColor(CursorEngine.cgColor(colHex))
            ctx.fillPath()
            ctx.restoreGState()

            ctx.setFillColor(CursorEngine.cgColor(coreHex, alpha: 245.0 / 255.0))
            ctx.fillEllipse(in: CGRect(x: c - rInner * 0.78, y: c - rInner * 0.78, width: rInner * 1.56, height: rInner * 1.56))
        }
    }

    private static func shadeJewel(_ hex: Int, factor: CGFloat) -> Int {
        let r = (hex >> 16) & 0xFF
        let g = (hex >> 8) & 0xFF
        let b = hex & 0xFF
        if r > 215 && g > 215 && b > 215 {
            return 0xAECAE8
        }
        let nr = max(0, min(255, Int(CGFloat(r) * factor)))
        let ng = max(0, min(255, Int(CGFloat(g) * factor * 0.94)))
        let nb = max(0, min(255, Int(CGFloat(b) * factor * 1.04)))
        return (nr << 16) | (ng << 8) | nb
    }

    private static func paintOrnamentSprite(sz: Int, colHex: Int) -> TrailSprite {
        return renderToSprite(sz: sz) { ctx in
            let fsz = CGFloat(sz)
            let c = fsz * 0.5
            let r = fsz * 0.35
            let lightHex = CursorEngine.mixHex(colHex, 0xFFFFFF, t: 0.34)
            let deepHex = shadeJewel(colHex, factor: 0.70)
            let rimHex = shadeJewel(colHex, factor: 0.45)

            let bx = c - r
            let by = c - r + 1.4
            let ballRect = CGRect(x: bx, y: by, width: r * 2.0, height: r * 2.0)

            // Hanging gold ring
            ctx.setStrokeColor(CursorEngine.cgColor(0xFACA3A, alpha: 230.0 / 255.0))
            ctx.setLineWidth(max(1.0, fsz * 0.055))
            ctx.strokeEllipse(in: CGRect(x: c - r * 0.16, y: by - r * 0.45, width: r * 0.32, height: r * 0.32))

            // 3-stop jewel gradient inside bauble
            let cs = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
            if let grad = CGGradient(
                colorsSpace: cs,
                colors: [CursorEngine.cgColor(lightHex), CursorEngine.cgColor(colHex), CursorEngine.cgColor(deepHex)] as CFArray,
                locations: [0.0, 0.45, 1.0]
            ) {
                ctx.saveGState()
                ctx.addEllipse(in: ballRect)
                ctx.clip()
                ctx.drawLinearGradient(
                    grad,
                    start: CGPoint(x: c - r, y: c - r),
                    end: CGPoint(x: c + r, y: c + r),
                    options: [.drawsBeforeStartLocation, .drawsAfterEndLocation]
                )
                ctx.restoreGState()
            }

            ctx.setStrokeColor(CursorEngine.cgColor(rimHex, alpha: 195.0 / 255.0))
            ctx.setLineWidth(1.15)
            ctx.strokeEllipse(in: ballRect)

            ctx.setFillColor(CursorEngine.cgColor(0xFACA3A))
            ctx.fill(CGRect(x: c - r * 0.32, y: by - r * 0.22, width: r * 0.64, height: r * 0.34))

            ctx.setFillColor(CursorEngine.cgColor(0xFFFFFF, alpha: 230.0 / 255.0))
            ctx.fillEllipse(in: CGRect(x: c - r * 0.50, y: by + r * 0.34, width: r * 0.34, height: r * 0.26))
        }
    }

    private static func paintFlakeSprite(sz: Int, colHex: Int) -> TrailSprite {
        return renderToSprite(sz: sz) { ctx in
            let fsz = CGFloat(sz)
            let c = fsz * 0.5
            let r = fsz * 0.41
            let outW = max(1.5, fsz * 0.12)
            let armW = max(1.3, fsz * 0.09)

            ctx.saveGState()
            ctx.setLineCap(.round)

            for k in 0..<6 {
                let a = Double(k) * Double.pi / 3.0
                let dx = CGFloat(cos(a)) * r
                let dy = CGFloat(sin(a)) * r

                ctx.setStrokeColor(CursorEngine.cgColor(0x10223A, alpha: 95.0 / 255.0))
                ctx.setLineWidth(outW)
                ctx.move(to: CGPoint(x: c, y: c))
                ctx.addLine(to: CGPoint(x: c + dx, y: c + dy))
                ctx.strokePath()

                ctx.setStrokeColor(CursorEngine.cgColor(colHex))
                ctx.setLineWidth(armW)
                ctx.move(to: CGPoint(x: c, y: c))
                ctx.addLine(to: CGPoint(x: c + dx, y: c + dy))

                let bx = c + dx * 0.58
                let by = c + dy * 0.58
                let tl = r * 0.32
                for d in [-0.62, 0.62] {
                    let tx = bx + CGFloat(cos(a + d)) * tl
                    let ty = by + CGFloat(sin(a + d)) * tl
                    ctx.move(to: CGPoint(x: bx, y: by))
                    ctx.addLine(to: CGPoint(x: tx, y: ty))
                }
                ctx.strokePath()
            }
            ctx.restoreGState()
        }
    }

    private static func renderToSprite(sz: Int, draw: (CGContext) -> Void) -> TrailSprite {
        var pixels = [UInt32](repeating: 0, count: sz * sz)
        let cs = CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB()
        let bitmapInfo = CGBitmapInfo.byteOrder32Little.rawValue | CGImageAlphaInfo.premultipliedFirst.rawValue
        if let ctx = CGContext(
            data: &pixels,
            width: sz,
            height: sz,
            bitsPerComponent: 8,
            bytesPerRow: sz * 4,
            space: cs,
            bitmapInfo: bitmapInfo
        ) {
            ctx.setAllowsAntialiasing(true)
            ctx.setShouldAntialias(true)
            ctx.interpolationQuality = .high
            ctx.translateBy(x: 0, y: CGFloat(sz))
            ctx.scaleBy(x: 1, y: -1)
            draw(ctx)
        }
        return TrailSprite(size: sz, pixels: pixels)
    }

    private static func clampOdd(_ v: Int, _ minV: Int, _ maxV: Int) -> Int {
        var x = max(minV, min(maxV, v))
        if (x & 1) == 0 { x += 1 }
        return x
    }
}

final class CursorTrailEngine {
    static let maxParticles = 320
    private(set) var particles = [TrailParticle](repeating: TrailParticle(), count: CursorTrailEngine.maxParticles)
    private(set) var activeCount = 0

    private var monitors: [TrailMonitorRect] = []
    private var writeCursor = 0
    private var nextEmitId: UInt32 = 1
    private var emitSeq = 0
    private var prevMouseX: Float = 0
    private var prevMouseY: Float = 0
    private var hasPrevMouse = false
    private var accumDist: Float = 0

    private var hasLastGarland = false
    private var lastGarlandSlot = 0
    private var lastGarlandEmitId: UInt32 = 0
    private var lastGarlandX: Float = 0
    private var lastGarlandY: Float = 0

    init(monitors: [ScreenMonitorInfo]) {
        updateMonitors(monitors)
    }

    func updateMonitors(_ list: [ScreenMonitorInfo]) {
        monitors = list.map { TrailMonitorRect(monitorIndex: $0.monitorIndex, bounds: $0.cgBounds) }
    }

    func clear() {
        for i in 0..<particles.count {
            particles[i].active = false
        }
        writeCursor = 0
        activeCount = 0
        emitSeq = 0
        hasPrevMouse = false
        hasLastGarland = false
        accumDist = 0
    }

    func step(dt: Float, settings s: SnowSettings?) {
        guard let s = s, s.cursorTrailEnabled else {
            if activeCount > 0 || hasPrevMouse {
                clear()
            }
            return
        }

        TrailSpriteCache.ensureBuilt(s)

        let mouseCG = WindowTracker.appKitPointToCG(NSEvent.mouseLocation)
        let cx = Float(mouseCG.x)
        let cy = Float(mouseCG.y)

        if !hasPrevMouse {
            prevMouseX = cx
            prevMouseY = cy
            hasPrevMouse = true
        } else {
            let dx = cx - prevMouseX
            let dy = cy - prevMouseY
            let dist = sqrt(dx * dx + dy * dy)
            if dist > 0.5 {
                let spacing = computeSpacing(s)
                if dist > 320.0 {
                    hasLastGarland = false
                    emitParticle(x: cx, y: cy, inheritVx: 0, inheritVy: 0, settings: s)
                } else {
                    accumDist += dist
                    let ux = dx / dist
                    let uy = dy / dist
                    let stepBack = accumDist
                    while accumDist >= spacing {
                        accumDist -= spacing
                        let frac = 1.0 - (accumDist / max(0.01, stepBack))
                        let ex = prevMouseX + dx * frac
                        let ey = prevMouseY + dy * frac
                        emitParticle(x: ex, y: ey, inheritVx: ux * 16.0, inheritVy: uy * 16.0, settings: s)
                    }
                }
                prevMouseX = cx
                prevMouseY = cy
            } else {
                if activeCount == 0 {
                    hasLastGarland = false
                }
            }
        }

        var alive = 0
        for i in 0..<particles.count {
            if !particles[i].active { continue }
            particles[i].life += dt
            if particles[i].life >= particles[i].maxLife {
                particles[i].active = false
                continue
            }

            let ratio = particles[i].life / particles[i].maxLife
            if particles[i].kind == .bulb {
                particles[i].vy += 12.0 * dt
                particles[i].vx *= 0.94
                particles[i].x += particles[i].vx * dt
                particles[i].y += particles[i].vy * dt
            } else {
                particles[i].x += particles[i].vx * dt
                particles[i].y += particles[i].vy * dt
                particles[i].vy += 26.0 * dt
                particles[i].vx *= 0.96
            }

            let mon = findMonitorIndex(x: particles[i].x, y: particles[i].y)
            if mon < 0 {
                particles[i].active = false
                continue
            }
            particles[i].monitorIndex = mon

            let fade: Float
            if ratio < 0.10 {
                fade = 0.85 + 0.15 * (ratio / 0.10)
            } else if ratio < 0.62 {
                fade = 1.0
            } else {
                fade = max(0.0, 1.0 - ((ratio - 0.62) / 0.38))
            }
            particles[i].alpha = UInt8(max(0, min(255, Int(fade * 255.0))))
            alive += 1
        }
        activeCount = alive
    }

    private func computeSpacing(_ s: SnowSettings) -> Float {
        let sizeScale = max(0.5, min(2.0, Float(s.cursorTrailSizePercent) / 100.0))
        let densityScale = max(0.4, min(2.0, Float(s.cursorTrailDensityPercent) / 100.0))
        let baseSp: Float = s.cursorTrailStyle == 0 ? 22.0 : (s.cursorTrailStyle == 4 ? 14.0 : 20.0)
        let sp = baseSp * (0.72 + 0.28 * sizeScale) / densityScale
        return max(8.0, min(54.0, sp))
    }

    private func emitParticle(x: Float, y: Float, inheritVx: Float, inheritVy: Float, settings s: SnowSettings) {
        let mon = findMonitorIndex(x: x, y: y)
        if mon < 0 { return }

        let seq = emitSeq
        emitSeq += 1
        let kind = pickKind(style: s.cursorTrailStyle, seq: seq)
        let lengthMul = max(0.4, min(2.5, Float(s.cursorTrailLengthPercent) / 100.0))
        let baseLife: Float = (kind == .bulb || kind == .ornament) ? 1.18 : 0.98
        let maxLife = baseLife * lengthMul * (0.90 + Float.random(in: 0.0...0.20))

        let slot = writeCursor
        writeCursor = (writeCursor + 1) % particles.count

        var eid = nextEmitId
        nextEmitId &+= 1
        if nextEmitId == 0 { nextEmitId = 1 }
        if eid == 0 { eid = 1 }

        let variant: UInt8 = s.cursorTrailRandomOrderEnabled
            ? UInt8(Int.random(in: 0..<4))
            : UInt8(seq & 3)

        let tightOrder = (kind == .bulb || kind == .ornament || s.cursorTrailStyle == 0 || s.cursorTrailStyle == 5)
        let jitterX = (Float.random(in: 0.0...1.0) - 0.5) * (tightOrder ? 2.0 : 9.0)
        let jitterY = (Float.random(in: 0.0...1.0) - 0.5) * (tightOrder ? 2.0 : 8.0)

        var p = TrailParticle()
        p.active = true
        p.emitId = eid
        p.kind = kind
        p.monitorIndex = mon
        p.x = x + jitterX
        p.y = y + jitterY
        p.vx = inheritVx * 0.22 + (Float.random(in: 0.0...1.0) - 0.5) * (tightOrder ? 5.0 : 26.0)
        p.vy = inheritVy * 0.22 + (tightOrder ? 3.0 : -10.0 + Float.random(in: 0.0...24.0))
        p.life = 0.0
        p.maxLife = maxLife
        p.variant = variant
        p.alpha = 255
        p.hasWirePrev = false

        if kind == .bulb {
            if hasLastGarland && particles[lastGarlandSlot].active && particles[lastGarlandSlot].emitId == lastGarlandEmitId {
                let distSq = (p.x - lastGarlandX) * (p.x - lastGarlandX) + (p.y - lastGarlandY) * (p.y - lastGarlandY)
                if distSq <= 110.0 * 110.0 && particles[lastGarlandSlot].monitorIndex == mon {
                    p.hasWirePrev = true
                    p.wirePrevSlot = lastGarlandSlot
                    p.wirePrevEmitId = lastGarlandEmitId
                    p.wirePrevX = lastGarlandX
                    p.wirePrevY = lastGarlandY
                    p.wireColor = 0xD220402E
                }
            }
            lastGarlandSlot = slot
            lastGarlandEmitId = eid
            lastGarlandX = p.x
            lastGarlandY = p.y
            hasLastGarland = true
        } else {
            hasLastGarland = false
        }

        particles[slot] = p
    }

    private func pickKind(style: Int, seq: Int) -> TrailParticleKind {
        switch style {
        case 0: return .bulb
        case 1: return .candyCane
        case 2:
            let c = seq % 3
            if c == 0 { return .cookieMan }
            if c == 1 { return .cookieStar }
            return .cookieTree
        case 3: return .snowflake
        case 4: return .sparkle
        case 5: return .ornament
        default: // 6: Festive Mix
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

    private func findMonitorIndex(x: Float, y: Float) -> Int {
        let pt = CGPoint(x: Double(x), y: Double(y))
        for m in monitors {
            if m.bounds.contains(pt) {
                return m.monitorIndex
            }
        }
        return monitors.first?.monitorIndex ?? -1
    }
}
