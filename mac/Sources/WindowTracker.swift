import AppKit
import CoreGraphics
import Foundation

struct LedgeSpan {
    var x1: Int
    var x2: Int
}

struct DetectedWindowLedge {
    var key: Int64
    var windowId: Int64
    var monitorIndex: Int
    var left: Int
    var top: Int
    var right: Int
    var bottom: Int
    var isBottomDock: Bool
    var visibleSpans: [LedgeSpan]
}

struct ScreenMonitorInfo {
    var monitorIndex: Int
    var cgBounds: CGRect         // Top-down CoreGraphics coordinates (points)
    var appKitFrame: CGRect      // AppKit bottom-up frame
    var backingScale: CGFloat
    var menuBarBottomY: Int
    var isFullscreenCovered: Bool
    var hasBottomDock: Bool
}

struct WindowScanSnapshot {
    var monitors: [ScreenMonitorInfo] = []
    var ledges: [DetectedWindowLedge] = []
}

final class WindowTracker {
    private let ownPid: pid_t

    init(ownPid: pid_t = ProcessInfo.processInfo.processIdentifier) {
        self.ownPid = ownPid
    }

    static func collectMonitorInfos() -> [ScreenMonitorInfo] {
        let screens = NSScreen.screens
        var result: [ScreenMonitorInfo] = []
        result.reserveCapacity(screens.count)

        let primaryHeight = screens.first?.frame.height ?? 0

        for (idx, scr) in screens.enumerated() {
            let cgRect: CGRect
            if let num = scr.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber {
                cgRect = CGDisplayBounds(CGDirectDisplayID(num.uint32Value))
            } else {
                let f = scr.frame
                cgRect = CGRect(x: f.minX, y: primaryHeight - f.maxY, width: f.width, height: f.height)
            }

            let menuBarGap = max(0, scr.frame.maxY - scr.visibleFrame.maxY)
            let menuBarBottomY = Int(cgRect.minY + menuBarGap)

            result.append(ScreenMonitorInfo(
                monitorIndex: idx,
                cgBounds: cgRect,
                appKitFrame: scr.frame,
                backingScale: scr.backingScaleFactor,
                menuBarBottomY: menuBarBottomY,
                isFullscreenCovered: false,
                hasBottomDock: false
            ))
        }
        return result
    }

    static func appKitPointToCG(_ pt: NSPoint) -> CGPoint {
        let primaryHeight = NSScreen.screens.first?.frame.height ?? 0
        return CGPoint(x: pt.x, y: primaryHeight - pt.y)
    }

    func scan(
        settleOnWindows: Bool,
        settleOnBottom: Bool,
        pauseOnFullscreen: Bool
    ) -> WindowScanSnapshot {
        var snapshot = WindowScanSnapshot()
        snapshot.monitors = Self.collectMonitorInfos()
        let monCount = snapshot.monitors.count
        guard monCount > 0 else { return snapshot }

        guard let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] else {
            return snapshot
        }

        var occluders: [CGRect] = []
        occluders.reserveCapacity(64)

        let normalLayer = Int(CGWindowLevelForKey(.normalWindow))
        let dockLayer = Int(CGWindowLevelForKey(.dockWindow))

