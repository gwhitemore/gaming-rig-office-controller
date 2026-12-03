using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace StreamDeckModeHelper
{
    public class HelperForm : Form
    {
        private System.Windows.Forms.Timer _hideTimer;

        public HelperForm(string modeTitle)
        {
            Text = modeTitle;
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null)
                {
                    Icon = exeIcon;
                }
            }
            catch
            {
            }
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(1, 1);
            Opacity = 0.01;
            TopMost = false;

            _hideTimer = new System.Windows.Forms.Timer();
            _hideTimer.Interval = 200;
            _hideTimer.Tick += delegate
            {
                _hideTimer.Stop();
                Opacity = 0.0;
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _hideTimer.Start();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string exeName = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
            bool isF1 = exeName.ToUpperInvariant().Contains("F1");

            if (args != null && args.Length > 0 && string.Equals(args[0], "--trigger", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using (WebClient wc = new WebClient())
                    {
                        wc.DownloadString(isF1 ? "http://127.0.0.1:17500/profile/f1" : "http://127.0.0.1:17500/profile/main");
                    }
                }
                catch
                {
                }
                return;
            }

            string mutexName = "Global\\" + exeName + "_SingleInstance";
            bool createdNew;
            using (Mutex mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new HelperForm(isF1 ? "StreamDeck F1 Rig Mode" : "StreamDeck Main Gaming Mode"));
            }
        }
    }
}
