using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;

namespace DesktopSnow
{
    internal enum SnowmanHatMode
    {
        Random = 0,
        TopHat = 1,
        Beanie = 2
    }

    internal sealed class SnowSettings
    {
        private const string AppName = "DesktopSnow";
        public const int CurrentConfigFormatVersion = 3;

        public int ConfigFormatVersion { get; set; }
        public bool Enabled { get; set; }
        public int FlakeDensityPercent { get; set; }
        public float FlakeSizeMultiplier { get; set; }
        public int TargetFps { get; set; }
        public bool UncappedFps { get; set; }
        public float WindStrength { get; set; }
        public float TurbulenceStrength { get; set; }
        public float FallSpeedMultiplier { get; set; }
        public int MaxWindowPileHeight { get; set; }
        public int MaxTaskbarPileHeight { get; set; }
        public bool SettleOnWindows { get; set; }
        public bool SettleOnTaskbar { get; set; }
        public bool MouseSwirl { get; set; }
        public bool PauseOnFullscreen { get; set; }
        public int MemoryBudgetMb { get; set; }
        public bool MotionTrails { get; set; }

        public bool SnowmanEnabled { get; set; }
        public int SnowmanMinIntervalSec { get; set; }
        public int SnowmanMaxIntervalSec { get; set; }
        public int SnowmanLifetimeSec { get; set; }
        public SnowmanHatMode SnowmanHatMode { get; set; }
        public bool SnowmanRandomColors { get; set; }
        public int SnowmanHatColorArgb { get; set; }
        public int SnowmanScarfColorArgb { get; set; }
        public int SnowmanScarfStripeColorArgb { get; set; }

        public bool GarlandEnabled { get; set; }
        public int GarlandColorMode { get; set; }
        public int GarlandCustomColorArgb { get; set; }
        public int GarlandEffectMode { get; set; }
        public int GarlandBrightnessPercent { get; set; }
        public bool GarlandAutoResolution { get; set; }
        public int GarlandTargetWidth { get; set; }
        public int GarlandTargetHeight { get; set; }

        public bool AutoCheckUpdates { get; set; }
        public bool AutoInstallUpdates { get; set; }
        public string UpdateSource { get; set; }
        public bool AutoStartInitialized { get; set; }

        // Custom Festive Cursor
        public bool CursorThemeEnabled { get; set; }
        public int CursorPreset { get; set; }
        public int CursorCustomShape { get; set; }
        public int CursorCustomDecor { get; set; }
        public int CursorPrimaryColorArgb { get; set; }
        public int CursorAccentColorArgb { get; set; }
        public int CursorSizePx { get; set; }
        public bool CursorReplaceHand { get; set; }
        public bool CursorRandomEnabled { get; set; }
        public string CursorCustomFilePath { get; set; }
        public int CursorCustomHotspot { get; set; }

        public const int CursorShapeCount = 6;
        public int CursorKind { get; set; } // 0..5 = built-in shapes, 6 = custom file
        public int[] CursorShapeThemes { get; private set; }
        public bool[] CursorShapeUseCustom { get; private set; }
        public int[] CursorShapePrimaryArgb { get; private set; }
        public int[] CursorShapeAccentArgb { get; private set; }
        public int[] CursorShapeDecor { get; private set; }

        // Festive Cursor Trail
        public bool CursorTrailEnabled { get; set; }
        public bool CursorTrailRandomEnabled { get; set; }
        public bool CursorTrailRandomOrderEnabled { get; set; }
        public int CursorTrailStyle { get; set; }
        public int CursorTrailColorMode { get; set; }
        public int CursorTrailPrimaryColorArgb { get; set; }
        public int CursorTrailSecondaryColorArgb { get; set; }
        public int CursorTrailSizePercent { get; set; }
        public int CursorTrailLengthPercent { get; set; }
        public int CursorTrailDensityPercent { get; set; }

        public const int TrailStyleCount = 7;
        public const int TrailOrderLen = 8;
        public int[] CursorTrailStyleThemes { get; private set; }
        public bool[] CursorTrailStyleUseCustom { get; private set; }
        public int[] CursorTrailStylePrimaryArgb { get; private set; }
        public int[] CursorTrailStyleSecondaryArgb { get; private set; }
        public int[] CursorTrailStyleColor3Argb { get; private set; }
        public int[] CursorTrailStyleColor4Argb { get; private set; }
        public int[][] CursorTrailStyleOrders { get; private set; }

        public SnowSettings()
        {
            ResetDefaults();
        }

