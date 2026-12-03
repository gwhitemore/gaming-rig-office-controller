using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace GamingRigController
{
    public static class TabletManager
    {
        private static string _cachedAdbPath = null;
        private static string _cachedDeviceId = null;
        private static bool _initialized = false;
        private static AppConfig _config = null;
        private static Action<string> _onLog = null;
        private static readonly object _syncLock = new object();

        public static void Initialize(AppConfig config, Action<string> logAction = null)
        {
            if (_initialized) return;
            _initialized = true;
            _config = config;
            _onLog = logAction;

            try
            {
                SystemEvents.PowerModeChanged += OnPowerModeChanged;
                SystemEvents.SessionEnding += OnSessionEnding;
            }
            catch (Exception ex)
            {
                Log("TabletManager hook error: " + ex.Message);
            }

            // Start background retry loop to catch tablet after cold reboot
            StartStartupWakeSequence();
        }

        public static void Shutdown()
        {
            try
            {
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                SystemEvents.SessionEnding -= OnSessionEnding;
            }
            catch
            {
            }
        }

        private static void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                Log("System resumed from sleep. Waking tablet...");
                WakeTablet();
            }
            else if (e.Mode == PowerModes.Suspend)
            {
                Log("System entering sleep/suspend. Putting tablet screen to sleep...");
                SleepTabletSync(2000);
                TurnOffPeripheralsOnSleep();
            }
        }

        private static void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            Log("Windows session ending (shutdown / logoff). Shutting down tablet screen & rig...");
            SleepTabletSync(2500);
            TurnOffPeripheralsOnSleep();
        }

        private static void StartStartupWakeSequence()
        {
            Thread t = new Thread(delegate()
            {
                try
                {
                    Log("TabletManager: Beginning startup auto-wake sequence...");
                    // Initial delay to let Windows drivers, USB hubs, and services settle
                    Thread.Sleep(3000);

                    string adb = ResolveAdbPath();
                    if (string.IsNullOrEmpty(adb))
                    {
                        Log("TabletManager: ADB executable not found. Auto-wake skipped.");
                        return;
                    }

                    EnsureAdbServerRunning(adb);

                    // Retry loop: Poll for tablet up to 35 seconds (14 attempts x 2.5s) to handle slow USB enumeration
                    bool detectedAndWoken = false;
                    for (int attempt = 1; attempt <= 14; attempt++)
                    {
                        string deviceId = GetConnectedDeviceId(adb, true);
                        if (!string.IsNullOrEmpty(deviceId))
                        {
                            Log(string.Format("Tablet detected ({0}) on attempt {1}. Dispatching wake command...", deviceId, attempt));
                            WakeTabletSync(adb, deviceId, 4000);
                            detectedAndWoken = true;
                            break;
                        }
                        Thread.Sleep(2500);
                    }

                    if (!detectedAndWoken)
                    {
                        Log("TabletManager: No tablet detected during startup polling.");
                    }
                }
                catch (Exception ex)
                {
                    Log("TabletManager startup sequence error: " + ex.Message);
                }
            });
            t.IsBackground = true;
            t.Name = "TabletStartupWakeWorker";
            t.Start();
        }

        public static void WakeTablet()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string adb = ResolveAdbPath();
                    if (string.IsNullOrEmpty(adb))
                    {
                        Log("ADB not found on system. Cannot wake tablet via ADB.");
                        return;
                    }

                    EnsureAdbServerRunning(adb);
                    string deviceId = GetConnectedDeviceId(adb, false);
                    WakeTabletSync(adb, deviceId, 4000);
                    Log("Tablet wake command dispatched.");
                }
                catch (Exception ex)
                {
                    Log("WakeTablet error: " + ex.Message);
                }
            });
        }

        public static void SleepTablet()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    SleepTabletSync(3000);
                    Log("Tablet screen sleep command dispatched.");
                }
                catch (Exception ex)
                {
                    Log("SleepTablet error: " + ex.Message);
                }
            });
        }

        public static void ToggleTabletScreen()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string adb = ResolveAdbPath();
                    if (string.IsNullOrEmpty(adb))
                    {
                        Log("ADB not found on system. Cannot toggle tablet screen.");
                        return;
                    }

                    EnsureAdbServerRunning(adb);
                    string deviceId = GetConnectedDeviceId(adb, false);
                    string target = !string.IsNullOrEmpty(deviceId) ? ("-s " + deviceId + " ") : "";

                    string powerDump = RunProcessWithOutput(adb, target + "shell dumpsys power", 4000);
                    bool isAwake = powerDump != null && powerDump.IndexOf("mWakefulness=Awake", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (isAwake)
                    {
                        Log("Tablet is awake. Putting screen to sleep...");
                        SleepTabletSync(3000);
                    }
                    else
                    {
                        Log("Tablet is asleep. Waking screen...");
                        WakeTabletSync(adb, deviceId, 4000);
                    }
                }
                catch (Exception ex)
                {
                    Log("ToggleTabletScreen error: " + ex.Message);
                }
            });
        }

        public static void WakeTabletSync(string adb, string deviceId, int timeoutMs)
        {
            if (string.IsNullOrEmpty(adb)) return;
            string target = !string.IsNullOrEmpty(deviceId) ? ("-s " + deviceId + " ") : "";

            // 1. Bring CockpitController MainActivity to foreground over lockscreen (showWhenLocked + turnScreenOn).
            //    Avoid wm dismiss-keyguard / keyevent 82 so Samsung One UI doesn't pop up the PIN Bouncer over the HUD.
            RunProcess(adb, target + "shell am start -a com.gamingrig.controller.POWER_CONNECTED -n com.gamingrig.controller/.MainActivity", timeoutMs);

            // 2. Send WAKEUP key event (KEYCODE_WAKEUP = 224) to guarantee display power-on
            RunProcess(adb, target + "shell input keyevent KEYCODE_WAKEUP", timeoutMs);
        }

        public static void SleepTabletSync(int timeoutMs = 2500)
        {
            try
            {
                string adb = ResolveAdbPath();
                if (string.IsNullOrEmpty(adb)) return;

                string deviceId = _cachedDeviceId ?? GetConnectedDeviceId(adb, false);
                string target = !string.IsNullOrEmpty(deviceId) ? ("-s " + deviceId + " ") : "";

                // 1. Tell CockpitController MainActivity to enter standby (clears KEEP_SCREEN_ON flag and dims)
                RunProcess(adb, target + "shell am start -a com.gamingrig.controller.POWER_DISCONNECTED -n com.gamingrig.controller/.MainActivity", timeoutMs);

                // 2. Put display to sleep (KEYCODE_SLEEP = 223)
                RunProcess(adb, target + "shell input keyevent KEYCODE_SLEEP", timeoutMs);
            }
            catch (Exception ex)
            {
                Log("SleepTabletSync error: " + ex.Message);
            }
        }

        private static void TurnOffPeripheralsOnSleep()
        {
            try
            {
                if (_config != null && SamsungTvClient.IsConfigured(_config))
                {
                    SamsungTvClient.PowerOffAsync(_config, null);
                }
            }
            catch
            {
            }

            try
            {
                if (_config != null && _config.AutoSwitchNanoleaf && NanoleafClient.IsConfigured(_config))
                {
                    NanoleafClient.SetPowerAsync(_config, false, null);
                }
            }
            catch
            {
            }
        }

        public static string ResolveAdbPath()
        {
            if (!string.IsNullOrEmpty(_cachedAdbPath) && File.Exists(_cachedAdbPath))
            {
                return _cachedAdbPath;
            }

            string[] candidates = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Android\Sdk\platform-tools\adb.exe"),
                @"C:\Program Files\Android\platform-tools\adb.exe",
                @"C:\Program Files (x86)\Android\platform-tools\adb.exe",
                @"C:\platform-tools\adb.exe"
            };

            foreach (string c in candidates)
            {
                if (File.Exists(c))
                {
                    _cachedAdbPath = c;
                    return c;
                }
            }

            try
            {
                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] paths = pathEnv.Split(';');
                foreach (string p in paths)
                {
                    string candidate = Path.Combine(p.Trim(), "adb.exe");
                    if (File.Exists(candidate))
                    {
                        _cachedAdbPath = candidate;
                        return candidate;
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private static void EnsureAdbServerRunning(string adbPath)
        {
            if (string.IsNullOrEmpty(adbPath)) return;
            try
            {
                RunProcess(adbPath, "start-server", 12000);
            }
            catch
            {
            }
        }

        public static string GetConnectedDeviceId(string adbPath, bool forceRefresh = false)
        {
            if (string.IsNullOrEmpty(adbPath)) return null;

            if (!forceRefresh && !string.IsNullOrEmpty(_cachedDeviceId))
            {
                return _cachedDeviceId;
            }

            lock (_syncLock)
            {
                try
                {
                    string output = RunProcessWithOutput(adbPath, "devices", 8000);
                    if (string.IsNullOrEmpty(output)) return _cachedDeviceId;

                    string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string line in lines)
                    {
                        string trimmed = line.Trim();
                        if (trimmed.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase)) continue;
                        if (trimmed.StartsWith("*", StringComparison.OrdinalIgnoreCase)) continue;

                        string[] parts = trimmed.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2 && string.Equals(parts[1], "device", StringComparison.OrdinalIgnoreCase))
                        {
                            _cachedDeviceId = parts[0];
                            return parts[0];
                        }
                    }
                }
                catch
                {
                }

                return _cachedDeviceId;
            }
        }

        private static void RunProcess(string fileName, string args, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = args,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        if (!p.WaitForExit(timeoutMs))
                        {
                            try { p.Kill(); } catch { }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static string RunProcessWithOutput(string fileName, string args, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = args,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                StringBuilder outputSb = new StringBuilder();
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    using (AutoResetEvent outputWaitHandle = new AutoResetEvent(false))
                    using (AutoResetEvent errorWaitHandle = new AutoResetEvent(false))
                    {
                        p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                        {
                            if (e.Data == null) outputWaitHandle.Set();
                            else outputSb.AppendLine(e.Data);
                        };
                        p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                        {
                            if (e.Data == null) errorWaitHandle.Set();
                        };

                        if (!p.Start()) return "";

                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();

                        if (p.WaitForExit(timeoutMs) && outputWaitHandle.WaitOne(timeoutMs) && errorWaitHandle.WaitOne(timeoutMs))
                        {
                            return outputSb.ToString();
                        }
                        else
                        {
                            try { p.Kill(); } catch { }
                            return outputSb.ToString();
                        }
                    }
                }
            }
            catch
            {
            }
            return "";
        }

        private static void Log(string message)
        {
            try
            {
                if (_onLog != null) _onLog(message);
            }
            catch
            {
            }
        }
    }
}
