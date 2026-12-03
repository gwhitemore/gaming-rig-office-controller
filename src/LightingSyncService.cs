using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace GamingRigController
{
    public class LightingSyncStatusSnapshot
    {
        public bool Enabled { get; set; }
        public bool NanoleafReachable { get; set; }
        public bool NanoleafIsOn { get; set; }
        public int NanoleafBrightness { get; set; }
        public string ActiveThemeName { get; set; }
        public bool OpenRgbConnected { get; set; }
        public int TotalDeviceCount { get; set; }
        public int SyncedDeviceCount { get; set; }
        public List<string> SyncedDeviceNames { get; set; }
        public List<Color> ActivePalette { get; set; }
        public Color CurrentColor { get; set; }
        public string Summary { get; set; }

        public LightingSyncStatusSnapshot()
        {
            ActiveThemeName = "";
            SyncedDeviceNames = new List<string>();
            ActivePalette = new List<Color>();
            CurrentColor = Color.FromArgb(0, 240, 255);
            Summary = "Sync OFF";
        }
    }

    /// <summary>
    /// Background service that treats Nanoleaf as the master lighting source
    /// and drives all OpenRGB-detected PC hardware (motherboard, RAM, fans, GPU,
    /// Razer keyboard, mouse, etc.) with smooth cycling gradients matching the active
    /// Nanoleaf color or scene palette.
    /// </summary>
    public static class LightingSyncService
    {
        private static readonly object _stateLock = new object();

        private static volatile bool _running = false;
        private static AppConfig _config = null;
        private static Action<LightingSyncStatusSnapshot> _onStatusChanged = null;

        private static Thread _pollThread = null;
        private static Thread _renderThread = null;
        private static AutoResetEvent _pollWake = new AutoResetEvent(false);

        private static OpenRgbClient _openRgb = null;

        // Nanoleaf master theme state (guarded by _stateLock)
        private static bool _nanoReachable = false;
        private static bool _nanoIsOn = false;
        private static int _nanoBrightness = 100;
        private static string _activeThemeName = "";
        private static List<Color> _prevPalette = new List<Color> { Color.FromArgb(0, 240, 255) };
        private static List<Color> _targetPalette = new List<Color> { Color.FromArgb(0, 240, 255) };
        private static double _paletteBlend = 1.0;
        private static double _cycleSeconds = 8.0;
        private static double _currentBrightnessScale = 0.0;
        private static Color _currentPrimaryColor = Color.FromArgb(0, 240, 255);
        private static string _statusSummary = "Sync OFF";

        // OpenRGB connection/device state (guarded by _stateLock)
        private static bool _openRgbConnected = false;
        private static int _totalDevices = 0;
        private static int _syncedDevices = 0;
        private static List<string> _syncedDeviceNames = new List<string>();
        private static bool _forceFullPush = true;

        public static bool IsRunning
        {
            get { return _running; }
        }

        public static void Start(AppConfig cfg, Action<LightingSyncStatusSnapshot> onStatusChanged)
        {
            if (cfg == null) return;

            Stop();

            _config = cfg;
            _onStatusChanged = onStatusChanged;
            _running = true;

            lock (_stateLock)
            {
                _statusSummary = "Starting Nanoleaf -> OpenRGB sync...";
                _forceFullPush = true;
            }

            _pollThread = new Thread(NanoleafPollLoop);
            _pollThread.IsBackground = true;
            _pollThread.Name = "NanoleafMasterPollThread";
            _pollThread.Start();

            _renderThread = new Thread(OpenRgbRenderLoop);
            _renderThread.IsBackground = true;
            _renderThread.Name = "OpenRgbGradientRenderThread";
            _renderThread.Start();

            EmitStatus();
        }

        public static void Stop()
        {
            _running = false;
            try { _pollWake.Set(); } catch { }

            if (_pollThread != null)
            {
                try { _pollThread.Join(800); } catch { }
                _pollThread = null;
            }
            if (_renderThread != null)
            {
                try { _renderThread.Join(800); } catch { }
                _renderThread = null;
            }

            if (_openRgb != null)
            {
                try { _openRgb.Dispose(); } catch { }
                _openRgb = null;
            }

            lock (_stateLock)
            {
                _openRgbConnected = false;
                _statusSummary = "Sync OFF";
            }

            EmitStatus();
        }

        public static void TriggerImmediatePoll()
        {
            if (!_running) return;
            try { _pollWake.Set(); } catch { }
        }

        public static void ForceDeviceRescan()
        {
            if (!_running) return;
            OpenRgbClient client = _openRgb;
            if (client != null)
            {
                try { client.Disconnect(); } catch { }
            }
        }

        public static LightingSyncStatusSnapshot GetSnapshot()
        {
            lock (_stateLock)
            {
                LightingSyncStatusSnapshot snap = new LightingSyncStatusSnapshot();
                snap.Enabled = _running;
                snap.NanoleafReachable = _nanoReachable;
                snap.NanoleafIsOn = _nanoIsOn;
                snap.NanoleafBrightness = _nanoBrightness;
                snap.ActiveThemeName = _activeThemeName ?? "";
                snap.OpenRgbConnected = _openRgbConnected;
                snap.TotalDeviceCount = _totalDevices;
                snap.SyncedDeviceCount = _syncedDevices;
                snap.SyncedDeviceNames = new List<string>(_syncedDeviceNames);
                snap.ActivePalette = new List<Color>(_targetPalette);
                snap.CurrentColor = _currentPrimaryColor;
                snap.Summary = _statusSummary ?? "";
                return snap;
            }
        }

        private static void NanoleafPollLoop()
        {
            string cachedEffect = "";
            List<Color> cachedPalette = null;
            string cachedAnimType = "";
            double cachedCycle = 8.0;
            DateTime lastPaletteFetchUtc = DateTime.MinValue;

            while (_running)
            {
                try
                {
                    AppConfig cfg = _config;
                    if (cfg == null || !NanoleafClient.IsConfigured(cfg))
                    {
                        lock (_stateLock)
                        {
                            _nanoReachable = false;
                            _statusSummary = "Nanoleaf not paired";
                        }
                        EmitStatus();
                    }
                    else
                    {
                        NanoleafThemeSnapshot theme = NanoleafClient.GetLiveThemeSnapshot(
                            cfg,
                            ref cachedEffect,
                            ref cachedPalette,
                            ref cachedAnimType,
                            ref cachedCycle,
                            ref lastPaletteFetchUtc);

                        bool changed = false;
                        lock (_stateLock)
                        {
                            if (_nanoReachable != theme.Reachable ||
                                _nanoIsOn != theme.IsOn ||
                                _nanoBrightness != theme.Brightness)
                            {
                                changed = true;
                            }

                            _nanoReachable = theme.Reachable;
                            _nanoIsOn = theme.IsOn;
                            _nanoBrightness = Math.Max(0, Math.Min(100, theme.Brightness));

                            if (theme.Reachable && theme.Palette != null && theme.Palette.Count > 0)
                            {
                                string label = !string.IsNullOrEmpty(theme.SelectedEffect) &&
                                    !string.Equals(theme.SelectedEffect, "*Solid*", StringComparison.OrdinalIgnoreCase)
                                    ? theme.SelectedEffect
                                    : (string.Equals(theme.ColorMode, "ct", StringComparison.OrdinalIgnoreCase) ? "White CT" : "Solid Color");

                                if (!string.Equals(_activeThemeName, label, StringComparison.Ordinal) ||
                                    !ArePalettesEqual(_targetPalette, theme.Palette))
                                {
                                    _prevPalette = new List<Color>(_targetPalette);
                                    _targetPalette = new List<Color>(theme.Palette);
                                    _paletteBlend = 0.0;
                                    _activeThemeName = label;
                                    _cycleSeconds = theme.SuggestedCycleSeconds > 1.5 ? theme.SuggestedCycleSeconds : 8.0;
                                    _forceFullPush = true;
                                    changed = true;
                                }
                            }

                            UpdateSummaryLocked();
                        }

                        if (changed)
                        {
                            EmitStatus();
                        }
                    }
                }
                catch
                {
                }

                // Wait 1250ms or wake immediately on user scene/power change
                _pollWake.WaitOne(1250);
            }
        }

        private static void OpenRgbRenderLoop()
        {
            _openRgb = new OpenRgbClient();
            DateTime lastConnectAttemptUtc = DateTime.MinValue;
            DateTime lastLaunchAttemptUtc = DateTime.MinValue;
            DateTime lastUiNotifyUtc = DateTime.MinValue;
            DateTime lastTickUtc = DateTime.UtcNow;

            double phase = 0.0;
            bool staticConverged = false;
            Dictionary<int, Color[]> deviceBuffers = new Dictionary<int, Color[]>();

            while (_running)
            {
                DateTime now = DateTime.UtcNow;
                double dt = (now - lastTickUtc).TotalSeconds;
                if (dt < 0.005) dt = 0.05;
                if (dt > 0.5) dt = 0.05;
                lastTickUtc = now;

                AppConfig cfg = _config;
                if (cfg == null)
                {
                    Thread.Sleep(200);
                    continue;
                }

                // 1. Ensure OpenRGB SDK TCP connection
                if (!_openRgb.IsConnected)
                {
                    if ((now - lastConnectAttemptUtc).TotalSeconds >= 2.5)
                    {
                        lastConnectAttemptUtc = now;
                        string err;
                        if (_openRgb.Connect(cfg.OpenRgbHost, cfg.OpenRgbPort, out err))
                        {
                            _openRgb.EnsureMotherboardArgbZonesSized(120);
                            _openRgb.PrepareDevicesForDirectControl();
                            deviceBuffers.Clear();

                            List<string> names = new List<string>();
                            int total = _openRgb.Devices.Count;
                            int synced = 0;
                            for (int i = 0; i < total; i++)
                            {
                                OpenRgbDeviceInfo d = _openRgb.Devices[i];
                                if (!d.SkipSync && d.LedCount > 0)
                                {
                                    synced++;
                                    names.Add(d.Name);
                                }
                            }

                            lock (_stateLock)
                            {
                                _openRgbConnected = true;
                                _totalDevices = total;
                                _syncedDevices = synced;
                                _syncedDeviceNames = names;
                                _forceFullPush = true;
                                UpdateSummaryLocked();
                            }
                            staticConverged = false;
                            EmitStatus();
                        }
                        else
                        {
                            bool triedLaunch = false;
                            string launchMsg = "";
                            if (cfg.AutoLaunchOpenRgb &&
                                !OpenRgbClient.IsOpenRgbProcessRunning() &&
                                (now - lastLaunchAttemptUtc).TotalSeconds >= 30.0)
                            {
                                lastLaunchAttemptUtc = now;
                                triedLaunch = OpenRgbClient.TryLaunchOpenRgbServer(cfg.OpenRgbPath, cfg.OpenRgbPort, out launchMsg);
                            }

                            lock (_stateLock)
                            {
                                _openRgbConnected = false;
                                _totalDevices = 0;
                                _syncedDevices = 0;
                                _syncedDeviceNames = new List<string>();
                                if (triedLaunch)
                                {
                                    _statusSummary = "Launching OpenRGB SDK server...";
                                }
                                else if (!string.IsNullOrEmpty(launchMsg) && launchMsg.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    _statusSummary = "OpenRGB not found (install OpenRGB)";
                                }
                                else
                                {
                                    _statusSummary = "Waiting for OpenRGB server :" + (cfg.OpenRgbPort > 0 ? cfg.OpenRgbPort : 6742);
                                }
                            }
                            EmitStatus();
                        }
                    }

                    Thread.Sleep(150);
                    continue;
                }

                // 2. Compute smooth gradient frame state
                List<Color> prevPal;
                List<Color> currPal;
                double blend;
                double cycleSec;
                bool nanoReach;
                bool nanoOn;
                int nanoBri;
                bool forcePush;

                lock (_stateLock)
                {
                    nanoReach = _nanoReachable;
                    nanoOn = _nanoIsOn;
                    nanoBri = _nanoBrightness;
                    cycleSec = _cycleSeconds;

                    if (_paletteBlend < 1.0)
                    {
                        _paletteBlend = Math.Min(1.0, _paletteBlend + (dt / 0.85)); // 0.85s smooth crossfade
                    }
                    blend = _paletteBlend;

                    double targetBriScale = (!nanoOn && cfg.NanoleafSyncTurnOffWhenOff)
                        ? 0.0
                        : Math.Max(0.05, Math.Min(1.0, nanoBri / 100.0));

                    double briDiff = targetBriScale - _currentBrightnessScale;
                    if (Math.Abs(briDiff) < 0.008)
                    {
                        _currentBrightnessScale = targetBriScale;
                    }
                    else
                    {
                        _currentBrightnessScale += briDiff * Math.Min(1.0, dt * 6.0);
                    }

                    prevPal = _prevPalette;
                    currPal = _targetPalette;
                    forcePush = _forceFullPush;
                    _forceFullPush = false;
                }

                if (!nanoReach)
                {
                    Thread.Sleep(120);
                    continue;
                }

                double speed = cfg.NanoleafSyncSpeed > 0.1 ? Math.Min(5.0, cfg.NanoleafSyncSpeed) : 1.0;
                double effectiveCycle = Math.Max(2.0, cycleSec / speed);
                phase = (phase + (dt / effectiveCycle)) % 1.0;

                bool isMultiColor = currPal != null && currPal.Count > 1;
                double targetBriCheck = (!nanoOn && cfg.NanoleafSyncTurnOffWhenOff) ? 0.0 : Math.Max(0.05, Math.Min(1.0, nanoBri / 100.0));
                bool isTransitioning = (blend < 0.999) || (Math.Abs(_currentBrightnessScale - targetBriCheck) > 0.008);

                if (forcePush)
                {
                    staticConverged = false;
                }

                // Sample primary UI tint color at current phase
                Color primarySample = SampleBlendedPalette(prevPal, currPal, blend, phase, _currentBrightnessScale);
                lock (_stateLock)
                {
                    _currentPrimaryColor = primarySample;
                }

                // If single static color has finished fading and was already pushed, stay idle to save CPU/USB
                if (!isMultiColor && !isTransitioning && staticConverged)
                {
                    Thread.Sleep(80);
                    continue;
                }

                // 3. Render & push to every OpenRGB device
                bool allOk = true;
                List<OpenRgbDeviceInfo> devs = _openRgb.Devices;
                int deviceSlot = 0;
                for (int i = 0; i < devs.Count; i++)
                {
                    OpenRgbDeviceInfo dev = devs[i];
                    if (dev.SkipSync || dev.LedCount <= 0)
                    {
                        continue;
                    }

                    // Rate-limit non-Direct devices (e.g., SMBus RAM/older controllers) to ~3.3 FPS
                    double minIntervalMs = dev.HasDirectMode ? 42.0 : 280.0;
                    if (!forcePush && (now - dev.LastPushUtc).TotalMilliseconds < minIntervalMs)
                    {
                        deviceSlot++;
                        continue;
                    }

                    Color[] buf;
                    if (!deviceBuffers.TryGetValue(dev.DeviceIndex, out buf) || buf.Length != dev.LedCount)
                    {
                        buf = new Color[dev.LedCount];
                        deviceBuffers[dev.DeviceIndex] = buf;
                    }

                    double devOffset = (deviceSlot * 0.11) % 1.0;
                    RenderDeviceGradient(dev, buf, prevPal, currPal, blend, phase, devOffset, _currentBrightnessScale, isMultiColor);

                    if (_openRgb.UpdateDeviceLeds(dev.DeviceIndex, buf))
                    {
                        dev.LastPushUtc = now;
                    }
                    else
                    {
                        allOk = false;
                        break;
                    }

                    deviceSlot++;
                }

                if (!allOk)
                {
                    lock (_stateLock)
                    {
                        _openRgbConnected = false;
                        _statusSummary = "OpenRGB disconnected - reconnecting...";
                    }
                    EmitStatus();
                    Thread.Sleep(250);
                    continue;
                }

                if (!isMultiColor && !isTransitioning)
                {
                    staticConverged = true;
                }

                // Notify UI periodically (~3x/sec) while animating so the live swatch/tint glides smoothly
                if ((now - lastUiNotifyUtc).TotalMilliseconds >= 350)
                {
                    lastUiNotifyUtc = now;
                    EmitStatus();
                }

                Thread.Sleep(50); // ~20 FPS smooth gradient
            }
        }

        private static void RenderDeviceGradient(
            OpenRgbDeviceInfo dev,
            Color[] leds,
            List<Color> prevPal,
            List<Color> currPal,
            double blend,
            double phase,
            double deviceOffset,
            double briScale,
            bool isMultiColor)
        {
            int total = leds.Length;
            if (!isMultiColor)
            {
                Color solid = SampleBlendedPalette(prevPal, currPal, blend, phase, briScale);
                for (int i = 0; i < total; i++)
                {
                    leds[i] = solid;
                }
                return;
            }

            // Initialize fallback sweep across entire device first (covers any unmapped LEDs)
            double denomAll = Math.Max(1.0, total - 1.0);
            for (int i = 0; i < total; i++)
            {
                double u = (phase + deviceOffset + (i / denomAll) * 0.45) % 1.0;
                leds[i] = SampleBlendedPalette(prevPal, currPal, blend, u, briScale);
            }

            if (dev.Zones == null || dev.Zones.Count == 0)
            {
                return;
            }

            for (int z = 0; z < dev.Zones.Count; z++)
            {
                OpenRgbZoneInfo zone = dev.Zones[z];
                int start = zone.LedStartIndex;
                int count = zone.LedsCount;
                if (count <= 0 || start >= total) continue;

                double zoneOffset = (deviceOffset + z * 0.08) % 1.0;

                if (zone.ZoneType == 2 && zone.MatrixMap != null && zone.MatrixWidth > 0 && zone.MatrixHeight > 0)
                {
                    // Matrix zone (e.g., Razer keyboard!): silky diagonal wave flowing across keys
                    double maxX = Math.Max(1.0, zone.MatrixWidth - 1.0);
                    double maxY = Math.Max(1.0, zone.MatrixHeight - 1.0);

                    for (int row = 0; row < zone.MatrixHeight; row++)
                    {
                        for (int col = 0; col < zone.MatrixWidth; col++)
                        {
                            uint localIdx = zone.MatrixMap[row * zone.MatrixWidth + col];
                            if (localIdx == 0xFFFFFFFFu) continue;
                            int ledIdx = start + (int)localIdx;
                            if (ledIdx < 0 || ledIdx >= total) continue;

                            // Smooth left-to-right with subtle vertical tilt
                            double nx = col / maxX;
                            double ny = row / maxY;
                            double u = (phase - nx * 0.55 - ny * 0.14 + 2.0) % 1.0;
                            leds[ledIdx] = SampleBlendedPalette(prevPal, currPal, blend, u, briScale);
                        }
                    }
                }
                else if (zone.ZoneType == 1 && count > 1)
                {
                    // Linear zone (ARGB fans, RAM sticks, LED strips, motherboard headers)
                    double denom = Math.Max(1.0, count - 1.0);
                    for (int k = 0; k < count && (start + k) < total; k++)
                    {
                        double u = (phase + zoneOffset - (k / denom) * 0.45 + 2.0) % 1.0;
                        leds[start + k] = SampleBlendedPalette(prevPal, currPal, blend, u, briScale);
                    }
                }
                else
                {
                    // Single LED zone: smooth harmonized breathing cycle
                    Color c = SampleBlendedPalette(prevPal, currPal, blend, (phase + zoneOffset) % 1.0, briScale);
                    for (int k = 0; k < count && (start + k) < total; k++)
                    {
                        leds[start + k] = c;
                    }
                }
            }
        }

        private static Color SampleBlendedPalette(List<Color> prevPal, List<Color> currPal, double blend, double t, double briScale)
        {
            Color cNew = SampleCyclicPalette(currPal, t);
            Color mixed;
            if (blend >= 0.999 || prevPal == null || prevPal.Count == 0)
            {
                mixed = cNew;
            }
            else
            {
                Color cOld = SampleCyclicPalette(prevPal, t);
                double e = SmoothStep(blend);
                mixed = LerpColor(cOld, cNew, e);
            }

            if (briScale >= 0.999) return mixed;
            if (briScale <= 0.001) return Color.FromArgb(0, 0, 0);

            int r = (int)Math.Round(mixed.R * briScale);
            int g = (int)Math.Round(mixed.G * briScale);
            int b = (int)Math.Round(mixed.B * briScale);
            return Color.FromArgb(
                Math.Max(0, Math.Min(255, r)),
                Math.Max(0, Math.Min(255, g)),
                Math.Max(0, Math.Min(255, b)));
        }

        /// <summary>
        /// Smoothly wraps around a list of palette colors with cosine easing between stops.
        /// </summary>
        private static Color SampleCyclicPalette(List<Color> palette, double t)
        {
            if (palette == null || palette.Count == 0)
            {
                return Color.FromArgb(0, 240, 255);
            }
            if (palette.Count == 1)
            {
                return palette[0];
            }

            double wrapped = t - Math.Floor(t);
            double scaled = wrapped * palette.Count;
            int idx0 = (int)Math.Floor(scaled) % palette.Count;
            int idx1 = (idx0 + 1) % palette.Count;
            double frac = scaled - Math.Floor(scaled);

            // Cosine ease makes transitions between theme colors extra silky
            double eased = 0.5 - 0.5 * Math.Cos(frac * Math.PI);
            return LerpColor(palette[idx0], palette[idx1], eased);
        }

        private static double SmoothStep(double x)
        {
            if (x <= 0.0) return 0.0;
            if (x >= 1.0) return 1.0;
            return x * x * (3.0 - 2.0 * x);
        }

        private static Color LerpColor(Color a, Color b, double t)
        {
            int r = (int)Math.Round(a.R + (b.R - a.R) * t);
            int g = (int)Math.Round(a.G + (b.G - a.G) * t);
            int bl = (int)Math.Round(a.B + (b.B - a.B) * t);
            return Color.FromArgb(
                Math.Max(0, Math.Min(255, r)),
                Math.Max(0, Math.Min(255, g)),
                Math.Max(0, Math.Min(255, bl)));
        }

        private static bool ArePalettesEqual(List<Color> a, List<Color> b)
        {
            if (a == null || b == null) return false;
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].R != b[i].R || a[i].G != b[i].G || a[i].B != b[i].B)
                {
                    return false;
                }
            }
            return true;
        }

        private static void UpdateSummaryLocked()
        {
            if (!_running)
            {
                _statusSummary = "Sync OFF";
                return;
            }
            if (!_nanoReachable)
            {
                _statusSummary = "Nanoleaf offline";
                return;
            }
            if (!_openRgbConnected)
            {
                _statusSummary = "Waiting for OpenRGB";
                return;
            }
            if (!_nanoIsOn)
            {
                _statusSummary = string.Format("Nanoleaf OFF -> {0} dev{1}", _syncedDevices, _syncedDevices == 1 ? "" : "s");
                return;
            }
            int colCount = _targetPalette != null ? _targetPalette.Count : 1;
            string modeTag = colCount > 1 ? string.Format("{0}c wave", colCount) : "solid";
            _statusSummary = string.Format("{0} ({1}) -> {2} dev{3}",
                string.IsNullOrEmpty(_activeThemeName) ? "Nanoleaf" : _activeThemeName,
                modeTag,
                _syncedDevices,
                _syncedDevices == 1 ? "" : "s");
        }

        private static void EmitStatus()
        {
            Action<LightingSyncStatusSnapshot> cb = _onStatusChanged;
            if (cb != null)
            {
                try
                {
                    cb(GetSnapshot());
                }
                catch
                {
                }
            }
        }
    }
}
