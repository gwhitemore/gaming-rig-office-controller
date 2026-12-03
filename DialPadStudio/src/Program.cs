using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DialPadStudio
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "DialPadStudio_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("DialPad Studio is already running in the system tray.", "DialPad Studio",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var profiles = new ProfileManager(baseDir);

                using (var engine = new InputEngine())
                {
                    engine.IsEnabled = profiles.Config.Enabled;
                    engine.Start();

                    using (var form = new MainForm(profiles, engine))
                    {
                        Application.Run(form);
                    }
                }
            }
        }
    }
}