        public void ResetDefaults()
        {
            ConfigFormatVersion = CurrentConfigFormatVersion;
            Enabled = false;
            FlakeDensityPercent = 110;
            FlakeSizeMultiplier = 1.0f;
            TargetFps = 60;
            UncappedFps = false;
            WindStrength = 1.15f;
            TurbulenceStrength = 1.25f;
            FallSpeedMultiplier = 1.0f;
            MaxWindowPileHeight = 14;
            MaxTaskbarPileHeight = 20;
            SettleOnWindows = true;
            SettleOnTaskbar = true;
            MouseSwirl = true;
            PauseOnFullscreen = true;
            MemoryBudgetMb = 128;
            MotionTrails = false;

            SnowmanEnabled = true;
            SnowmanMinIntervalSec = 40;
            SnowmanMaxIntervalSec = 130;
            SnowmanLifetimeSec = 95;
            SnowmanHatMode = SnowmanHatMode.TopHat;
            SnowmanRandomColors = false;
            SnowmanHatColorArgb = unchecked((int)0xFF222630);
            SnowmanScarfColorArgb = unchecked((int)0xFFD73038);
            SnowmanScarfStripeColorArgb = unchecked((int)0xFFF8E1C3);

            GarlandEnabled = true;
            GarlandColorMode = 0;
            GarlandCustomColorArgb = unchecked((int)0xFFFFAA3B);
            GarlandEffectMode = 1;
            GarlandBrightnessPercent = 90;
            GarlandAutoResolution = true;
            GarlandTargetWidth = 1920;
            GarlandTargetHeight = 1080;

            CursorThemeEnabled = false;
            CursorPreset = -1;
            CursorKind = 0;
            CursorCustomShape = 0;
            CursorCustomDecor = 1;
            CursorPrimaryColorArgb = unchecked((int)0xFF42B8FF);
            CursorAccentColorArgb = unchecked((int)0xFFFFFFFF);
            CursorSizePx = 36;
            CursorReplaceHand = false;
            CursorRandomEnabled = false;
            CursorCustomFilePath = "";
            CursorCustomHotspot = 0;
            CursorShapeThemes = new int[CursorShapeCount];
            CursorShapeUseCustom = new bool[CursorShapeCount];
            CursorShapePrimaryArgb = new[]
            {
                unchecked((int)0xFF42B8FF), // 0: Arrow
                unchecked((int)0xFFDA2A38), // 1: Santa Hat
                unchecked((int)0xFFFFCC3E), // 2: Magic Wand
                unchecked((int)0xFFE82E3E), // 3: Candy Cane
                unchecked((int)0xFF1EAE52), // 4: Tree
                unchecked((int)0xFF3A7CE4)  // 5: Mitten
            };
            CursorShapeAccentArgb = new[]
            {
                unchecked((int)0xFFFFFFFF),
                unchecked((int)0xFFF8FBFF),
                unchecked((int)0xFFFFF7C6),
                unchecked((int)0xFFFFFFFF),
                unchecked((int)0xFFFFD648),
                unchecked((int)0xFFFFFFFF)
            };
            CursorShapeDecor = new[] { 1, 1, 2, 0, 0, 0 };

            CursorTrailEnabled = false;
            CursorTrailRandomEnabled = false;
            CursorTrailRandomOrderEnabled = false;
            CursorTrailStyle = 0;
            CursorTrailColorMode = 0;
            CursorTrailPrimaryColorArgb = unchecked((int)0xFFF22A38);
            CursorTrailSecondaryColorArgb = unchecked((int)0xFFFFCC18);
            CursorTrailSizePercent = 100;
            CursorTrailLengthPercent = 100;
            CursorTrailDensityPercent = 100;

            CursorTrailStyleThemes = new int[TrailStyleCount];
            CursorTrailStyleUseCustom = new bool[TrailStyleCount];
            CursorTrailStylePrimaryArgb = new[]
            {
                unchecked((int)0xFFF22A38), // 0: Garland
                unchecked((int)0xFFE83440), // 1: Candy Canes
                unchecked((int)0xFFE82A38), // 2: Cookies
                unchecked((int)0xFFFFFFFF), // 3: Snowflakes
                unchecked((int)0xFFFF364A), // 4: Sparkles
                unchecked((int)0xFFF22A3A), // 5: Ornaments
                unchecked((int)0xFFF22A38)  // 6: Holiday Mix
            };
            CursorTrailStyleSecondaryArgb = new[]
            {
                unchecked((int)0xFFFFCC18), // 0: Gold
                unchecked((int)0xFFFFFFFF), // 1: White
                unchecked((int)0xFFFFFFFF), // 2: White
                unchecked((int)0xFF60E0FF), // 3: Cyan
                unchecked((int)0xFFFFD428), // 4: Gold
                unchecked((int)0xFFFFCA1C), // 5: Gold
                unchecked((int)0xFFFFCC18)  // 6: Gold
            };
            CursorTrailStyleColor3Argb = new[]
            {
                unchecked((int)0xFF20D85A), // 0: Green
                unchecked((int)0xFF24CE9B), // 1: Mint
                unchecked((int)0xFF20C456), // 2: Green
                unchecked((int)0xFF205CE4), // 3: Royal Blue
                unchecked((int)0xFF2CE676), // 4: Green
                unchecked((int)0xFF22D45C), // 5: Green
                unchecked((int)0xFF20D85A)  // 6: Green
            };
            CursorTrailStyleColor4Argb = new[]
            {
                unchecked((int)0xFF2C8EFF), // 0: Blue
                unchecked((int)0xFF38B2FF), // 1: Sky Blue
                unchecked((int)0xFFFFD230), // 2: Gold
                unchecked((int)0xFFAA68FF), // 3: Violet
                unchecked((int)0xFF38A2FF), // 4: Blue
                unchecked((int)0xFF3090FF), // 5: Blue
                unchecked((int)0xFF2C8EFF)  // 6: Blue
            };
            CursorTrailStyleOrders = new int[TrailStyleCount][];
            for (int i = 0; i < TrailStyleCount; i++)
                CursorTrailStyleOrders[i] = new[] { 0, 1, 2, 3, 0, 1, 2, 3 };
            SyncActiveTrailLegacyFields();

            AutoCheckUpdates = true;
            AutoInstallUpdates = false;
            UpdateSource = Updater.DefaultUpdateSource;
        }

        public SnowSettings Clone()
        {
            var copy = (SnowSettings)MemberwiseClone();
            if (CursorShapeThemes != null) copy.CursorShapeThemes = (int[])CursorShapeThemes.Clone();
            if (CursorShapeUseCustom != null) copy.CursorShapeUseCustom = (bool[])CursorShapeUseCustom.Clone();
            if (CursorShapePrimaryArgb != null) copy.CursorShapePrimaryArgb = (int[])CursorShapePrimaryArgb.Clone();
            if (CursorShapeAccentArgb != null) copy.CursorShapeAccentArgb = (int[])CursorShapeAccentArgb.Clone();
            if (CursorShapeDecor != null) copy.CursorShapeDecor = (int[])CursorShapeDecor.Clone();
            if (CursorTrailStyleThemes != null) copy.CursorTrailStyleThemes = (int[])CursorTrailStyleThemes.Clone();
            if (CursorTrailStyleUseCustom != null) copy.CursorTrailStyleUseCustom = (bool[])CursorTrailStyleUseCustom.Clone();
            if (CursorTrailStylePrimaryArgb != null) copy.CursorTrailStylePrimaryArgb = (int[])CursorTrailStylePrimaryArgb.Clone();
            if (CursorTrailStyleSecondaryArgb != null) copy.CursorTrailStyleSecondaryArgb = (int[])CursorTrailStyleSecondaryArgb.Clone();
            if (CursorTrailStyleColor3Argb != null) copy.CursorTrailStyleColor3Argb = (int[])CursorTrailStyleColor3Argb.Clone();
            if (CursorTrailStyleColor4Argb != null) copy.CursorTrailStyleColor4Argb = (int[])CursorTrailStyleColor4Argb.Clone();
            if (CursorTrailStyleOrders != null)
            {
                copy.CursorTrailStyleOrders = new int[CursorTrailStyleOrders.Length][];
                for (int i = 0; i < CursorTrailStyleOrders.Length; i++)
                {
                    copy.CursorTrailStyleOrders[i] = CursorTrailStyleOrders[i] != null
                        ? (int[])CursorTrailStyleOrders[i].Clone()
                        : new[] { 0, 1, 2, 3, 0, 1, 2, 3 };
                }
            }
            return copy;
        }

