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

            if (args != null && args.Length >= 2 && args[0] == "--cleanup-update")
            {
                Updater.TryCleanupTempUpdate(args[1]);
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
                Application.Run(new SnowAppContext());
            }
            return 0;
        }
    }
}