        for info in list {
            guard let pidNum = info[kCGWindowOwnerPID as String] as? NSNumber else { continue }
            if pid_t(pidNum.int32Value) == ownPid { continue }

            let alpha = (info[kCGWindowAlpha as String] as? NSNumber)?.doubleValue ?? 1.0
            if alpha < 0.08 { continue }

            let layer = (info[kCGWindowLayer as String] as? NSNumber)?.intValue ?? 0
            let owner = (info[kCGWindowOwnerName as String] as? String) ?? ""

            // Ignore invisible wallpaper/system overlays above normal window range
            if owner == "Window Server" || owner == "Wallpaper" { continue }

            guard let boundsDict = info[kCGWindowBounds as String] as? NSDictionary,
                  let rect = CGRect(dictionaryRepresentation: boundsDict as CFDictionary) else {
                continue
            }

            let w = Int(rect.width)
            let h = Int(rect.height)
            if w < 48 || h < 20 { continue }

            let winId = (info[kCGWindowNumber as String] as? NSNumber)?.int64Value ?? 0
            let isDock = (owner == "Dock" && layer == dockLayer)

            // Skip layers far above normal windows unless it is the Dock
            if !isDock && (layer < normalLayer || layer > normalLayer + 25) {
                continue
            }

            let rLeft = Int(rect.minX)
            let rTop = Int(rect.minY)
            let rRight = Int(rect.maxX)
            let rBottom = Int(rect.maxY)

            for m in 0..<monCount {
                let mb = snapshot.monitors[m].cgBounds
                let mLeft = Int(mb.minX)
                let mTop = Int(mb.minY)
                let mRight = Int(mb.maxX)
                let mBottom = Int(mb.maxY)

                if rRight <= mLeft || rLeft >= mRight || rBottom <= mTop || rTop >= mBottom {
                    continue
                }

                if isDock {
                    // Actual bottom Dock pill (ignore full-screen transparent Dock backing layers)
                    if settleOnBottom && h < 140 && w > 120 && rTop > mTop + Int(mb.height) / 2 && rTop < mBottom - 6 {
                        snapshot.monitors[m].hasBottomDock = true
                        let segLeft = max(mLeft, rLeft + 4)
                        let segRight = min(mRight, rRight - 4)
                        if segRight - segLeft >= 32 {
                            let spans = computeVisibleSpans(x1: segLeft, x2: segRight, y: rTop, occluders: occluders)
                            if !spans.isEmpty {
                                snapshot.ledges.append(DetectedWindowLedge(
                                    key: makeKey(winId: winId, monitorIndex: m),
                                    windowId: winId,
                                    monitorIndex: m,
                                    left: segLeft,
                                    top: rTop,
                                    right: segRight,
                                    bottom: rBottom,
                                    isBottomDock: true,
                                    visibleSpans: spans
                                ))
                            }
                        }
                    }
                    continue
                }

                if pauseOnFullscreen && layer == normalLayer {
                    let coversScreen = rLeft <= mLeft + 2 &&
                                       rTop <= mTop + 2 &&
                                       rRight >= mRight - 2 &&
                                       rBottom >= mBottom - 2
                    if coversScreen {
                        snapshot.monitors[m].isFullscreenCovered = true
                    }
                }

                if settleOnWindows && layer == normalLayer {
                    let minTop = snapshot.monitors[m].menuBarBottomY + 6
                    if rTop > minTop && rTop < mBottom - 16 {
                        let segLeft = max(mLeft, rLeft + 4)
                        let segRight = min(mRight, rRight - 4)
                        if segRight - segLeft >= 28 {
                            let spans = computeVisibleSpans(x1: segLeft, x2: segRight, y: rTop, occluders: occluders)
                            if !spans.isEmpty {
                                snapshot.ledges.append(DetectedWindowLedge(
                                    key: makeKey(winId: winId, monitorIndex: m),
                                    windowId: winId,
                                    monitorIndex: m,
                                    left: segLeft,
                                    top: rTop,
                                    right: segRight,
                                    bottom: rBottom,
                                    isBottomDock: false,
                                    visibleSpans: spans
                                ))
                            }
                        }
                    }
                }
            }

            if !isDock || (h < 140 && w > 120) {
                occluders.append(rect)
            }
        }

        // Bottom-of-screen snow ledge across the floor (outside/behind Dock or when Dock is hidden)
        if settleOnBottom {
            for m in 0..<monCount {
                if snapshot.monitors[m].isFullscreenCovered { continue }
                let mb = snapshot.monitors[m].cgBounds
                let mLeft = Int(mb.minX)
                let mRight = Int(mb.maxX)
                let floorY = Int(mb.maxY) - 2
                let spans = computeVisibleSpans(x1: mLeft, x2: mRight, y: floorY, occluders: occluders)
                if !spans.isEmpty {
                    snapshot.ledges.append(DetectedWindowLedge(
                        key: -(1000 + Int64(m)),
                        windowId: 0,
                        monitorIndex: m,
                        left: mLeft,
                        top: floorY,
                        right: mRight,
                        bottom: Int(mb.maxY),
                        isBottomDock: true,
                        visibleSpans: spans
                    ))
                }
            }
        }

        return snapshot
    }

    private func makeKey(winId: Int64, monitorIndex: Int) -> Int64 {
        (winId << 4) | Int64(monitorIndex & 0xF)
    }

    private func computeVisibleSpans(x1: Int, x2: Int, y: Int, occluders: [CGRect]) -> [LedgeSpan] {
        guard x2 - x1 >= 8 else { return [] }
        var current = [LedgeSpan(x1: x1, x2: x2)]
        var next: [LedgeSpan] = []

        for occ in occluders {
            let oTop = Int(occ.minY)
            let oBot = Int(occ.maxY)
            let oLeft = Int(occ.minX)
            let oRight = Int(occ.maxX)

            if oTop > y + 2 || oBot <= y { continue }
            if oRight <= x1 || oLeft >= x2 { continue }

            next.removeAll(keepingCapacity: true)
            for span in current {
                if oRight <= span.x1 || oLeft >= span.x2 {
                    next.append(span)
                    continue
                }
                if oLeft > span.x1 + 4 {
                    next.append(LedgeSpan(x1: span.x1, x2: oLeft))
                }
                if oRight < span.x2 - 4 {
                    next.append(LedgeSpan(x1: oRight, x2: span.x2))
                }
            }

            current.removeAll(keepingCapacity: true)
            for s in next where s.x2 - s.x1 >= 8 {
                current.append(s)
            }
            if current.isEmpty { break }
        }

        return current
    }
}
