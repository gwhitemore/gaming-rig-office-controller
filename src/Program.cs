using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace GamingRigController
{
    internal static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }

            bool startTray = false;
            bool exitOnly = false;
            string cliAction = "";

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? "").Trim().ToLowerInvariant();
                    if (a == "--self-test")
                    {
                        RunSelfTest();
                        return;
                    }
                    else if (a == "--tray")
                    {
                        startTray = true;
                    }
                    else if (a == "--exit")
                    {
                        exitOnly = true;
                    }
                    else if (a == "--restart")
                    {
                        startTray = false;
                    }
                    else if (a == "--profile-main")
                    {
                        cliAction = "/profile/main";
                    }
                    else if (a == "--profile-f1")
                    {
                        cliAction = "/profile/f1";
                    }
                    else if (a == "--profile-galactic")
                    {
                        cliAction = "/profile/galactic";
                    }
                    else if (a == "--toggle-profile")
                    {
                        cliAction = "/profile/toggle";
                    }
                    else if (a == "--toggle-audio")
                    {
                        cliAction = "/audio/toggle";
                    }
                    else if (a == "--hud" || a == "--wheel-hud")
                    {
                        cliAction = "/hud/wheel";
                    }
                }
            }

            AppConfig config = ConfigManager.Load();
            ConfigManager.Save(config);

            bool createdNew = false;
            Mutex mutex = null;

            if (exitOnly)
            {
                StreamDeckBridge.TryForwardToRunningInstance(config.WebhookPort, "/exit");
                return;
            }

            if (!string.IsNullOrEmpty(cliAction))
            {
                if (StreamDeckBridge.TryForwardToRunningInstance(config.WebhookPort, cliAction))
                {
                    return;
                }

                if (cliAction == "/hud/wheel")
                {
                    mutex = new Mutex(true, "Global\\GamingRigController_SingleInstance", out createdNew);
                    try
                    {
                        Application.EnableVisualStyles();
                        Application.SetCompatibleTextRenderingDefault(false);
                        Application.Run(new WidgetForm(config, startTray || config.StartMinimizedToTray, true));
                    }
                    finally
                    {
                        if (mutex != null) { try { mutex.Close(); } catch { } }
                    }
                    return;
                }

                // Not running yet: apply headlessly and exit
                ExecuteHeadlessAction(cliAction, config);
                return;
            }

            mutex = new Mutex(true, "Global\\GamingRigController_SingleInstance", out createdNew);
            if (!createdNew)
            {
                try { mutex.Close(); } catch { }
                if (StreamDeckBridge.TryForwardToRunningInstance(config.WebhookPort, "/exit"))
                {
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        Thread.Sleep(250);
                        mutex = new Mutex(true, "Global\\GamingRigController_SingleInstance", out createdNew);
                        if (createdNew)
                        {
                            break;
                        }
                        try { mutex.Close(); } catch { }
                    }
                }
            }

            if (!createdNew)
            {
                StreamDeckBridge.TryForwardToRunningInstance(config.WebhookPort, "/hud/show");
                return;
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new WidgetForm(config, startTray || config.StartMinimizedToTray));
            }
            catch (Exception ex)
            {
                try
                {
                    System.IO.File.WriteAllText("crash.log", ex.ToString());
                }
                catch { }
            }
            finally
            {
                try { mutex.Close(); } catch { }
            }
        }

        private static void ExecuteHeadlessAction(string route, AppConfig config)
        {
            string msg;
            string dev;
            if (route == "/profile/main")
            {
                DisplayManager.ApplyProfile(ConfigManager.ProfileMain, config, out msg);
                AudioManager.SwitchAudioForProfile(ConfigManager.ProfileMain, config, out dev);
                config.ActiveProfile = ConfigManager.ProfileMain;
                ConfigManager.Save(config);
            }
            else if (route == "/profile/f1")
            {
                DisplayManager.ApplyProfile(ConfigManager.ProfileF1, config, out msg);
                AudioManager.SwitchAudioForProfile(ConfigManager.ProfileF1, config, out dev);
                config.ActiveProfile = ConfigManager.ProfileF1;
                ConfigManager.Save(config);
            }
            else if (route == "/profile/galactic")
            {
                DisplayManager.ApplyProfile(ConfigManager.ProfileGalactic, config, out msg);
                AudioManager.SwitchAudioForProfile(ConfigManager.ProfileGalactic, config, out dev);
                config.ActiveProfile = ConfigManager.ProfileGalactic;
                ConfigManager.Save(config);
                HardwareAndProcessManager.ApplySimAppsForProfile(ConfigManager.ProfileGalactic, config);
            }
            else if (route == "/profile/toggle")
            {
                string next = string.Equals(config.ActiveProfile, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase)
                    ? ConfigManager.ProfileMain
                    : ConfigManager.ProfileF1;
                DisplayManager.ApplyProfile(next, config, out msg);
                AudioManager.SwitchAudioForProfile(next, config, out dev);
                config.ActiveProfile = next;
                ConfigManager.Save(config);
            }
            else if (route == "/audio/toggle")
            {
                AudioManager.QuickToggleAudio(config, out dev);
            }
        }

        private static void RunSelfTest()
        {
            try
            {
                if (!Console.IsOutputRedirected)
                {
                    AttachConsole(-1);
                }
            }
            catch
            {
            }

            Console.WriteLine("=== GamingRigController Self-Test ===");

            AppConfig config = ConfigManager.Load();
            ConfigManager.Save(config);
            Console.WriteLine("Config path: " + ConfigManager.GetConfigPath());
            Console.WriteLine("Active profile in config: " + config.ActiveProfile);
            Console.WriteLine("Discovered SimHub: " + (string.IsNullOrEmpty(config.SimHubPath) ? "(not found)" : config.SimHubPath));
            Console.WriteLine("Discovered Fanatec: " + (string.IsNullOrEmpty(config.FanatecPath) ? "(not found)" : config.FanatecPath));
            Console.WriteLine("Discovered CrewChief: " + (string.IsNullOrEmpty(config.CrewChiefPath) ? "(not found)" : config.CrewChiefPath));

            Console.WriteLine("CCD Struct sizes: " + DisplayManager.GetStructSizesReport());
            List<MonitorTargetInfo> monitors = DisplayManager.GetConnectedMonitors();
            Console.WriteLine("Detected monitor targets: " + monitors.Count);
            for (int i = 0; i < monitors.Count; i++)
            {
                MonitorTargetInfo m = monitors[i];
                Console.WriteLine(string.Format(
                    "  [{0}] '{1}' Active={2} Primary={3} Available={4} Res={5}x{6}@{7}Hz Pos=({8},{9})",
                    i, m.FriendlyName, m.IsActive, m.IsPrimary, m.TargetAvailable,
                    m.Width, m.Height, m.RefreshRateHz, m.PosX, m.PosY));
            }
            DisplayManager.SanitizeSavedSnapshots(config);

            string detectedProfile = DisplayManager.DetectCurrentProfile(monitors);
            Console.WriteLine("Detected active profile from monitors: " + detectedProfile);
            if (!config.SavedMonitorSnapshots.ContainsKey(detectedProfile) &&
                DisplayManager.IsCleanProfileState(detectedProfile, monitors))
            {
                string snapMsg;
                DisplayManager.CaptureCurrentLayoutSnapshot(detectedProfile, config, out snapMsg);
                Console.WriteLine("Snapshot capture: " + snapMsg);
            }
            else if (config.SavedMonitorSnapshots.ContainsKey(detectedProfile))
            {
                Console.WriteLine("Snapshot present for: " + detectedProfile);
            }
            else
            {
                Console.WriteLine("Skipped auto-capture (mixed monitor layout).");
            }

            List<AudioEndpointInfo> audio = AudioManager.GetPlaybackDevices(config);
            Console.WriteLine("Detected playback endpoints: " + audio.Count);
            for (int i = 0; i < audio.Count; i++)
            {
                AudioEndpointInfo a = audio[i];
                Console.WriteLine(string.Format(
                    "  [{0}] '{1}' Default={2} BassShakerProtected={3}",
                    i, a.FriendlyName, a.IsDefault, a.IsBassShaker));
            }

            string stageFmt;
            bool stageAtmos;
            bool stageFound = AudioManager.InspectStage360Format(config, out stageFmt, out stageAtmos);
            ConfigManager.Save(config);
            Console.WriteLine(string.Format(
                "Stage 360 Format: Found={0} Summary='{1}' AtmosOrMultiCh={2} StereoProps={3} AtmosProps={4}",
                stageFound,
                stageFmt,
                stageAtmos,
                config.Stage360StereoProperties != null ? config.Stage360StereoProperties.Count : 0,
                config.Stage360AtmosProperties != null ? config.Stage360AtmosProperties.Count : 0));

            List<AudioEndpointInfo> mics = AudioManager.GetRecordingDevices();
            Console.WriteLine("Detected recording endpoints (mics): " + mics.Count);
            for (int i = 0; i < mics.Count; i++)
            {
                AudioEndpointInfo m = mics[i];
                Console.WriteLine(string.Format(
                    "  [{0}] '{1}' Default={2} Muted={3}",
                    i, m.FriendlyName, m.IsDefault, m.IsMuted));
            }

            HardwareStatus hw = HardwareAndProcessManager.ScanStatus(config, audio);
            Console.WriteLine("Hardware: Fanatec=" + hw.FanatecConnected + " (" + hw.FanatecDetail + ")");
            Console.WriteLine("Hardware: BassShaker=" + hw.BassShakerConnected + " (" + hw.BassShakerDetail + ")");
            Console.WriteLine("Hardware: SoundBlasterSPDIF=" + hw.SoundBlasterSpdifConnected + " (" + hw.SoundBlasterDetail + ")");
            Console.WriteLine("Hardware: Stage360Audio=" + hw.Stage360AudioConnected + " (" + hw.Stage360Detail + ")");
            Console.WriteLine("Processes: SimHub=" + hw.SimHubRunning + ", FanatecApp=" + hw.FanatecAppRunning + ", CrewChief=" + hw.CrewChiefRunning);
            Console.WriteLine("Startup Enabled (HKCU Run): " + HardwareAndProcessManager.IsStartupEnabled());
            Console.WriteLine("Nanoleaf Configured: " + NanoleafClient.IsConfigured(config));
            Console.WriteLine("OpenRGB Path: " + (string.IsNullOrEmpty(config.OpenRgbPath) ? "(not found)" : config.OpenRgbPath));
            Console.WriteLine("OpenRGB Server Target: " + config.OpenRgbHost + ":" + config.OpenRgbPort + " (MasterSyncEnabled=" + config.NanoleafMasterSyncEnabled + ")");
            using (OpenRgbClient probeRgb = new OpenRgbClient())
            {
                string rgbErr;
                if (probeRgb.Connect(config.OpenRgbHost, config.OpenRgbPort, out rgbErr))
                {
                    Console.WriteLine("OpenRGB SDK Connected (proto v" + probeRgb.NegotiatedProtocolVersion + "), Devices: " + probeRgb.Devices.Count);
                    for (int i = 0; i < probeRgb.Devices.Count; i++)
                    {
                        OpenRgbDeviceInfo d = probeRgb.Devices[i];
                        Console.WriteLine(string.Format("  OpenRGB[{0}]: {1} ({2}, LEDs={3}, Direct={4}, Skip={5})",
                            d.DeviceIndex, d.Name, d.DeviceType, d.LedCount, d.HasDirectMode, d.SkipSync));
                    }
                }
                else
                {
                    Console.WriteLine("OpenRGB SDK Probe: " + rgbErr);
                }
            }
            Console.WriteLine("ViGEmBus Installed: " + ArcadeWheelBridge.IsViGEmBusInstalled());
            Console.WriteLine("BassShaker WaveOut Index: " + ArcadeWheelBridge.FindBassShakerWaveOutIndex(config));
            Console.WriteLine("SamsungTV Local Configured: " + SamsungTvClient.IsLocalConfigured(config));
            Console.WriteLine("SamsungTV Cloud Configured: " + SamsungTvClient.IsCloudConfigured(config));
            SamsungTvStatus tvSt = SamsungTvClient.GetStatus(config);
            Console.WriteLine(string.Format(
                "SamsungTV Status: IP={0}, Reachable={1}, Name='{2}', Power='{3}', Volume={4}, Msg='{5}'",
                config.SamsungTvIp, tvSt.Reachable, tvSt.TvName, tvSt.PowerState, tvSt.Volume, tvSt.Message));
            System.Collections.Generic.List<PcRgbInfo> rgbList = PcRgbManager.ReadPcRgbProfiles();
            Console.WriteLine("PC RGB Profiles Detected: " + rgbList.Count);
            for (int i = 0; i < rgbList.Count; i++)
            {
                PcRgbInfo rgb = rgbList[i];
                Console.WriteLine("  RGB[" + i + "]: " + rgb.SourceName + " = " + rgb.ColorHex + " (Hue=" + rgb.Hue + ", Sat=" + rgb.Sat + ")");
            }
            if (config.MainDeckButtons != null)
            {
                for (int i = 0; i < config.MainDeckButtons.Count; i++)
                {
                    DeckButtonConfig btn = config.MainDeckButtons[i];
                    Console.WriteLine("  MainDeck[" + i + "]: " + btn.Label + " | " + btn.Command + " | Art=" + PcRgbManager.ResolveGameArtworkPath(btn));
                }
            }
            if (config.F1DeckButtons != null)
            {
                for (int i = 0; i < config.F1DeckButtons.Count; i++)
                {
                    DeckButtonConfig btn = config.F1DeckButtons[i];
                    Console.WriteLine("  F1Deck[" + i + "]: " + btn.Label + " | " + btn.Command + " | Art=" + PcRgbManager.ResolveGameArtworkPath(btn));
                }
            }
            Console.WriteLine("=== Self-Test Complete ===");
        }
    }
}
