using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Security.Principal;

namespace GamingRigController
{
    public enum IflagControllerStatus
    {
        NotDetected,
        Fixed,
        NeedsFix
    }

    public class HardwareStatus
    {
        public bool FanatecConnected { get; set; }
        public string FanatecDetail { get; set; }
        public bool BassShakerConnected { get; set; }
        public string BassShakerDetail { get; set; }
        public bool SoundBlasterSpdifConnected { get; set; }
        public string SoundBlasterDetail { get; set; }
        public bool Stage360AudioConnected { get; set; }
        public string Stage360Detail { get; set; }

        public bool SimHubRunning { get; set; }
        public bool FanatecAppRunning { get; set; }
        public bool CrewChiefRunning { get; set; }

        public HardwareStatus()
        {
            FanatecDetail = "Not detected";
            BassShakerDetail = "Not detected";
            SoundBlasterDetail = "Not detected";
            Stage360Detail = "Not detected";
        }
    }

    public static class HardwareAndProcessManager
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "GamingRigController";

        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIGCF_ALLCLASSES = 0x00000004;
        private const uint SPDRP_DEVICEDESC = 0x00000000;
        private const uint SPDRP_HARDWAREID = 0x00000001;
        private const uint SPDRP_MFG = 0x0000000B;
        private const uint SPDRP_FRIENDLYNAME = 0x0000000C;
        private const uint WM_CLOSE = 0x0010;
        private const uint WM_QUIT = 0x0012;
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(
            IntPtr ClassGuid,
            string Enumerator,
            IntPtr hwndParent,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(
            IntPtr DeviceInfoSet,
            uint MemberIndex,
            ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceRegistryProperty(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            uint Property,
            out uint PropertyRegDataType,
            byte[] PropertyBuffer,
            uint PropertyBufferSize,
            out uint RequiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        public static HardwareStatus ScanStatus(AppConfig config, List<AudioEndpointInfo> audioDevices)
        {
            HardwareStatus status = new HardwareStatus();

            ScanFanatecUsb(status);

            if (audioDevices != null)
            {
                AudioEndpointInfo shaker = AudioManager.FindBassShakerEndpoint(audioDevices);
                if (shaker != null)
                {
                    status.BassShakerConnected = true;
                    status.BassShakerDetail = shaker.FriendlyName;
                }

                AudioEndpointInfo spdif = AudioManager.FindMatchingNonShaker(
                    audioDevices, config != null ? config.F1AudioPattern : "SPDIF|S/PDIF|Optical|Sound Blaster");
                if (spdif != null)
                {
                    status.SoundBlasterSpdifConnected = true;
                    status.SoundBlasterDetail = spdif.FriendlyName;
                }

                AudioEndpointInfo stage = AudioManager.FindMatchingNonShaker(
                    audioDevices, config != null ? config.MainAudioPattern : "Stage 360");
                if (stage != null)
                {
                    status.Stage360AudioConnected = true;
                    status.Stage360Detail = stage.FriendlyName;
                }
            }

            status.SimHubRunning = IsAnyProcessRunning(new string[] { "SimHubWPF", "SimHub" });
            status.FanatecAppRunning = IsAnyProcessRunning(new string[] { "FanaLab", "Fanatec", "FanatecControlPanel", "FwBase" });
            status.CrewChiefRunning = IsAnyProcessRunning(new string[] { "CrewChiefV4" });

            return status;
        }

        private static void ScanFanatecUsb(HardwareStatus status)
        {
            IntPtr hDevInfo = IntPtr.Zero;
            try
            {
                hDevInfo = SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
                if (hDevInfo == IntPtr.Zero || hDevInfo == new IntPtr(-1))
                {
                    return;
                }

                SP_DEVINFO_DATA devData = new SP_DEVINFO_DATA();
                devData.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA));

                uint idx = 0;
                List<string> fanatecNames = new List<string>();
                while (SetupDiEnumDeviceInfo(hDevInfo, idx, ref devData))
                {
                    idx++;
                    string hwId = GetDeviceStringProperty(hDevInfo, ref devData, SPDRP_HARDWAREID);
                    string desc = GetDeviceStringProperty(hDevInfo, ref devData, SPDRP_DEVICEDESC);
                    string friendly = GetDeviceStringProperty(hDevInfo, ref devData, SPDRP_FRIENDLYNAME);
                    string mfg = GetDeviceStringProperty(hDevInfo, ref devData, SPDRP_MFG);

                    string combined = (hwId + " " + desc + " " + friendly + " " + mfg).ToUpperInvariant();
                    if (combined.Contains("VID_0EB7") || combined.Contains("FANATEC"))
                    {
                        status.FanatecConnected = true;
                        string label = !string.IsNullOrEmpty(friendly) ? friendly : desc;
                        if (!string.IsNullOrEmpty(label) && !fanatecNames.Contains(label))
                        {
                            fanatecNames.Add(label);
                        }
                    }
                }

                if (status.FanatecConnected)
                {
                    status.FanatecDetail = fanatecNames.Count > 0
                        ? string.Format("{0} ({1} USB node{2})", fanatecNames[0], fanatecNames.Count, fanatecNames.Count == 1 ? "" : "s")
                        : "Connected (VID_0EB7)";
                }
            }
            catch
            {
                // Ignore setupapi access errors in restricted environments
            }
            finally
            {
                if (hDevInfo != IntPtr.Zero && hDevInfo != new IntPtr(-1))
                {
                    try { SetupDiDestroyDeviceInfoList(hDevInfo); } catch { }
                }
            }
        }

        private static string GetDeviceStringProperty(IntPtr hDevInfo, ref SP_DEVINFO_DATA devData, uint prop)
        {
            try
            {
                byte[] buf = new byte[512];
                uint regType;
                uint reqSize;
                if (SetupDiGetDeviceRegistryProperty(hDevInfo, ref devData, prop, out regType, buf, (uint)buf.Length, out reqSize))
                {
                    string raw = System.Text.Encoding.Unicode.GetString(buf, 0, (int)Math.Min(reqSize, (uint)buf.Length));
                    return raw.Replace("\0", " ").Trim();
                }
            }
            catch
            {
            }
            return "";
        }

        public static bool IsAnyProcessRunning(string[] names)
        {
            if (names == null)
            {
                return false;
            }
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(names[i]);
                    if (procs != null && procs.Length > 0)
                    {
                        return true;
                    }
                }
                catch
                {
                }
            }
            return false;
        }

        public static string ToggleSimApp(string appKey, AppConfig config)
        {
            if (config == null)
            {
                return "";
            }

            if (string.Equals(appKey, "simhub", StringComparison.OrdinalIgnoreCase))
            {
                if (IsAnyProcessRunning(new string[] { "SimHubWPF", "SimHub" }))
                {
                    StopProcesses(new string[] { "SimHubWPF", "SimHub" });
                    return "Stopped SimHub.";
                }
                return StartExecutable(config.SimHubPath, "SimHub");
            }

            if (string.Equals(appKey, "fanatec", StringComparison.OrdinalIgnoreCase))
            {
                if (IsAnyProcessRunning(new string[] { "FanaLab", "Fanatec", "FanatecControlPanel" }))
                {
                    StopProcesses(new string[] { "FanaLab", "Fanatec", "FanatecControlPanel" });
                    return "Stopped Fanatec/FanaLab.";
                }
                return StartExecutable(config.FanatecPath, "FanaLab");
            }

            if (string.Equals(appKey, "crewchief", StringComparison.OrdinalIgnoreCase))
            {
                if (IsAnyProcessRunning(new string[] { "CrewChiefV4" }))
                {
                    StopProcesses(new string[] { "CrewChiefV4" });
                    return "Stopped CrewChief.";
                }
                return StartExecutable(config.CrewChiefPath, "CrewChief");
            }

            if (string.Equals(appKey, "nanoleaf", StringComparison.OrdinalIgnoreCase))
            {
                string[] nanoProcs = new string[] { "Nanoleaf Desktop", "Nanoleaf Desktop App", "Nanoleaf" };
                if (IsAnyProcessRunning(nanoProcs))
                {
                    StopProcesses(nanoProcs);
                    return "Stopped Nanoleaf Desktop App.";
                }
                return StartNanoleafDesktopApp();
            }

            return "";
        }

        public static string LaunchOrFocusSimApp(string appKey, AppConfig config)
        {
            if (config == null) return "";

            if (string.Equals(appKey, "simhub", StringComparison.OrdinalIgnoreCase))
            {
                Process[] procs = Process.GetProcessesByName("SimHubWPF");
                if (procs == null || procs.Length == 0) procs = Process.GetProcessesByName("SimHub");
                if (procs != null && procs.Length > 0)
                {
                    foreach (Process p in procs)
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            ShowWindow(p.MainWindowHandle, SW_RESTORE);
                            SetForegroundWindow(p.MainWindowHandle);
                            return "SimHub brought to front.";
                        }
                    }
                    return "SimHub is running.";
                }
                return StartExecutable(config.SimHubPath, "SimHub");
            }

            if (string.Equals(appKey, "fanatec", StringComparison.OrdinalIgnoreCase))
            {
                Process[] procs = Process.GetProcessesByName("FanaLab");
                if (procs == null || procs.Length == 0) procs = Process.GetProcessesByName("FanatecControlPanel");
                if (procs != null && procs.Length > 0)
                {
                    foreach (Process p in procs)
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            ShowWindow(p.MainWindowHandle, SW_RESTORE);
                            SetForegroundWindow(p.MainWindowHandle);
                            return "FanaLab brought to front.";
                        }
                    }
                    return "FanaLab is running.";
                }
                return StartExecutable(config.FanatecPath, "FanaLab");
            }

            if (string.Equals(appKey, "crewchief", StringComparison.OrdinalIgnoreCase))
            {
                Process[] procs = Process.GetProcessesByName("CrewChiefV4");
                if (procs != null && procs.Length > 0)
                {
                    foreach (Process p in procs)
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            ShowWindow(p.MainWindowHandle, SW_RESTORE);
                            SetForegroundWindow(p.MainWindowHandle);
                            return "CrewChief brought to front.";
                        }
                    }
                    return "CrewChief is running.";
                }
                return StartExecutable(config.CrewChiefPath, "CrewChief");
            }

            if (string.Equals(appKey, "nanoleaf", StringComparison.OrdinalIgnoreCase))
            {
                return LaunchOrFocusNanoleaf();
            }

            return "";
        }

        private static string LaunchOrFocusNanoleaf()
        {
            string[] nanoProcs = new string[] { "Nanoleaf Desktop", "Nanoleaf Desktop App", "Nanoleaf" };
            for (int i = 0; i < nanoProcs.Length; i++)
            {
                Process[] procs = Process.GetProcessesByName(nanoProcs[i]);
                if (procs != null && procs.Length > 0)
                {
                    foreach (Process p in procs)
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            ShowWindow(p.MainWindowHandle, SW_RESTORE);
                            SetForegroundWindow(p.MainWindowHandle);
                            return "Nanoleaf Desktop (Pegboard) brought to front.";
                        }
                    }
                }
            }

            // If running in tray with MainWindowHandle == 0, stop cleanly and wait for exit
            // so launching does not trigger the single-instance "already running" popup.
            if (IsAnyProcessRunning(nanoProcs))
            {
                StopProcesses(nanoProcs);
                for (int w = 0; w < 25; w++)
                {
                    if (!IsAnyProcessRunning(nanoProcs)) break;
                    System.Threading.Thread.Sleep(200);
                }
            }

            return StartNanoleafDesktopApp();
        }

        private static string FindNanoleafDesktopExe()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates = new string[]
            {
                Path.Combine(localApp, "Programs", "Nanoleaf Desktop", "Nanoleaf Desktop.exe"),
                @"C:\Program Files\Nanoleaf Desktop\Nanoleaf Desktop.exe",
                Path.Combine(localApp, "Programs", "nanoleaf-desktop-app", "Nanoleaf Desktop App.exe"),
                @"C:\Program Files\Nanoleaf Desktop App\Nanoleaf Desktop App.exe"
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!string.IsNullOrEmpty(candidates[i]) && File.Exists(candidates[i]))
                {
                    return candidates[i];
                }
            }
            return "";
        }

        private static string StartNanoleafDesktopApp()
        {
            string exePath = FindNanoleafDesktopExe();
            if (!string.IsNullOrEmpty(exePath))
            {
                return StartExecutable(exePath, "Nanoleaf Desktop (Pegboard)");
            }
            LaunchShellTarget(@"shell:AppsFolder\electron.app.Nanoleaf Desktop");
            return "Launching Nanoleaf Desktop (Pegboard)...";
        }

        public static void ApplySimAppsForProfile(string profileName, AppConfig config)
        {
            bool isGalactic = string.Equals(profileName, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase);
            if (isGalactic)
            {
                // In Galactic Racer mode, auto-start Fanatec Virtual Xbox 360 + Bass Shaker bridge
                if (!ArcadeWheelBridge.IsRunning)
                {
                    string brMsg;
                    ArcadeWheelBridge.Start(config, out brMsg);
                }
            }
            else
            {
                // In Main or F1 mode, stop Arcade Wheel Bridge if it was running
                if (ArcadeWheelBridge.IsRunning)
                {
                    ArcadeWheelBridge.Stop();
                }
            }

            if (config == null || !config.AutoManageSimApps)
            {
                return;
            }

            bool isF1 = string.Equals(profileName, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase);
            if (isF1)
            {
                if (!string.IsNullOrEmpty(config.SimHubPath) && File.Exists(config.SimHubPath) &&
                    !IsAnyProcessRunning(new string[] { "SimHubWPF", "SimHub" }))
                {
                    StartExecutable(config.SimHubPath, "SimHub");
                }
                if (!string.IsNullOrEmpty(config.FanatecPath) && File.Exists(config.FanatecPath) &&
                    !IsAnyProcessRunning(new string[] { "FanaLab", "Fanatec", "FanatecControlPanel" }))
                {
                    StartExecutable(config.FanatecPath, "Fanatec/FanaLab");
                }
                if (!string.IsNullOrEmpty(config.CrewChiefPath) && File.Exists(config.CrewChiefPath) &&
                    !IsAnyProcessRunning(new string[] { "CrewChiefV4" }))
                {
                    StartExecutable(config.CrewChiefPath, "CrewChief");
                }
            }
            else
            {
                StopProcesses(new string[] { "SimHubWPF", "CrewChiefV4", "FanaLab", "Fanatec" });
            }
        }

        public static string StartExecutable(string path, string label)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return string.Format("{0} path not configured/found.", label);
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = path;
                psi.WorkingDirectory = Path.GetDirectoryName(path);
                psi.UseShellExecute = true;
                Process.Start(psi);
                return string.Format("Started {0}.", label);
            }
            catch (Exception ex)
            {
                return string.Format("Failed to start {0}: {1}", label, ex.Message);
            }
        }

        public static void StopProcesses(string[] names)
        {
            if (names == null)
            {
                return;
            }
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    if (string.Equals(names[i], "StreamDeck_MainMode", StringComparison.OrdinalIgnoreCase))
                    {
                        IntPtr hwnd = FindWindow(null, "StreamDeck Main Gaming Mode");
                        if (hwnd != IntPtr.Zero)
                        {
                            PostMessage(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        }
                    }
                    else if (string.Equals(names[i], "StreamDeck_F1Mode", StringComparison.OrdinalIgnoreCase))
                    {
                        IntPtr hwnd = FindWindow(null, "StreamDeck F1 Rig Mode");
                        if (hwnd != IntPtr.Zero)
                        {
                            PostMessage(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        }
                    }

                    Process[] procs = Process.GetProcessesByName(names[i]);
                    for (int j = 0; j < procs.Length; j++)
                    {
                        try
                        {
                            bool closed = procs[j].CloseMainWindow();
                            if (!closed)
                            {
                                try
                                {
                                    foreach (ProcessThread pt in procs[j].Threads)
                                    {
                                        PostThreadMessage((uint)pt.Id, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                                    }
                                }
                                catch
                                {
                                }
                            }
                            procs[j].WaitForExit(1500);
                        }
                        catch
                        {
                        }
                    }
                }
                catch
                {
                }
            }
        }

        public static void EnforceStage360CursorGuard(AppConfig config)
        {
            if (config == null || !config.LockCursorOffStage360)
            {
                return;
            }
            if (!string.Equals(config.ActiveProfile, ConfigManager.ProfileMain, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                Screen primary = Screen.PrimaryScreen;
                if (primary == null)
                {
                    return;
                }
                // Only guard when primary screen is the 34" ultrawide (3440x1440) and secondary Stage 360 sits above/right
                if (primary.Bounds.Width != 3440 || primary.Bounds.Height != 1440)
                {
                    return;
                }

                Screen[] screens = Screen.AllScreens;
                if (screens.Length < 2)
                {
                    return;
                }

                Point pos = Cursor.Position;
                if (pos.X >= primary.Bounds.Right || pos.Y < primary.Bounds.Top)
                {
                    int clampedX = Math.Min(Math.Max(pos.X, primary.Bounds.Left), primary.Bounds.Right - 2);
                    int clampedY = Math.Min(Math.Max(pos.Y, primary.Bounds.Top), primary.Bounds.Bottom - 2);
                    Cursor.Position = new Point(clampedX, clampedY);
                }
            }
            catch
            {
            }
        }

        public static void LaunchShellTarget(string target)
        {
            if (string.IsNullOrEmpty(target))
            {
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = target;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch
            {
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue(RunValueName);
                        if (val != null && !string.IsNullOrEmpty(val.ToString()))
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        public static bool SetStartupEnabled(bool enable, bool startMinimizedToTray, out string message)
        {
            message = "";
            string exePath = Application.ExecutablePath;
            string runCmd = startMinimizedToTray ? ("\"" + exePath + "\" --tray") : ("\"" + exePath + "\"");

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key != null)
                    {
                        if (enable)
                        {
                            key.SetValue(RunValueName, runCmd);
                            message = startMinimizedToTray
                                ? "Enabled Windows Startup (Tray mode, Registry Run key)."
                                : "Enabled Windows Startup (Visible HUD, Registry Run key).";
                        }
                        else
                        {
                            key.DeleteValue(RunValueName, false);
                            message = "Removed from Windows Startup.";
                        }
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                message = "Could not update Windows Startup: " + ex.Message;
                return false;
            }

            message = "Could not open HKCU Run registry key.";
            return false;
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static IflagControllerStatus GetIflagControllerStatus(out int totalFound, out int totalDisabled)
        {
            totalFound = 0;
            totalDisabled = 0;
            string[] hardwareIds = new string[] { "VID_9999&PID_05C9&MI_02", "VID_9999&PID_05CA&MI_02" };

            try
            {
                foreach (string hid in hardwareIds)
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\" + hid, false))
                    {
                        if (key != null)
                        {
                            foreach (string subName in key.GetSubKeyNames())
                            {
                                using (RegistryKey sub = key.OpenSubKey(subName, false))
                                {
                                    if (sub != null)
                                    {
                                        totalFound++;
                                        object cf = sub.GetValue("ConfigFlags");
                                        if (cf != null)
                                        {
                                            try
                                            {
                                                int val = Convert.ToInt32(cf);
                                                if ((val & 1) != 0) // CONFIGFLAG_DISABLED
                                                {
                                                    totalDisabled++;
                                                }
                                            }
                                            catch { }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            if (totalFound == 0) return IflagControllerStatus.NotDetected;
            if (totalDisabled >= totalFound) return IflagControllerStatus.Fixed;
            return IflagControllerStatus.NeedsFix;
        }

        public static bool SetIflagControllersDisabled(bool disable, out string message)
        {
            message = "";
            try
            {
                string verb = disable ? "Disable-PnpDevice" : "Enable-PnpDevice";
                string pnpAction = disable ? "/disable-device" : "/enable-device";
                string psScript = string.Format(
                    "Get-PnpDevice | Where-Object {{ $_.InstanceId -like '*VID_9999*MI_02*' }} | {0} -Confirm:$false; " +
                    "pnputil {1} /deviceid 'USB\\VID_9999&PID_05C9&MI_02'; " +
                    "pnputil {1} /deviceid 'USB\\VID_9999&PID_05CA&MI_02'",
                    verb, pnpAction);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + psScript + "\"";
                psi.CreateNoWindow = true;
                psi.UseShellExecute = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;

                if (!IsAdministrator())
                {
                    psi.Verb = "runas";
                }

                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        p.WaitForExit(10000);
                    }
                }

                int found, disabled;
                IflagControllerStatus st = GetIflagControllerStatus(out found, out disabled);
                if (disable)
                {
                    if (st == IflagControllerStatus.Fixed)
                    {
                        message = "iFlag controllers disabled (SimHub LEDs active).";
                        return true;
                    }
                    else
                    {
                        message = string.Format("iFlag fix applied ({0}/{1} disabled).", disabled, found);
                        return true;
                    }
                }
                else
                {
                    message = "iFlag controllers re-enabled.";
                    return true;
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                message = "Action cancelled (requires Administrator permission).";
                return false;
            }
            catch (Exception ex)
            {
                message = "iFlag fix error: " + ex.Message;
                return false;
            }
        }

        private delegate bool RescueEnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(RescueEnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT_WIN lpRect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT_WIN
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public static int RescueWindowsOffGhostDisplay(out List<string> rescuedTitles)
        {
            rescuedTitles = new List<string>();
            List<string> titles = rescuedTitles;
            int count = 0;

            // Identify ghost screen bounds (e.g. Stage 360 audio HDMI display 1280x720)
            // In 2-screen setups, the second screen is the user's Dell HUD monitor, not a ghost screen!
            if (Screen.AllScreens.Length <= 2)
            {
                return 0;
            }

            Rectangle ghostBounds = Rectangle.Empty;
            foreach (Screen s in Screen.AllScreens)
            {
                if (!s.Primary && (s.Bounds.Height <= 800 || s.Bounds.Y <= -1200))
                {
                    ghostBounds = s.Bounds;
                    break;
                }
            }

            if (ghostBounds.IsEmpty)
            {
                foreach (Screen s in Screen.AllScreens)
                {
                    if (!s.Primary && s.Bounds.Y < 0 && s.Bounds.Height < 1000)
                    {
                        ghostBounds = s.Bounds;
                        break;
                    }
                }
            }

            if (ghostBounds.IsEmpty)
            {
                return 0;
            }

            Rectangle primaryWa = Screen.PrimaryScreen.WorkingArea;
            int offset = 0;

            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                try
                {
                    if (!IsWindowVisible(hWnd)) return true;

                    RECT_WIN r;
                    if (!GetWindowRect(hWnd, out r)) return true;
                    int winW = r.Right - r.Left;
                    int winH = r.Bottom - r.Top;
                    if (winW < 50 || winH < 50) return true;

                    Rectangle winRect = new Rectangle(r.Left, r.Top, winW, winH);
                    if (ghostBounds.IntersectsWith(winRect) || r.Left >= ghostBounds.Left - 50 || (r.Top <= -500 && r.Left >= 1000))
                    {
                        System.Text.StringBuilder sb = new System.Text.StringBuilder(256);
                        GetWindowText(hWnd, sb, 256);
                        string t = sb.ToString();

                        if (string.IsNullOrEmpty(t) || t == "Program Manager" || t == "Windows Input Experience" || t == "Setup")
                        {
                            return true;
                        }

                        int targetX = primaryWa.Left + 80 + (offset % 400);
                        int targetY = primaryWa.Top + 80 + (offset % 250);
                        offset += 40;

                        SetWindowPos(hWnd, IntPtr.Zero, targetX, targetY, 0, 0, 0x0001 /* SWP_NOSIZE */ | 0x0004 /* SWP_NOZORDER */ | 0x0040 /* SWP_SHOWWINDOW */);
                        titles.Add(t);
                        count++;
                    }
                }
                catch { }

                return true;
            }, IntPtr.Zero);

            return count;
        }
    }
}