        private void EnsureCursorArrays()
        {
            if (CursorShapeThemes == null || CursorShapeThemes.Length != CursorShapeCount)
                CursorShapeThemes = new int[CursorShapeCount];
            if (CursorShapeUseCustom == null || CursorShapeUseCustom.Length != CursorShapeCount)
                CursorShapeUseCustom = new bool[CursorShapeCount];
            if (CursorShapePrimaryArgb == null || CursorShapePrimaryArgb.Length != CursorShapeCount)
            {
                CursorShapePrimaryArgb = new[]
                {
                    unchecked((int)0xFF42B8FF), unchecked((int)0xFFDA2A38), unchecked((int)0xFFFFCC3E),
                    unchecked((int)0xFFE82E3E), unchecked((int)0xFF1EAE52), unchecked((int)0xFF3A7CE4)
                };
            }
            if (CursorShapeAccentArgb == null || CursorShapeAccentArgb.Length != CursorShapeCount)
            {
                CursorShapeAccentArgb = new[]
                {
                    unchecked((int)0xFFFFFFFF), unchecked((int)0xFFF8FBFF), unchecked((int)0xFFFFF7C6),
                    unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFD648), unchecked((int)0xFFFFFFFF)
                };
            }
            if (CursorShapeDecor == null || CursorShapeDecor.Length != CursorShapeCount)
                CursorShapeDecor = new[] { 1, 1, 2, 0, 0, 0 };
        }

        public int GetActiveCursorTheme()
        {
            EnsureCursorArrays();
            return CursorShapeThemes[ClampInt(CursorKind, 0, CursorShapeCount - 1)];
        }

        public void SetActiveCursorTheme(int themeIdx)
        {
            EnsureCursorArrays();
            CursorShapeThemes[ClampInt(CursorKind, 0, CursorShapeCount - 1)] = ClampInt(themeIdx, 0, 4);
        }

        public bool GetActiveCursorUseCustom()
        {
            EnsureCursorArrays();
            return CursorShapeUseCustom[ClampInt(CursorKind, 0, CursorShapeCount - 1)];
        }

        public void SetActiveCursorUseCustom(bool useCustom)
        {
            EnsureCursorArrays();
            CursorShapeUseCustom[ClampInt(CursorKind, 0, CursorShapeCount - 1)] = useCustom;
        }

        public int GetActiveCursorPrimaryArgb()
        {
            EnsureCursorArrays();
            return CursorShapePrimaryArgb[ClampInt(CursorKind, 0, CursorShapeCount - 1)];
        }

        public void SetActiveCursorPrimaryArgb(int argb)
        {
            EnsureCursorArrays();
            CursorShapePrimaryArgb[ClampInt(CursorKind, 0, CursorShapeCount - 1)] = argb;
        }

        public int GetActiveCursorAccentArgb()
        {
            EnsureCursorArrays();
            return CursorShapeAccentArgb[ClampInt(CursorKind, 0, CursorShapeCount - 1)];
        }

        public void SetActiveCursorAccentArgb(int argb)
        {
            EnsureCursorArrays();
            CursorShapeAccentArgb[ClampInt(CursorKind, 0, CursorShapeCount - 1)] = argb;
        }

        public int GetActiveCursorDecor()
        {
            EnsureCursorArrays();
            return CursorShapeDecor[ClampInt(CursorKind, 0, CursorShapeCount - 1)];
        }

        public void SetActiveCursorDecor(int decor)
        {
            EnsureCursorArrays();
            CursorShapeDecor[ClampInt(CursorKind, 0, CursorShapeCount - 1)] = ClampInt(decor, 0, 4);
        }

