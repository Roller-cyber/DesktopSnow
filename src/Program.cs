using System;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

namespace DesktopSnow
{
    internal static class Program
    {
        public const string MutexName = @"Local\DesktopSnow_SingleInstance_Mutex";

        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length >= 3 && args[0] == "--apply-update")
            {
                int oldPid;
                if (int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out oldPid))
                    return Updater.RunApplyUpdateMode(oldPid, args[2]);
            }

            bool startInBackground = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--background")
                    {
                        startInBackground = true;
                    }
                    else if (args[i] == "--cleanup-update")
                    {
                        startInBackground = true;
                        if (i + 1 < args.Length)
                        {
                            Updater.TryCleanupTempUpdate(args[i + 1]);
                            i++;
                        }
                    }
                }
            }

            NativeMethods.EnablePerMonitorDpi();

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (var evt = EventWaitHandle.OpenExisting(SnowAppContext.ShowSettingsEventName))
                        {
                            evt.Set();
                        }
                    }
                    catch
                    {
                        MessageBox.Show(
                            "DesktopSnow уже запущен! Проверьте значок снежинки в трее (возле часов).",
                            "DesktopSnow",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                AppDomain.CurrentDomain.ProcessExit += (s, e) => CursorEngine.RestoreSystemCursors();
                Application.Run(new SnowAppContext(startInBackground));
                CursorEngine.RestoreSystemCursors();
            }
            return 0;
        }
    }
}
