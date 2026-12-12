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
        public const int CurrentConfigFormatVersion = 2;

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

            AutoCheckUpdates = true;
            AutoInstallUpdates = false;
            UpdateSource = Updater.DefaultUpdateSource;
        }

        public SnowSettings Clone()
        {
            return (SnowSettings)MemberwiseClone();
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
                    }
                }
            }
            catch
            {
                // Keep defaults on malformed/inaccessible config
            }

            settings.Clamp();
            if (settings.ConfigFormatVersion < CurrentConfigFormatVersion)
            {
                // One-time safe migration from <= v1.3.4: start with snow paused so settings open cleanly first
                settings.Enabled = false;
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