        private void EnsureTrailArrays()
        {
            if (CursorTrailStyleThemes == null || CursorTrailStyleThemes.Length != TrailStyleCount)
                CursorTrailStyleThemes = new int[TrailStyleCount];
            if (CursorTrailStyleUseCustom == null || CursorTrailStyleUseCustom.Length != TrailStyleCount)
                CursorTrailStyleUseCustom = new bool[TrailStyleCount];
            if (CursorTrailStylePrimaryArgb == null || CursorTrailStylePrimaryArgb.Length != TrailStyleCount)
            {
                CursorTrailStylePrimaryArgb = new[]
                {
                    unchecked((int)0xFFF22A38), unchecked((int)0xFFE83440), unchecked((int)0xFFE82A38),
                    unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFF364A), unchecked((int)0xFFF22A3A), unchecked((int)0xFFF22A38)
                };
            }
            if (CursorTrailStyleSecondaryArgb == null || CursorTrailStyleSecondaryArgb.Length != TrailStyleCount)
            {
                CursorTrailStyleSecondaryArgb = new[]
                {
                    unchecked((int)0xFFFFCC18), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF),
                    unchecked((int)0xFF60E0FF), unchecked((int)0xFFFFD428), unchecked((int)0xFFFFCA1C), unchecked((int)0xFFFFCC18)
                };
            }
            if (CursorTrailStyleColor3Argb == null || CursorTrailStyleColor3Argb.Length != TrailStyleCount)
            {
                CursorTrailStyleColor3Argb = new[]
                {
                    unchecked((int)0xFF20D85A), unchecked((int)0xFF24CE9B), unchecked((int)0xFF20C456),
                    unchecked((int)0xFF205CE4), unchecked((int)0xFF2CE676), unchecked((int)0xFF22D45C), unchecked((int)0xFF20D85A)
                };
            }
            if (CursorTrailStyleColor4Argb == null || CursorTrailStyleColor4Argb.Length != TrailStyleCount)
            {
                CursorTrailStyleColor4Argb = new[]
                {
                    unchecked((int)0xFF2C8EFF), unchecked((int)0xFF38B2FF), unchecked((int)0xFFFFD230),
                    unchecked((int)0xFFAA68FF), unchecked((int)0xFF38A2FF), unchecked((int)0xFF3090FF), unchecked((int)0xFF2C8EFF)
                };
            }
            if (CursorTrailStyleOrders == null || CursorTrailStyleOrders.Length != TrailStyleCount)
                CursorTrailStyleOrders = new int[TrailStyleCount][];
            for (int i = 0; i < TrailStyleCount; i++)
            {
                if (CursorTrailStyleOrders[i] == null || CursorTrailStyleOrders[i].Length != TrailOrderLen)
                    CursorTrailStyleOrders[i] = new[] { 0, 1, 2, 3, 0, 1, 2, 3 };
            }
        }

        public int GetActiveTrailColorArgb(int slot)
        {
            EnsureTrailArrays();
            int st = ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1);
            switch (ClampInt(slot, 0, 3))
            {
                case 0: return CursorTrailStylePrimaryArgb[st];
                case 1: return CursorTrailStyleSecondaryArgb[st];
                case 2: return CursorTrailStyleColor3Argb[st];
                default: return CursorTrailStyleColor4Argb[st];
            }
        }

        public void SetActiveTrailColorArgb(int slot, int argb)
        {
            EnsureTrailArrays();
            int st = ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1);
            switch (ClampInt(slot, 0, 3))
            {
                case 0: CursorTrailStylePrimaryArgb[st] = argb; break;
                case 1: CursorTrailStyleSecondaryArgb[st] = argb; break;
                case 2: CursorTrailStyleColor3Argb[st] = argb; break;
                default: CursorTrailStyleColor4Argb[st] = argb; break;
            }
            SyncActiveTrailLegacyFields();
        }

        public int[] GetActiveTrailOrder()
        {
            EnsureTrailArrays();
            return CursorTrailStyleOrders[ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1)];
        }

        public void SetActiveTrailOrder(int[] order)
        {
            EnsureTrailArrays();
            int st = ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1);
            var dst = CursorTrailStyleOrders[st];
            for (int i = 0; i < TrailOrderLen; i++)
                dst[i] = (order != null && i < order.Length) ? ClampInt(order[i], 0, 3) : (i & 3);
        }

        public void ResetActiveTrailOrder()
        {
            SetActiveTrailOrder(new[] { 0, 1, 2, 3, 0, 1, 2, 3 });
        }

        public string GetActiveTrailOrderKey()
        {
            int[] ord = GetActiveTrailOrder();
            char[] ch = new char[TrailOrderLen];
            for (int i = 0; i < TrailOrderLen; i++)
                ch[i] = (char)('0' + ClampInt(ord[i], 0, 3));
            return new string(ch);
        }

        public void SyncActiveTrailLegacyFields()
        {
            EnsureTrailArrays();
            int st = ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1);
            CursorTrailColorMode = CursorTrailStyleUseCustom[st] ? 3 : CursorTrailStyleThemes[st];
            CursorTrailPrimaryColorArgb = CursorTrailStylePrimaryArgb[st];
            CursorTrailSecondaryColorArgb = CursorTrailStyleSecondaryArgb[st];
        }

        public int GetActiveTrailTheme()
        {
            EnsureTrailArrays();
            return CursorTrailStyleThemes[ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1)];
        }

        public void SetActiveTrailTheme(int themeIdx)
        {
            EnsureTrailArrays();
            int st = ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1);
            CursorTrailStyleThemes[st] = ClampInt(themeIdx, 0, 4);
            SyncActiveTrailLegacyFields();
        }

        public bool GetActiveTrailUseCustom()
        {
            EnsureTrailArrays();
            return CursorTrailStyleUseCustom[ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1)];
        }

        public void SetActiveTrailUseCustom(bool useCustom)
        {
            EnsureTrailArrays();
            int st = ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1);
            CursorTrailStyleUseCustom[st] = useCustom;
            SyncActiveTrailLegacyFields();
        }

        public int GetActiveTrailPrimaryArgb()
        {
            EnsureTrailArrays();
            return CursorTrailStylePrimaryArgb[ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1)];
        }

        public void SetActiveTrailPrimaryArgb(int argb)
        {
            EnsureTrailArrays();
            int st = ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1);
            CursorTrailStylePrimaryArgb[st] = argb;
            SyncActiveTrailLegacyFields();
        }

        public int GetActiveTrailSecondaryArgb()
        {
            EnsureTrailArrays();
            return CursorTrailStyleSecondaryArgb[ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1)];
        }

        public void SetActiveTrailSecondaryArgb(int argb)
        {
            EnsureTrailArrays();
            int st = ClampInt(CursorTrailStyle, 0, TrailStyleCount - 1);
            CursorTrailStyleSecondaryArgb[st] = argb;
            SyncActiveTrailLegacyFields();
        }

        public void Clamp()
        {
            FlakeDensityPercent = ClampInt(FlakeDensityPercent, 10, 2000);
            FlakeSizeMultiplier = ClampFloat(FlakeSizeMultiplier, 0.4f, 3.0f);
            TargetFps = ClampInt(TargetFps, 1, 9999);
            WindStrength = ClampFloat(WindStrength, 0f, 3.0f);
            TurbulenceStrength = ClampFloat(TurbulenceStrength, 0f, 3.0f);
            FallSpeedMultiplier = ClampFloat(FallSpeedMultiplier, 0.3f, 2.5f);
            MaxWindowPileHeight = ClampInt(MaxWindowPileHeight, 4, 32);
            MaxTaskbarPileHeight = ClampInt(MaxTaskbarPileHeight, 6, 40);
            MemoryBudgetMb = ClampInt(MemoryBudgetMb, 64, 1024);
            SnowmanMinIntervalSec = ClampInt(SnowmanMinIntervalSec, 5, 600);
            SnowmanMaxIntervalSec = ClampInt(SnowmanMaxIntervalSec, SnowmanMinIntervalSec, 1200);
            SnowmanLifetimeSec = ClampInt(SnowmanLifetimeSec, 10, 600);
            if (!Enum.IsDefined(typeof(SnowmanHatMode), SnowmanHatMode))
                SnowmanHatMode = SnowmanHatMode.TopHat;
            GarlandColorMode = ClampInt(GarlandColorMode, 0, 4);
            GarlandEffectMode = ClampInt(GarlandEffectMode, 0, 4);
            GarlandBrightnessPercent = ClampInt(GarlandBrightnessPercent, 30, 100);
            GarlandTargetWidth = ClampInt(GarlandTargetWidth, 640, 7680);
            GarlandTargetHeight = ClampInt(GarlandTargetHeight, 480, 4320);

            CursorPreset = ClampInt(CursorPreset, -1, 7);
            CursorKind = ClampInt(CursorKind, 0, CursorShapeCount);
            CursorCustomShape = ClampInt(CursorCustomShape, 0, 5);
            CursorCustomDecor = ClampInt(CursorCustomDecor, 0, 4);
            CursorSizePx = ClampInt(CursorSizePx, 24, 64);
            CursorCustomHotspot = ClampInt(CursorCustomHotspot, 0, 2);
            CursorCustomFilePath = (CursorCustomFilePath ?? "").Trim();
            EnsureCursorArrays();
            for (int i = 0; i < CursorShapeCount; i++)
            {
                CursorShapeThemes[i] = ClampInt(CursorShapeThemes[i], 0, 4);
                CursorShapeDecor[i] = ClampInt(CursorShapeDecor[i], 0, 4);
            }

            CursorTrailStyle = ClampInt(CursorTrailStyle, 0, 6);
            CursorTrailColorMode = ClampInt(CursorTrailColorMode, 0, 4);
            EnsureTrailArrays();
            for (int i = 0; i < TrailStyleCount; i++)
            {
                CursorTrailStyleThemes[i] = ClampInt(CursorTrailStyleThemes[i], 0, 4);
                for (int j = 0; j < TrailOrderLen; j++)
                    CursorTrailStyleOrders[i][j] = ClampInt(CursorTrailStyleOrders[i][j], 0, 3);
            }
            SyncActiveTrailLegacyFields();
            CursorTrailSizePercent = ClampInt(CursorTrailSizePercent, 50, 200);
            CursorTrailLengthPercent = ClampInt(CursorTrailLengthPercent, 40, 250);
            CursorTrailDensityPercent = ClampInt(CursorTrailDensityPercent, 40, 200);

            UpdateSource = (UpdateSource ?? "").Trim();
        }

        private static int ClampInt(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static float ClampFloat(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        public static string ConfigFilePath
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, AppName, "config.ini");
            }
        }

        public static SnowSettings Load()
        {
            var settings = new SnowSettings();
            try
            {
                string path = ConfigFilePath;
                if (!File.Exists(path))
                    return settings;

                // Existing config without ConfigFormatVersion is from <= v1.3.4
                settings.ConfigFormatVersion = 1;
                bool hasCursorKind = false;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    int iv;
                    float fv;
                    bool bv;
                    switch (key)
                    {
                        case "ConfigFormatVersion":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.ConfigFormatVersion = iv;
                            break;
                        case "Enabled":
                            if (bool.TryParse(val, out bv)) settings.Enabled = bv;
                            break;
                        case "FlakeDensityPercent":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.FlakeDensityPercent = iv;
                            break;
                        case "FlakeSizeMultiplier":
                            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) settings.FlakeSizeMultiplier = fv;
                            break;
                        case "TargetFps":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.TargetFps = iv;
                            break;
                        case "UncappedFps":
                            if (bool.TryParse(val, out bv)) settings.UncappedFps = bv;
                            break;
                        case "WindStrength":
                            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) settings.WindStrength = fv;
                            break;
                        case "TurbulenceStrength":
                            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) settings.TurbulenceStrength = fv;
                            break;
                        case "FallSpeedMultiplier":
                            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) settings.FallSpeedMultiplier = fv;
                            break;
                        case "MaxWindowPileHeight":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.MaxWindowPileHeight = iv;
                            break;
                        case "MaxTaskbarPileHeight":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.MaxTaskbarPileHeight = iv;
                            break;
                        case "SettleOnWindows":
                            if (bool.TryParse(val, out bv)) settings.SettleOnWindows = bv;
                            break;
                        case "SettleOnTaskbar":
                            if (bool.TryParse(val, out bv)) settings.SettleOnTaskbar = bv;
                            break;
                        case "MouseSwirl":
                            if (bool.TryParse(val, out bv)) settings.MouseSwirl = bv;
                            break;
                        case "PauseOnFullscreen":
                            if (bool.TryParse(val, out bv)) settings.PauseOnFullscreen = bv;
                            break;
                        case "MemoryBudgetMb":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.MemoryBudgetMb = iv;
                            break;
                        case "MotionTrails":
                            if (bool.TryParse(val, out bv)) settings.MotionTrails = bv;
                            break;
                        case "SnowmanEnabled":
                            if (bool.TryParse(val, out bv)) settings.SnowmanEnabled = bv;
                            break;
                        case "SnowmanMinIntervalSec":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.SnowmanMinIntervalSec = iv;
                            break;
                        case "SnowmanMaxIntervalSec":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.SnowmanMaxIntervalSec = iv;
                            break;
                        case "SnowmanLifetimeSec":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.SnowmanLifetimeSec = iv;
                            break;
                        case "SnowmanHatMode":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.SnowmanHatMode = (SnowmanHatMode)iv;
                            break;
                        case "SnowmanRandomColors":
                            if (bool.TryParse(val, out bv)) settings.SnowmanRandomColors = bv;
                            break;
                        case "SnowmanHatColorArgb":
                            if (int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) settings.SnowmanHatColorArgb = iv;
                            break;
                        case "SnowmanScarfColorArgb":
                            if (int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) settings.SnowmanScarfColorArgb = iv;
                            break;
                        case "SnowmanScarfStripeColorArgb":
                            if (int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) settings.SnowmanScarfStripeColorArgb = iv;
                            break;
                        case "GarlandEnabled":
                            if (bool.TryParse(val, out bv)) settings.GarlandEnabled = bv;
                            break;
                        case "GarlandColorMode":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.GarlandColorMode = iv;
                            break;
                        case "GarlandCustomColorArgb":
                            if (int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) settings.GarlandCustomColorArgb = iv;
                            break;
                        case "GarlandEffectMode":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.GarlandEffectMode = iv;
                            break;
                        case "GarlandBrightnessPercent":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.GarlandBrightnessPercent = iv;
                            break;
                        case "GarlandAutoResolution":
                            if (bool.TryParse(val, out bv)) settings.GarlandAutoResolution = bv;
                            break;
                        case "GarlandTargetWidth":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.GarlandTargetWidth = iv;
                            break;
                        case "GarlandTargetHeight":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.GarlandTargetHeight = iv;
                            break;
                        case "AutoCheckUpdates":
                            if (bool.TryParse(val, out bv)) settings.AutoCheckUpdates = bv;
                            break;
                        case "AutoInstallUpdates":
                            if (bool.TryParse(val, out bv)) settings.AutoInstallUpdates = bv;
                            break;
                        case "UpdateSource":
                            if (!string.IsNullOrWhiteSpace(val)) settings.UpdateSource = val.Trim();
                            break;
                        case "AutoStartInitialized":
                            if (bool.TryParse(val, out bv)) settings.AutoStartInitialized = bv;
                            break;
                        case "CursorThemeEnabled":
                            if (bool.TryParse(val, out bv)) settings.CursorThemeEnabled = bv;
                            break;
                        case "CursorPreset":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorPreset = iv;
                            break;
                        case "CursorCustomShape":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorCustomShape = iv;
                            break;
                        case "CursorCustomDecor":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorCustomDecor = iv;
                            break;
                        case "CursorPrimaryColorArgb":
                            if (int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) settings.CursorPrimaryColorArgb = iv;
                            break;
                        case "CursorAccentColorArgb":
                            if (int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) settings.CursorAccentColorArgb = iv;
                            break;
                        case "CursorSizePx":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorSizePx = iv;
                            break;
                        case "CursorReplaceHand":
                            if (bool.TryParse(val, out bv)) settings.CursorReplaceHand = bv;
                            break;
                        case "CursorRandomEnabled":
                            if (bool.TryParse(val, out bv)) settings.CursorRandomEnabled = bv;
                            break;
                        case "CursorCustomFilePath":
                            settings.CursorCustomFilePath = val.Trim();
                            break;
                        case "CursorCustomHotspot":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorCustomHotspot = iv;
                            break;
                        case "CursorTrailEnabled":
                            if (bool.TryParse(val, out bv)) settings.CursorTrailEnabled = bv;
                            break;
                        case "CursorTrailRandomEnabled":
                            if (bool.TryParse(val, out bv)) settings.CursorTrailRandomEnabled = bv;
                            break;
                        case "CursorTrailRandomOrderEnabled":
                            if (bool.TryParse(val, out bv)) settings.CursorTrailRandomOrderEnabled = bv;
                            break;
                        case "CursorTrailStyle":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorTrailStyle = iv;
                            break;
                        case "CursorTrailColorMode":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorTrailColorMode = iv;
                            break;
                        case "CursorTrailPrimaryColorArgb":
                            if (int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) settings.CursorTrailPrimaryColorArgb = iv;
                            break;
                        case "CursorTrailSecondaryColorArgb":
                            if (int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) settings.CursorTrailSecondaryColorArgb = iv;
                            break;
                        case "CursorTrailSizePercent":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorTrailSizePercent = iv;
                            break;
                        case "CursorTrailLengthPercent":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorTrailLengthPercent = iv;
                            break;
                        case "CursorTrailDensityPercent":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) settings.CursorTrailDensityPercent = iv;
                            break;
                        case "CursorTrailStyleThemes":
                            ParseIntCsv(val, settings.CursorTrailStyleThemes);
                            break;
                        case "CursorTrailStyleUseCustom":
                            ParseBoolCsv(val, settings.CursorTrailStyleUseCustom);
                            break;
                        case "CursorTrailStylePrimary":
                            ParseHexCsv(val, settings.CursorTrailStylePrimaryArgb);
                            break;
                        case "CursorTrailStyleSecondary":
                            ParseHexCsv(val, settings.CursorTrailStyleSecondaryArgb);
                            break;
                        case "CursorTrailStyleColor3":
                            ParseHexCsv(val, settings.CursorTrailStyleColor3Argb);
                            break;
                        case "CursorTrailStyleColor4":
                            ParseHexCsv(val, settings.CursorTrailStyleColor4Argb);
                            break;
                        case "CursorTrailStyleOrders":
                            ParseOrdersCsv(val, settings.CursorTrailStyleOrders);
                            break;
                        case "CursorKind":
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv))
                            {
                                settings.CursorKind = iv;
                                hasCursorKind = true;
                            }
                            break;
                        case "CursorShapeThemes":
                            ParseIntCsv(val, settings.CursorShapeThemes);
                            break;
                        case "CursorShapeUseCustom":
                            ParseBoolCsv(val, settings.CursorShapeUseCustom);
                            break;
                        case "CursorShapePrimary":
                            ParseHexCsv(val, settings.CursorShapePrimaryArgb);
                            break;
                        case "CursorShapeAccent":
                            ParseHexCsv(val, settings.CursorShapeAccentArgb);
                            break;
                        case "CursorShapeDecor":
                            ParseIntCsv(val, settings.CursorShapeDecor);
                            break;
                    }
                }
                if (!hasCursorKind && settings.CursorPreset >= 0)
                {
                    MigrateLegacyCursorPreset(settings);
                }
                else if (hasCursorKind)
                {
                    settings.CursorPreset = -1;
                }
            }
            catch
            {
                // Keep defaults on malformed/inaccessible config
            }

            settings.Clamp();
            if (settings.ConfigFormatVersion < CurrentConfigFormatVersion)
            {
                if (settings.ConfigFormatVersion < 2)
                {
                    // Legacy <= v1.3.4 upgrade: start with snow paused so settings open cleanly first
                    settings.Enabled = false;
                }
                // One-time safe v1.4 migration: keep all cursor & trail options off until user enables them
                settings.CursorThemeEnabled = false;
                settings.CursorReplaceHand = false;
                settings.CursorRandomEnabled = false;
                settings.CursorTrailEnabled = false;
                settings.CursorTrailRandomEnabled = false;
                settings.CursorTrailRandomOrderEnabled = false;
                settings.ConfigFormatVersion = CurrentConfigFormatVersion;
                settings.Save();
            }
            return settings;
        }

        public void Save()
        {
            Clamp();
            try
            {
                string path = ConfigFilePath;
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine("# DesktopSnow Configuration");
                sb.AppendLine("ConfigFormatVersion=" + ConfigFormatVersion.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Enabled=" + Enabled);
                sb.AppendLine("FlakeDensityPercent=" + FlakeDensityPercent.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("FlakeSizeMultiplier=" + FlakeSizeMultiplier.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("TargetFps=" + TargetFps.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("UncappedFps=" + UncappedFps);
                sb.AppendLine("WindStrength=" + WindStrength.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("TurbulenceStrength=" + TurbulenceStrength.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("FallSpeedMultiplier=" + FallSpeedMultiplier.ToString("0.###", CultureInfo.InvariantCulture));
                sb.AppendLine("MaxWindowPileHeight=" + MaxWindowPileHeight.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("MaxTaskbarPileHeight=" + MaxTaskbarPileHeight.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("SettleOnWindows=" + SettleOnWindows);
                sb.AppendLine("SettleOnTaskbar=" + SettleOnTaskbar);
                sb.AppendLine("MouseSwirl=" + MouseSwirl);
                sb.AppendLine("PauseOnFullscreen=" + PauseOnFullscreen);
                sb.AppendLine("MemoryBudgetMb=" + MemoryBudgetMb.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("MotionTrails=" + MotionTrails);
                sb.AppendLine("SnowmanEnabled=" + SnowmanEnabled);
                sb.AppendLine("SnowmanMinIntervalSec=" + SnowmanMinIntervalSec.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("SnowmanMaxIntervalSec=" + SnowmanMaxIntervalSec.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("SnowmanLifetimeSec=" + SnowmanLifetimeSec.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("SnowmanHatMode=" + ((int)SnowmanHatMode).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("SnowmanRandomColors=" + SnowmanRandomColors);
                sb.AppendLine("SnowmanHatColorArgb=" + SnowmanHatColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("SnowmanScarfColorArgb=" + SnowmanScarfColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("SnowmanScarfStripeColorArgb=" + SnowmanScarfStripeColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("GarlandEnabled=" + GarlandEnabled);
                sb.AppendLine("GarlandColorMode=" + GarlandColorMode.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("GarlandCustomColorArgb=" + GarlandCustomColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("GarlandEffectMode=" + GarlandEffectMode.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("GarlandBrightnessPercent=" + GarlandBrightnessPercent.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("GarlandAutoResolution=" + GarlandAutoResolution);
                sb.AppendLine("GarlandTargetWidth=" + GarlandTargetWidth.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("GarlandTargetHeight=" + GarlandTargetHeight.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("AutoCheckUpdates=" + AutoCheckUpdates);
                sb.AppendLine("AutoInstallUpdates=" + AutoInstallUpdates);
                sb.AppendLine("UpdateSource=" + (UpdateSource ?? ""));
                sb.AppendLine("AutoStartInitialized=" + AutoStartInitialized);
                sb.AppendLine("CursorThemeEnabled=" + CursorThemeEnabled);
                sb.AppendLine("CursorPreset=" + CursorPreset.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorCustomShape=" + CursorCustomShape.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorCustomDecor=" + CursorCustomDecor.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorPrimaryColorArgb=" + CursorPrimaryColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("CursorAccentColorArgb=" + CursorAccentColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("CursorSizePx=" + CursorSizePx.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorReplaceHand=" + CursorReplaceHand);
                sb.AppendLine("CursorRandomEnabled=" + CursorRandomEnabled);
                sb.AppendLine("CursorCustomFilePath=" + (CursorCustomFilePath ?? ""));
                sb.AppendLine("CursorCustomHotspot=" + CursorCustomHotspot.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorTrailEnabled=" + CursorTrailEnabled);
                sb.AppendLine("CursorTrailRandomEnabled=" + CursorTrailRandomEnabled);
                sb.AppendLine("CursorTrailRandomOrderEnabled=" + CursorTrailRandomOrderEnabled);
                sb.AppendLine("CursorTrailStyle=" + CursorTrailStyle.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorTrailColorMode=" + CursorTrailColorMode.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorTrailPrimaryColorArgb=" + CursorTrailPrimaryColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("CursorTrailSecondaryColorArgb=" + CursorTrailSecondaryColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("CursorTrailSizePercent=" + CursorTrailSizePercent.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorTrailLengthPercent=" + CursorTrailLengthPercent.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorTrailDensityPercent=" + CursorTrailDensityPercent.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorTrailStyleThemes=" + FormatIntCsv(CursorTrailStyleThemes));
                sb.AppendLine("CursorTrailStyleUseCustom=" + FormatBoolCsv(CursorTrailStyleUseCustom));
                sb.AppendLine("CursorTrailStylePrimary=" + FormatHexCsv(CursorTrailStylePrimaryArgb));
                sb.AppendLine("CursorTrailStyleSecondary=" + FormatHexCsv(CursorTrailStyleSecondaryArgb));
                sb.AppendLine("CursorTrailStyleColor3=" + FormatHexCsv(CursorTrailStyleColor3Argb));
                sb.AppendLine("CursorTrailStyleColor4=" + FormatHexCsv(CursorTrailStyleColor4Argb));
                sb.AppendLine("CursorTrailStyleOrders=" + FormatOrdersCsv(CursorTrailStyleOrders));
                sb.AppendLine("CursorKind=" + CursorKind.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CursorShapeThemes=" + FormatIntCsv(CursorShapeThemes));
                sb.AppendLine("CursorShapeUseCustom=" + FormatBoolCsv(CursorShapeUseCustom));
                sb.AppendLine("CursorShapePrimary=" + FormatHexCsv(CursorShapePrimaryArgb));
                sb.AppendLine("CursorShapeAccent=" + FormatHexCsv(CursorShapeAccentArgb));
                sb.AppendLine("CursorShapeDecor=" + FormatIntCsv(CursorShapeDecor));

                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
                // Non-fatal
            }
        }

        private static string StartupShortcutPath
        {
            get
            {
                string startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                return Path.Combine(startupDir, AppName + ".lnk");
            }
        }

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, int fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
            void Resolve(IntPtr hwnd, int fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        private static string SessionSentinelPath
        {
            get
            {
                return Path.Combine(Path.GetDirectoryName(ConfigFilePath), "session.active");
            }
        }

        public static bool WasPreviousSessionDirty()
        {
            try
            {
                return File.Exists(SessionSentinelPath);
            }
            catch
            {
                return false;
            }
        }

        public static void MarkSessionActive(bool active)
        {
            try
            {
                string path = SessionSentinelPath;
                if (active)
                {
                    string dir = Path.GetDirectoryName(path);
                    if (!Directory.Exists(dir))
                        Directory.CreateDirectory(dir);
                    if (!File.Exists(path))
                        File.WriteAllText(path, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture), Encoding.UTF8);
                }
                else
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }
            }
            catch
            {
                // Non-fatal
            }
        }

        private static void ParseIntCsv(string s, int[] dst)
        {
            if (string.IsNullOrEmpty(s) || dst == null) return;
            string[] parts = s.Split(',');
            for (int i = 0; i < parts.Length && i < dst.Length; i++)
            {
                int v;
                if (int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                    dst[i] = v;
            }
        }

        private static void ParseBoolCsv(string s, bool[] dst)
        {
            if (string.IsNullOrEmpty(s) || dst == null) return;
            string[] parts = s.Split(',');
            for (int i = 0; i < parts.Length && i < dst.Length; i++)
            {
                string t = parts[i].Trim();
                bool bv;
                if (t == "1") dst[i] = true;
                else if (t == "0") dst[i] = false;
                else if (bool.TryParse(t, out bv)) dst[i] = bv;
            }
        }

        private static void ParseHexCsv(string s, int[] dst)
        {
            if (string.IsNullOrEmpty(s) || dst == null) return;
            string[] parts = s.Split(',');
            for (int i = 0; i < parts.Length && i < dst.Length; i++)
            {
                int v;
                if (int.TryParse(parts[i].Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                    dst[i] = v;
            }
        }

        private static string FormatIntCsv(int[] src)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < src.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(src[i].ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static string FormatBoolCsv(bool[] src)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < src.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(src[i] ? '1' : '0');
            }
            return sb.ToString();
        }

        private static string FormatHexCsv(int[] src)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < src.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(src[i].ToString("X8", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static void MigrateLegacyCursorPreset(SnowSettings s)
        {
            switch (s.CursorPreset)
            {
                case 0:
                    s.CursorKind = ClampInt(s.CursorCustomShape, 0, CursorShapeCount - 1);
                    s.SetActiveCursorUseCustom(true);
                    s.SetActiveCursorPrimaryArgb(s.CursorPrimaryColorArgb);
                    s.SetActiveCursorAccentArgb(s.CursorAccentColorArgb);
                    s.SetActiveCursorDecor(s.CursorCustomDecor);
                    break;
                case 1: s.CursorKind = 0; s.SetActiveCursorUseCustom(false); s.SetActiveCursorTheme(0); break;
                case 2: s.CursorKind = 4; s.SetActiveCursorUseCustom(false); s.SetActiveCursorTheme(0); break;
                case 3: s.CursorKind = 3; s.SetActiveCursorUseCustom(false); s.SetActiveCursorTheme(0); break;
                case 4: s.CursorKind = 1; s.SetActiveCursorUseCustom(false); s.SetActiveCursorTheme(0); break;
                case 5: s.CursorKind = 2; s.SetActiveCursorUseCustom(false); s.SetActiveCursorTheme(0); break;
                case 6: s.CursorKind = 5; s.SetActiveCursorUseCustom(false); s.SetActiveCursorTheme(0); break;
                case 7: s.CursorKind = 6; break;
                default: s.CursorKind = 0; break;
            }
            s.CursorPreset = -1;
        }

        private static void ParseOrdersCsv(string s, int[][] dst)
        {
            if (string.IsNullOrEmpty(s) || dst == null) return;
            string[] parts = s.Split(',');
            for (int i = 0; i < parts.Length && i < dst.Length; i++)
            {
                string tok = parts[i].Trim();
                if (dst[i] == null || dst[i].Length != TrailOrderLen)
                    dst[i] = new int[TrailOrderLen];
                for (int j = 0; j < TrailOrderLen; j++)
                {
                    if (j < tok.Length && tok[j] >= '0' && tok[j] <= '3')
                        dst[i][j] = tok[j] - '0';
                    else
                        dst[i][j] = j & 3;
                }
            }
        }

        private static string FormatOrdersCsv(int[][] src)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < src.Length; i++)
            {
                if (i > 0) sb.Append(',');
                int[] row = src[i];
                for (int j = 0; j < TrailOrderLen; j++)
                {
                    int v = (row != null && j < row.Length) ? ClampInt(row[j], 0, 3) : (j & 3);
                    sb.Append((char)('0' + v));
                }
            }
            return sb.ToString();
        }

        public static bool WasCursorSessionDirty()
        {
            try
            {
                return File.Exists(CursorSessionSentinelPath);
            }
            catch
            {
                return false;
            }
        }

        private static string CursorSessionSentinelPath
        {
            get
            {
                return Path.Combine(Path.GetDirectoryName(ConfigFilePath), "cursor.active");
            }
        }

        public static void MarkCursorSessionActive(bool active)
        {
            try
            {
                string path = CursorSessionSentinelPath;
                if (active)
                {
                    string dir = Path.GetDirectoryName(path);
                    if (!Directory.Exists(dir))
                        Directory.CreateDirectory(dir);
                    if (!File.Exists(path))
                        File.WriteAllText(path, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture), Encoding.UTF8);
                }
                else
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }
            }
            catch
            {
                // Non-fatal
            }
        }

        public static bool IsPersistentExecutablePath()
        {
            try
            {
                string exePath = Path.GetFullPath(Application.ExecutablePath);
                string tempDir = Path.GetFullPath(Path.GetTempPath());
                return !exePath.StartsWith(tempDir, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                return File.Exists(StartupShortcutPath);
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAutoStart(bool enable)
        {
            try
            {
                string lnk = StartupShortcutPath;
                if (enable)
                {
                    string exePath = Application.ExecutablePath;
                    var link = (IShellLinkW)new ShellLink();
                    link.SetPath(exePath);
                    link.SetArguments("--background");
                    link.SetWorkingDirectory(Path.GetDirectoryName(exePath));
                    link.SetDescription("DesktopSnow");
                    link.SetIconLocation(exePath, 0);
                    ((IPersistFile)link).Save(lnk, false);
                }
                else
                {
                    if (File.Exists(lnk))
                        File.Delete(lnk);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
