using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopSnow
{
    internal struct LedgeSpan
    {
        public int X1;
        public int X2;
    }

    internal sealed class DetectedWindowLedge
    {
        public long Key;
        public IntPtr Hwnd;
        public int MonitorIndex;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public bool IsTaskbar;
        public List<LedgeSpan> VisibleSpans;
    }

    internal sealed class MonitorScanResult
    {
        public int MonitorIndex;
        public Rectangle Bounds;
        public bool IsFullscreenCovered;
        public bool HasBottomTaskbar;
    }

    internal sealed class WindowScanSnapshot
    {
        public List<MonitorScanResult> Monitors = new List<MonitorScanResult>();
        public List<DetectedWindowLedge> Ledges = new List<DetectedWindowLedge>();
    }

    internal sealed class WindowTracker
    {
        private readonly uint _ownPid;
        private readonly StringBuilder _classBuffer = new StringBuilder(128);
        private readonly List<NativeMethods.RECT> _occluders = new List<NativeMethods.RECT>(64);
        private readonly List<LedgeSpan> _spanWorkA = new List<LedgeSpan>(16);
        private readonly List<LedgeSpan> _spanWorkB = new List<LedgeSpan>(16);

        private static readonly HashSet<string> IgnoredClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "Progman",
            "WorkerW",
            "IME",
            "MSCTFIME UI",
            "EdgeUiInputTopWndClass",
            "EdgeUiInputWndClass",
            "DummyDwmListenerWindow",
            "ApplicationFrameInputSinkWindow",
            "Shell_InputSwitchTopLevelWindow",
            "TaskListThumbnailWnd",
            "ForegroundStaging",
            "MultitaskingViewFrame",
            "Shell_CharmWindow",
            "NarratorHelperWindow"
        };

        public WindowTracker(uint ownPid)
        {
            _ownPid = ownPid;
        }

        public WindowScanSnapshot Scan(IList<Rectangle> monitorBounds, IList<Rectangle> monitorWorkingAreas, bool settleOnWindows, bool settleOnTaskbar, bool pauseOnFullscreen)
        {
            var snapshot = new WindowScanSnapshot();
            int monCount = monitorBounds.Count;
            for (int i = 0; i < monCount; i++)
            {
                snapshot.Monitors.Add(new MonitorScanResult
                {
                    MonitorIndex = i,
                    Bounds = monitorBounds[i],
                    IsFullscreenCovered = false,
                    HasBottomTaskbar = false
                });
            }

            _occluders.Clear();
            bool[] sawTaskbarBeforeFullscreen = new bool[monCount];

            NativeMethods.EnumWindows((hwnd, lParam) =>
            {
                if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
                    return true;

                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == _ownPid)
                    return true;

                int cloaked = 0;
                if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0)
                    return true;

                _classBuffer.Clear();
                NativeMethods.GetClassName(hwnd, _classBuffer, _classBuffer.Capacity);
                string cls = _classBuffer.ToString();

                if (IgnoredClasses.Contains(cls))
                    return true;

                bool isTaskbar = cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd";

                long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE);
                long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
                bool isTransparentLayered = (exStyle & NativeMethods.WS_EX_TRANSPARENT) != 0 &&
                                            (exStyle & NativeMethods.WS_EX_LAYERED) != 0;
                if (isTransparentLayered)
                    return true;

                if ((exStyle & NativeMethods.WS_EX_LAYERED) != 0)
                {
                    uint crKey, flags;
                    byte alpha;
                    if (NativeMethods.GetLayeredWindowAttributes(hwnd, out crKey, out alpha, out flags))
                    {
                        if ((flags & NativeMethods.LWA_ALPHA) != 0 && alpha < 16)
                            return true;
                    }
                }

                NativeMethods.RECT rect;
                if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(NativeMethods.RECT))) != 0)
                {
                    if (!NativeMethods.GetWindowRect(hwnd, out rect))
                        return true;
                }

                int w = rect.Width;
                int h = rect.Height;
                if (w < 48 || h < 20)
                    return true;

                // Skip invisible tool/helper popups unless it's a taskbar or a standard sizable window
                bool isToolWindow = (exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0;
                if (!isTaskbar && isToolWindow)
                {
                    return true;
                }

                // Windows.UI.Core.CoreWindow helper windows without caption shouldn't catch snow
                if (!isTaskbar && cls == "Windows.UI.Core.CoreWindow")
                    return true;

                bool hasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION;

                // Check monitor association & fullscreen state
                for (int m = 0; m < monCount; m++)
                {
                    Rectangle mb = monitorBounds[m];
                    if (rect.Right <= mb.Left || rect.Left >= mb.Right || rect.Bottom <= mb.Top || rect.Top >= mb.Bottom)
                        continue;

                    if (isTaskbar)
                    {
                        sawTaskbarBeforeFullscreen[m] = true;
                    }
                    else if (pauseOnFullscreen && !sawTaskbarBeforeFullscreen[m])
                    {
                        bool coversMonitor = rect.Left <= mb.Left + 2 &&
                                             rect.Top <= mb.Top + 2 &&
                                             rect.Right >= mb.Right - 2 &&
                                             rect.Bottom >= mb.Bottom - 2;
                        bool monitorHasTaskbarArea = monitorWorkingAreas != null && m < monitorWorkingAreas.Count && monitorWorkingAreas[m] != mb;
                        if (coversMonitor && (!hasCaption || monitorHasTaskbarArea))
                        {
                            snapshot.Monitors[m].IsFullscreenCovered = true;
                        }
                    }

                    // Determine if this window should catch snow on this monitor
                    if (isTaskbar)
                    {
                        if (settleOnTaskbar && rect.Top > mb.Top + mb.Height / 2 && rect.Top < mb.Bottom - 6)
                        {
                            snapshot.Monitors[m].HasBottomTaskbar = true;
                            int segLeft = Math.Max(mb.Left, rect.Left);
                            int segRight = Math.Min(mb.Right, rect.Right);
                            var spans = ComputeVisibleSpans(segLeft, segRight, rect.Top);
                            if (spans.Count > 0)
                            {
                                snapshot.Ledges.Add(new DetectedWindowLedge
                                {
                                    Key = MakeMonitorKey(hwnd.ToInt64(), m),
                                    Hwnd = hwnd,
                                    MonitorIndex = m,
                                    Left = segLeft,
                                    Top = rect.Top,
                                    Right = segRight,
                                    Bottom = rect.Bottom,
                                    IsTaskbar = true,
                                    VisibleSpans = spans
                                });
                            }
                        }
                    }
                    else if (settleOnWindows)
                    {
                        // Only catch snow if top edge has visible room below monitor top and above monitor bottom
                        if (rect.Top > mb.Top + 8 && rect.Top < mb.Bottom - 16)
                        {
                            int segLeft = Math.Max(mb.Left, rect.Left + 2);
                            int segRight = Math.Min(mb.Right, rect.Right - 2);
                            if (segRight - segLeft >= 24)
                            {
                                var spans = ComputeVisibleSpans(segLeft, segRight, rect.Top);
                                if (spans.Count > 0)
                                {
                                    snapshot.Ledges.Add(new DetectedWindowLedge
                                    {
                                        Key = MakeMonitorKey(hwnd.ToInt64(), m),
                                        Hwnd = hwnd,
                                        MonitorIndex = m,
                                        Left = segLeft,
                                        Top = rect.Top,
                                        Right = segRight,
                                        Bottom = rect.Bottom,
                                        IsTaskbar = false,
                                        VisibleSpans = spans
                                    });
                                }
                            }
                        }
                    }
                }

                // Add this opaque window to occluders for windows behind it in Z-order
                _occluders.Add(rect);
                return true;
            }, IntPtr.Zero);

            // Add fallback bottom-of-screen ledge for monitors without a visible bottom taskbar (e.g. auto-hide)
            if (settleOnTaskbar)
            {
                for (int m = 0; m < monCount; m++)
                {
                    if (!snapshot.Monitors[m].HasBottomTaskbar && !snapshot.Monitors[m].IsFullscreenCovered)
                    {
                        Rectangle mb = monitorBounds[m];
                        int floorY = mb.Bottom - 2;
                        var spans = ComputeVisibleSpans(mb.Left, mb.Right, floorY);
                        if (spans.Count > 0)
                        {
                            snapshot.Ledges.Add(new DetectedWindowLedge
                            {
                                Key = -(1000L + m),
                                Hwnd = IntPtr.Zero,
                                MonitorIndex = m,
                                Left = mb.Left,
                                Top = floorY,
                                Right = mb.Right,
                                Bottom = mb.Bottom,
                                IsTaskbar = true,
                                VisibleSpans = spans
                            });
                        }
                    }
                }
            }

            return snapshot;
        }

        private static long MakeMonitorKey(long hwndVal, int monitorIndex)
        {
            return (hwndVal << 4) | (uint)(monitorIndex & 0xF);
        }

        private List<LedgeSpan> ComputeVisibleSpans(int x1, int x2, int y)
        {
            _spanWorkA.Clear();
            if (x2 - x1 < 8)
                return new List<LedgeSpan>(0);

            _spanWorkA.Add(new LedgeSpan { X1 = x1, X2 = x2 });

            for (int i = 0; i < _occluders.Count; i++)
            {
                NativeMethods.RECT occ = _occluders[i];
                // An occluder blocks this top edge if it covers y (with slight tolerance above/below)
                if (occ.Top > y + 2 || occ.Bottom <= y)
                    continue;
                if (occ.Right <= x1 || occ.Left >= x2)
                    continue;

                _spanWorkB.Clear();
                for (int s = 0; s < _spanWorkA.Count; s++)
                {
                    LedgeSpan span = _spanWorkA[s];
                    if (occ.Right <= span.X1 || occ.Left >= span.X2)
                    {
                        _spanWorkB.Add(span);
                        continue;
                    }

                    if (occ.Left > span.X1 + 4)
                    {
                        _spanWorkB.Add(new LedgeSpan { X1 = span.X1, X2 = occ.Left });
                    }
                    if (occ.Right < span.X2 - 4)
                    {
                        _spanWorkB.Add(new LedgeSpan { X1 = occ.Right, X2 = span.X2 });
                    }
                }

                // Swap A and B
                _spanWorkA.Clear();
                for (int s = 0; s < _spanWorkB.Count; s++)
                {
                    if (_spanWorkB[s].X2 - _spanWorkB[s].X1 >= 8)
                        _spanWorkA.Add(_spanWorkB[s]);
                }

                if (_spanWorkA.Count == 0)
                    break;
            }

            return new List<LedgeSpan>(_spanWorkA);
        }
    }
}
