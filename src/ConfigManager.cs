using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace GamingRigController
{
    public class DeckButtonConfig
    {
        public string Label { get; set; }
        public string ActionType { get; set; }
        public string Command { get; set; }
        public string AccentHex { get; set; }
        public string ImagePath { get; set; }

        public DeckButtonConfig()
        {
            Label = "Macro";
            ActionType = "url";
            Command = "";
            AccentHex = "#00F0FF";
            ImagePath = "";
        }

        public DeckButtonConfig(string label, string actionType, string command, string accentHex)
        {
            Label = label;
            ActionType = actionType;
            Command = command;
            AccentHex = accentHex;
            ImagePath = "";
        }
    }

    public class SavedDisplaySnapshot
    {
        public string ProfileName { get; set; }
        public uint PathCount { get; set; }
        public uint ModeCount { get; set; }
        public string PathsBase64 { get; set; }
        public string ModesBase64 { get; set; }
        public string CapturedUtc { get; set; }

        public SavedDisplaySnapshot()
        {
            ProfileName = "";
            PathsBase64 = "";
            ModesBase64 = "";
            CapturedUtc = "";
        }
    }

    public class AppConfig
    {
        public string ActiveProfile { get; set; }
        public string MainAudioPattern { get; set; }
        public string F1AudioPattern { get; set; }
        public string BassShakerPattern { get; set; }
        public string DefaultMicPattern { get; set; }
        public string WebcamMicPattern { get; set; }
        public Dictionary<string, string> Stage360StereoProperties { get; set; }
        public Dictionary<string, string> Stage360AtmosProperties { get; set; }
        public bool Stage360AtmosActive { get; set; }

        public string SimHubPath { get; set; }
        public string FanatecPath { get; set; }
        public string CrewChiefPath { get; set; }
        public string MainGameLaunchUrl { get; set; }
        public string F1GameLaunchUrl { get; set; }

        public string NanoleafIp { get; set; }
        public int NanoleafPort { get; set; }
        public string NanoleafToken { get; set; }
        public string NanoleafDeskScene { get; set; }
        public string NanoleafF1Scene { get; set; }
        public bool AutoSwitchNanoleaf { get; set; }
        public List<string> DiscoveredNanoleafIps { get; set; }
        public string PcRgbColorHex { get; set; }
        public string PcRgbSource { get; set; }
        public string OpenRgbPath { get; set; }
        public string OpenRgbHost { get; set; }
        public int OpenRgbPort { get; set; }
        public bool AutoLaunchOpenRgb { get; set; }
        public bool NanoleafMasterSyncEnabled { get; set; }
        public bool NanoleafSyncTurnOffWhenOff { get; set; }
        public double NanoleafSyncSpeed { get; set; }
        public bool NanoleafSyncTintUi { get; set; }

        public string SamsungTvIp { get; set; }
        public int SamsungTvPort { get; set; }
        public string SamsungTvToken { get; set; }
        public string SamsungTvName { get; set; }
        public string SamsungTvDefaultSource { get; set; }
        public List<string> DiscoveredSamsungTvIps { get; set; }
        public string SamsungTvMac { get; set; }
        public string SmartThingsToken { get; set; }
        public string SmartThingsDeviceId { get; set; }

        public bool ArcadeBridgeAutoStart { get; set; }
        public double ArcadeSteeringSensitivity { get; set; }
        public int ArcadeAntiDeadzonePercent { get; set; }
        public int ArcadeShakerGainPercent { get; set; }
        public bool ArcadeShakerThrottleHum { get; set; }
        public bool ArcadeInvertPedals { get; set; }
        public string ActiveWheelProfile { get; set; }
        public Dictionary<string, string> ArcadeButtonMap_Formula { get; set; }
        public Dictionary<string, int> ArcadeLocationMap_Formula { get; set; }
        public Dictionary<string, string> ArcadeButtonMap_GT3 { get; set; }
        public Dictionary<string, int> ArcadeLocationMap_GT3 { get; set; }
        public Dictionary<string, string> ArcadeButtonMap { get; set; }
        public Dictionary<string, int> ArcadeLocationMap { get; set; }

        public const string WHEEL_FORMULA_V25 = "Formula V2.5";
        public const string WHEEL_CSL_GT3 = "CSL GT3";

        public string GetActiveWheelProfile()
        {
            if (string.Equals(ActiveWheelProfile, WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase))
            {
                return WHEEL_CSL_GT3;
            }
            return WHEEL_FORMULA_V25;
        }

        public void SetActiveWheelProfile(string profile)
        {
            SyncCurrentMapsToProfile();
            if (string.Equals(profile, WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase))
            {
                ActiveWheelProfile = WHEEL_CSL_GT3;
            }
            else
            {
                ActiveWheelProfile = WHEEL_FORMULA_V25;
            }
            LoadMapsFromActiveProfile();
        }

        public void SyncCurrentMapsToProfile()
        {
            if (string.Equals(GetActiveWheelProfile(), WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase))
            {
                ArcadeButtonMap_GT3 = new Dictionary<string, string>(ArcadeButtonMap ?? new Dictionary<string, string>());
                ArcadeLocationMap_GT3 = new Dictionary<string, int>(ArcadeLocationMap ?? new Dictionary<string, int>());
            }
            else
            {
                ArcadeButtonMap_Formula = new Dictionary<string, string>(ArcadeButtonMap ?? new Dictionary<string, string>());
                ArcadeLocationMap_Formula = new Dictionary<string, int>(ArcadeLocationMap ?? new Dictionary<string, int>());
            }
        }

        public void LoadMapsFromActiveProfile()
        {
            if (string.Equals(GetActiveWheelProfile(), WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase))
            {
                if (ArcadeButtonMap_GT3 == null || ArcadeButtonMap_GT3.Count == 0)
                {
                    ArcadeButtonMap_GT3 = GetDefaultGt3ButtonMap();
                }
                if (ArcadeLocationMap_GT3 == null || ArcadeLocationMap_GT3.Count == 0)
                {
                    ArcadeLocationMap_GT3 = GetDefaultGt3LocationMap();
                }
                ArcadeButtonMap = new Dictionary<string, string>(ArcadeButtonMap_GT3);
                ArcadeLocationMap = new Dictionary<string, int>(ArcadeLocationMap_GT3);
            }
            else
            {
                if (ArcadeButtonMap_Formula == null || ArcadeButtonMap_Formula.Count == 0)
                {
                    ArcadeButtonMap_Formula = GetDefaultFormulaButtonMap();
                }
                if (ArcadeLocationMap_Formula == null || ArcadeLocationMap_Formula.Count == 0)
                {
                    ArcadeLocationMap_Formula = GetDefaultFormulaLocationMap();
                }
                ArcadeButtonMap = new Dictionary<string, string>(ArcadeButtonMap_Formula);
                ArcadeLocationMap = new Dictionary<string, int>(ArcadeLocationMap_Formula);
            }
        }

        public static Dictionary<string, string> GetDefaultGt3ButtonMap()
        {
            return new Dictionary<string, string>
            {
                { "1", "X" },
                { "2", "A" },
                { "3", "B" },
                { "4", "Y" },
                { "5", "RS" },
                { "6", "DpadUp" },
                { "7", "DpadDown" },
                { "8", "RB" },
                { "9", "Back" },
                { "10", "LB" },
                { "11", "Start" },
                { "12", "LS" }
            };
        }

        public static Dictionary<string, int> GetDefaultGt3LocationMap()
        {
            return new Dictionary<string, int>
            {
                { "BTN N (VIEW)", 9 },
                { "TOGGLE L (UP)", 7 },
                { "TOGGLE L (DN)", 12 },
                { "BTN Y", 4 },
                { "BTN X", 1 },
                { "FUNKYSWITCH (LS)", 5 },
                { "SHIFTER L", 10 },
                { "BTN P (MENU)", 11 },
                { "TOGGLE R (UP)", 6 },
                { "TOGGLE R (DN)", 6 },
                { "BTN B", 3 },
                { "BTN A", 2 },
                { "SHIFTER R", 8 },
                { "XBOX GUIDE", 25 }
            };
        }

        public static Dictionary<string, string> GetDefaultFormulaButtonMap()
        {
            return new Dictionary<string, string>
            {
                { "1", "A" },
                { "2", "B" },
                { "3", "X" },
                { "4", "Y" },
                { "5", "RB" },
                { "6", "LB" },
                { "7", "Back" },
                { "8", "Start" },
                { "9", "LS" },
                { "10", "RS" },
                { "25", "LS" },
                { "26", "RS" }
            };
        }

        public static Dictionary<string, int> GetDefaultFormulaLocationMap()
        {
            return new Dictionary<string, int>
            {
                { "TOP-R INNER", 1 },
                { "TOP-R MID", 4 },
                { "TOP-R OUTER", 3 },
                { "TOP-L INNER", 7 },
                { "TOP-L MID", 12 },
                { "TOP-L OUTER", 8 },
                { "MID-L (VIEW)", 11 },
                { "LOWER-L BTN", 9 },
                { "LOWER-R BTN", 10 },
                { "MID-R (MENU)", 2 },
                { "JOYSTICK (LS)", 26 },
                { "FUNKYSWITCH (RS)", 25 }
            };
        }

        public int WindowX { get; set; }
        public int WindowY { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool StartWithWindows { get; set; }
        public bool StartMinimizedToTray { get; set; }
        public bool LockCursorOffStage360 { get; set; }
        public bool AutoManageSimApps { get; set; }
        public bool SyncPhysicalStreamDeck { get; set; }
        public int WebhookPort { get; set; }

        public Dictionary<string, SavedDisplaySnapshot> SavedMonitorSnapshots { get; set; }
        public List<DeckButtonConfig> MainDeckButtons { get; set; }
        public List<DeckButtonConfig> F1DeckButtons { get; set; }

        public AppConfig()
        {
            ActiveProfile = "Main Screen ONLY";
            MainAudioPattern = "Stage 360";
            F1AudioPattern = "SPDIF|S/PDIF|Optical|Sound Blaster";
            BassShakerPattern = "USB2.0|USB 2.0|USB Audio";
            DefaultMicPattern = "TONOR|TC30|TC-30";
            WebcamMicPattern = "UGREEN|Camera";
            Stage360StereoProperties = new Dictionary<string, string>();
            Stage360AtmosProperties = new Dictionary<string, string>();
            Stage360AtmosActive = false;

            SimHubPath = "";
            FanatecPath = "";
            CrewChiefPath = "";
            MainGameLaunchUrl = "steam://rungameid/1085660";
            F1GameLaunchUrl = "steam://rungameid/3059520";

            NanoleafIp = "";
            NanoleafPort = 16021;
            NanoleafToken = "";
            NanoleafDeskScene = "";
            NanoleafF1Scene = "";
            AutoSwitchNanoleaf = true;
            DiscoveredNanoleafIps = new List<string>();
            PcRgbColorHex = "";
            PcRgbSource = "";
            OpenRgbPath = "";
            OpenRgbHost = "127.0.0.1";
            OpenRgbPort = 6742;
            AutoLaunchOpenRgb = true;
            NanoleafMasterSyncEnabled = false;
            NanoleafSyncTurnOffWhenOff = true;
            NanoleafSyncSpeed = 1.0;
            NanoleafSyncTintUi = true;

            SamsungTvIp = "";
            SamsungTvPort = 8002;
            SamsungTvToken = "";
            SamsungTvName = "";
            SamsungTvDefaultSource = "Cycle HDMI (Sky / FireTV / ARC)";
            DiscoveredSamsungTvIps = new List<string>();
            SamsungTvMac = "";
            SmartThingsToken = "";
            SmartThingsDeviceId = "";

            ArcadeBridgeAutoStart = true;
            ArcadeSteeringSensitivity = 2.4;
            ArcadeAntiDeadzonePercent = 8;
            ArcadeShakerGainPercent = 85;
            ArcadeShakerThrottleHum = true;
            ArcadeInvertPedals = true;
            ActiveWheelProfile = WHEEL_FORMULA_V25;
            ArcadeButtonMap_Formula = new Dictionary<string, string>();
            ArcadeLocationMap_Formula = new Dictionary<string, int>();
            ArcadeButtonMap_GT3 = new Dictionary<string, string>();
            ArcadeLocationMap_GT3 = new Dictionary<string, int>();
            ArcadeButtonMap = new Dictionary<string, string>();
            ArcadeLocationMap = new Dictionary<string, int>();

            WindowX = -1;
            WindowY = -1;
            AlwaysOnTop = true;
            StartWithWindows = true;
            StartMinimizedToTray = false;
            LockCursorOffStage360 = true;
            AutoManageSimApps = true;
            SyncPhysicalStreamDeck = true;
            WebhookPort = 17500;

            SavedMonitorSnapshots = new Dictionary<string, SavedDisplaySnapshot>();
            MainDeckButtons = new List<DeckButtonConfig>();
            F1DeckButtons = new List<DeckButtonConfig>();
        }
    }

    public static class ConfigManager
    {
        public const string ProfileMain = "Main Screen ONLY";
        public const string ProfileF1 = "NEW F1 26";
        public const string ProfileGalactic = "Galactic Racer";

        public static string GetConfigPath()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(exeDir, "config.json");
        }

        public static AppConfig Load()
        {
            string path = GetConfigPath();
            AppConfig cfg = null;

            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = int.MaxValue;
                    cfg = ser.Deserialize<AppConfig>(json);
                }
                catch
                {
                    cfg = null;
                }
            }

            if (cfg == null)
            {
                cfg = new AppConfig();
            }

            EnsureDefaults(cfg);
            DiscoverSimAppPaths(cfg);
            return cfg;
        }

        public static void Save(AppConfig cfg)
        {
            if (cfg == null)
            {
                return;
            }

            EnsureDefaults(cfg);
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = int.MaxValue;
                string raw = ser.Serialize(cfg);
                string formatted = FormatJson(raw);
                File.WriteAllText(GetConfigPath(), formatted);
            }
            catch
            {
                // Keep UI resilient even if disk location is read-only
            }
        }

        private static void EnsureDefaults(AppConfig cfg)
        {
            if (string.IsNullOrEmpty(cfg.ActiveProfile))
            {
                cfg.ActiveProfile = ProfileMain;
            }
            if (string.IsNullOrEmpty(cfg.MainAudioPattern))
            {
                cfg.MainAudioPattern = "Stage 360";
            }
            if (string.IsNullOrEmpty(cfg.F1AudioPattern))
            {
                cfg.F1AudioPattern = "SPDIF|S/PDIF|Optical|Sound Blaster";
            }
            if (string.IsNullOrEmpty(cfg.BassShakerPattern) || cfg.BassShakerPattern == "USB 2.0|USB Audio")
            {
                cfg.BassShakerPattern = "USB2.0|USB 2.0|USB Audio";
            }
            if (string.IsNullOrEmpty(cfg.DefaultMicPattern))
            {
                cfg.DefaultMicPattern = "TONOR|TC30|TC-30";
            }
            if (string.IsNullOrEmpty(cfg.WebcamMicPattern))
            {
                cfg.WebcamMicPattern = "UGREEN|Camera";
            }
            if (cfg.Stage360StereoProperties == null)
            {
                cfg.Stage360StereoProperties = new Dictionary<string, string>();
            }
            if (cfg.Stage360AtmosProperties == null)
            {
                cfg.Stage360AtmosProperties = new Dictionary<string, string>();
            }
            if (cfg.NanoleafPort <= 0)
            {
                cfg.NanoleafPort = 16021;
            }
            if (cfg.WebhookPort <= 0)
            {
                cfg.WebhookPort = 17500;
            }
            if (cfg.DiscoveredNanoleafIps == null)
            {
                cfg.DiscoveredNanoleafIps = new List<string>();
            }
            if (cfg.SavedMonitorSnapshots == null)
            {
                cfg.SavedMonitorSnapshots = new Dictionary<string, SavedDisplaySnapshot>();
            }
            if (string.IsNullOrEmpty(cfg.F1GameLaunchUrl) || cfg.F1GameLaunchUrl == "steam://rungameid/2488620")
            {
                cfg.F1GameLaunchUrl = "steam://rungameid/3059520";
            }
            if (cfg.PcRgbColorHex == null)
            {
                cfg.PcRgbColorHex = "";
            }
            if (cfg.PcRgbSource == null)
            {
                cfg.PcRgbSource = "";
            }
            if (string.IsNullOrEmpty(cfg.OpenRgbHost))
            {
                cfg.OpenRgbHost = "127.0.0.1";
            }
            if (cfg.OpenRgbPort <= 0)
            {
                cfg.OpenRgbPort = 6742;
            }
            if (cfg.NanoleafSyncSpeed <= 0.05 || cfg.NanoleafSyncSpeed > 5.0)
            {
                cfg.NanoleafSyncSpeed = 1.0;
            }
            if (string.IsNullOrEmpty(cfg.OpenRgbPath))
            {
                cfg.OpenRgbPath = OpenRgbClient.DiscoverOpenRgbExecutable("");
            }
            if (cfg.SamsungTvIp == null)
            {
                cfg.SamsungTvIp = "";
            }
            if (cfg.SamsungTvPort <= 0)
            {
                cfg.SamsungTvPort = 8002;
            }
            if (cfg.SamsungTvToken == null)
            {
                cfg.SamsungTvToken = "";
            }
            if (cfg.SamsungTvName == null)
            {
                cfg.SamsungTvName = "";
            }
            if (string.IsNullOrEmpty(cfg.SamsungTvDefaultSource) ||
                string.Equals(cfg.SamsungTvDefaultSource, "HDMI ARC (Stage 360)", StringComparison.OrdinalIgnoreCase))
            {
                cfg.SamsungTvDefaultSource = "Cycle HDMI (Sky / FireTV / ARC)";
            }
            if (cfg.DiscoveredSamsungTvIps == null)
            {
                cfg.DiscoveredSamsungTvIps = new List<string>();
            }
            if (cfg.SamsungTvMac == null)
            {
                cfg.SamsungTvMac = "";
            }
            if (cfg.SmartThingsToken == null)
            {
                cfg.SmartThingsToken = "";
            }
            if (cfg.SmartThingsDeviceId == null)
            {
                cfg.SmartThingsDeviceId = "";
            }
            if (cfg.ArcadeSteeringSensitivity <= 0.1 || cfg.ArcadeSteeringSensitivity > 5.0)
            {
                cfg.ArcadeSteeringSensitivity = 2.4;
            }
            if (cfg.ArcadeAntiDeadzonePercent < 0 || cfg.ArcadeAntiDeadzonePercent > 35)
            {
                cfg.ArcadeAntiDeadzonePercent = 8;
            }
            if (cfg.ArcadeShakerGainPercent < 0 || cfg.ArcadeShakerGainPercent > 100)
            {
                cfg.ArcadeShakerGainPercent = 85;
            }
            if (string.IsNullOrEmpty(cfg.ActiveWheelProfile))
            {
                cfg.ActiveWheelProfile = AppConfig.WHEEL_FORMULA_V25;
            }
            if (cfg.ArcadeButtonMap_Formula == null)
            {
                cfg.ArcadeButtonMap_Formula = new Dictionary<string, string>();
            }
            if (cfg.ArcadeLocationMap_Formula == null)
            {
                cfg.ArcadeLocationMap_Formula = new Dictionary<string, int>();
            }
            if (cfg.ArcadeButtonMap_GT3 == null)
            {
                cfg.ArcadeButtonMap_GT3 = new Dictionary<string, string>();
            }
            if (cfg.ArcadeLocationMap_GT3 == null)
            {
                cfg.ArcadeLocationMap_GT3 = new Dictionary<string, int>();
            }

            // Seed Formula maps from existing ArcadeButtonMap if present
            if (cfg.ArcadeButtonMap_Formula.Count == 0 && cfg.ArcadeButtonMap != null && cfg.ArcadeButtonMap.Count > 0)
            {
                foreach (var kvp in cfg.ArcadeButtonMap) cfg.ArcadeButtonMap_Formula[kvp.Key] = kvp.Value;
            }
            else if (cfg.ArcadeButtonMap_Formula.Count == 0)
            {
                cfg.ArcadeButtonMap_Formula = AppConfig.GetDefaultFormulaButtonMap();
            }

            if (cfg.ArcadeLocationMap_Formula.Count == 0 && cfg.ArcadeLocationMap != null && cfg.ArcadeLocationMap.Count > 0)
            {
                foreach (var kvp in cfg.ArcadeLocationMap) cfg.ArcadeLocationMap_Formula[kvp.Key] = kvp.Value;
            }
            else if (cfg.ArcadeLocationMap_Formula.Count == 0)
            {
                cfg.ArcadeLocationMap_Formula = AppConfig.GetDefaultFormulaLocationMap();
            }

            // Seed GT3 maps if empty
            if (cfg.ArcadeButtonMap_GT3.Count == 0)
            {
                cfg.ArcadeButtonMap_GT3 = AppConfig.GetDefaultGt3ButtonMap();
            }
            if (cfg.ArcadeLocationMap_GT3.Count == 0)
            {
                cfg.ArcadeLocationMap_GT3 = AppConfig.GetDefaultGt3LocationMap();
            }

            // Ensure working maps are populated from active profile
            cfg.LoadMapsFromActiveProfile();

            bool migrateMain = cfg.MainDeckButtons == null || cfg.MainDeckButtons.Count == 0 ||
                (ContainsDeckCommand(cfg.MainDeckButtons, "ms-settings:sound") && !ContainsDeckCommand(cfg.MainDeckButtons, "4078430"));
            if (migrateMain)
            {
                cfg.MainDeckButtons = new List<DeckButtonConfig>();
                cfg.MainDeckButtons.Add(new DeckButtonConfig("Destiny 2", "url", string.IsNullOrEmpty(cfg.MainGameLaunchUrl) ? "steam://rungameid/1085660" : cfg.MainGameLaunchUrl, "#00F0FF"));
                cfg.MainDeckButtons.Add(new DeckButtonConfig("F1 25", "url", cfg.F1GameLaunchUrl, "#FF1E00"));
                cfg.MainDeckButtons.Add(new DeckButtonConfig("Galactic Racer", "url", "steam://rungameid/4078430", "#FFE81F"));
                cfg.MainDeckButtons.Add(new DeckButtonConfig("SimHub", "internal", "sim:simhub", "#00E676"));
                cfg.MainDeckButtons.Add(new DeckButtonConfig("Spotify", "url", "spotify:", "#1DB954"));
                cfg.MainDeckButtons.Add(new DeckButtonConfig("YouTube", "url", "https://www.youtube.com", "#FF0000"));
            }

            bool migrateF1 = cfg.F1DeckButtons == null || cfg.F1DeckButtons.Count == 0 ||
                ContainsDeckCommand(cfg.F1DeckButtons, "2488620");
            if (migrateF1)
            {
                cfg.F1DeckButtons = new List<DeckButtonConfig>();
                cfg.F1DeckButtons.Add(new DeckButtonConfig("F1 25", "url", cfg.F1GameLaunchUrl, "#FF1E00"));
                cfg.F1DeckButtons.Add(new DeckButtonConfig("Galactic Racer", "url", "steam://rungameid/4078430", "#FFE81F"));
                cfg.F1DeckButtons.Add(new DeckButtonConfig("SimHub", "internal", "sim:simhub", "#00E676"));
                cfg.F1DeckButtons.Add(new DeckButtonConfig("Fanatec", "internal", "sim:fanatec", "#FF8C00"));
                cfg.F1DeckButtons.Add(new DeckButtonConfig("CrewChief", "internal", "sim:crewchief", "#00F0FF"));
                cfg.F1DeckButtons.Add(new DeckButtonConfig("Spotify", "url", "spotify:", "#1DB954"));
            }
        }

        private static bool ContainsDeckCommand(List<DeckButtonConfig> list, string substring)
        {
            if (list == null || string.IsNullOrEmpty(substring)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                string cmd = list[i] != null ? (list[i].Command ?? "") : "";
                if (cmd.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        public static void DiscoverSimAppPaths(AppConfig cfg)
        {
            if (string.IsNullOrEmpty(cfg.SimHubPath) || !File.Exists(cfg.SimHubPath))
            {
                string[] simHubCandidates = new string[]
                {
                    @"C:\Program Files (x86)\SimHub\SimHubWPF.exe",
                    @"C:\Program Files\SimHub\SimHubWPF.exe"
                };
                for (int i = 0; i < simHubCandidates.Length; i++)
                {
                    if (File.Exists(simHubCandidates[i]))
                    {
                        cfg.SimHubPath = simHubCandidates[i];
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(cfg.FanatecPath) || !File.Exists(cfg.FanatecPath))
            {
                string[] fanatecCandidates = new string[]
                {
                    @"C:\Program Files\Fanatec\FanatecUI\UI\Fanatec.exe",
                    @"C:\Program Files (x86)\Fanatec\FanaLab\Control\FanaLab.exe",
                    @"C:\Program Files\Fanatec\FanaLab\Control\FanaLab.exe",
                    @"C:\Program Files\Fanatec\Fanatec App\Fanatec.exe",
                    @"C:\Program Files (x86)\Fanatec\Fanatec Control Panel\FanatecControlPanel.exe"
                };
                for (int i = 0; i < fanatecCandidates.Length; i++)
                {
                    if (File.Exists(fanatecCandidates[i]))
                    {
                        cfg.FanatecPath = fanatecCandidates[i];
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(cfg.CrewChiefPath) || !File.Exists(cfg.CrewChiefPath))
            {
                string[] crewCandidates = new string[]
                {
                    @"C:\Program Files (x86)\Britton IT Ltd\CrewChiefV4\CrewChiefV4.exe",
                    @"C:\Program Files\Britton IT Ltd\CrewChiefV4\CrewChiefV4.exe"
                };
                for (int i = 0; i < crewCandidates.Length; i++)
                {
                    if (File.Exists(crewCandidates[i]))
                    {
                        cfg.CrewChiefPath = crewCandidates[i];
                        break;
                    }
                }
            }
        }

        private static string FormatJson(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return "{}";
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            bool escaped = false;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];

                if (inQuotes)
                {
                    sb.Append(ch);
                    if (escaped)
                    {
                        escaped = false;
                    }
                    else if (ch == '\\')
                    {
                        escaped = true;
                    }
                    else if (ch == '"')
                    {
                        inQuotes = false;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    inQuotes = true;
                    sb.Append(ch);
                }
                else if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    sb.Append(Environment.NewLine);
                    indent++;
                    sb.Append(' ', indent * 2);
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.Append(Environment.NewLine);
                    indent--;
                    if (indent < 0) indent = 0;
                    sb.Append(' ', indent * 2);
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.Append(Environment.NewLine);
                    sb.Append(' ', indent * 2);
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }

            return sb.ToString();
        }
    }
}
