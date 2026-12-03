using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace GamingRigController
{
    public enum OpenRgbDeviceType
    {
        Motherboard = 0,
        Dram = 1,
        Gpu = 2,
        Cooler = 3,
        LedStrip = 4,
        Keyboard = 5,
        Mouse = 6,
        MouseMat = 7,
        Headset = 8,
        HeadsetStand = 9,
        Gamepad = 10,
        Light = 11,
        Speaker = 12,
        Virtual = 13,
        Storage = 14,
        Case = 15,
        Microphone = 16,
        Accessory = 17,
        Keypad = 18,
        Unknown = 255
    }

    public class OpenRgbModeInfo
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public int Value { get; set; }
        public uint Flags { get; set; }
        public uint SpeedMin { get; set; }
        public uint SpeedMax { get; set; }
        public uint BrightnessMin { get; set; }
        public uint BrightnessMax { get; set; }
        public uint ColorsMin { get; set; }
        public uint ColorsMax { get; set; }
        public uint Speed { get; set; }
        public uint Brightness { get; set; }
        public uint Direction { get; set; }
        public uint ColorMode { get; set; }
        public byte[] RawModeBytes { get; set; }
    }

    public class OpenRgbZoneInfo
    {
        public string Name { get; set; }
        public int ZoneType { get; set; } // 0=Single, 1=Linear, 2=Matrix
        public int LedsMin { get; set; }
        public int LedsMax { get; set; }
        public int LedsCount { get; set; }
        public int LedStartIndex { get; set; }
        public int MatrixHeight { get; set; }
        public int MatrixWidth { get; set; }
        public uint[] MatrixMap { get; set; }
    }

    public class OpenRgbDeviceInfo
    {
        public int DeviceIndex { get; set; }
        public OpenRgbDeviceType DeviceType { get; set; }
        public string Name { get; set; }
        public string Vendor { get; set; }
        public string Description { get; set; }
        public string Location { get; set; }
        public int ActiveModeIndex { get; set; }
        public int DirectModeIndex { get; set; }
        public int StaticModeIndex { get; set; }
        public bool HasDirectMode { get; set; }
        public bool SkipSync { get; set; }
        public int LedCount { get; set; }
        public List<OpenRgbModeInfo> Modes { get; set; }
        public List<OpenRgbZoneInfo> Zones { get; set; }
        public DateTime LastPushUtc { get; set; }

        public OpenRgbDeviceInfo()
        {
            Name = "";
            Vendor = "";
            Description = "";
            Location = "";
            DirectModeIndex = -1;
            StaticModeIndex = -1;
            Modes = new List<OpenRgbModeInfo>();
            Zones = new List<OpenRgbZoneInfo>();
            LastPushUtc = DateTime.MinValue;
        }
    }

    /// <summary>
    /// Pure .NET Framework TCP client for the OpenRGB SDK server (default 127.0.0.1:6742).
    /// Speaks OpenRGB SDK Protocol v0..v3 with zero external dependencies.
    /// </summary>
    public class OpenRgbClient : IDisposable
    {
        private const uint PKT_REQUEST_CONTROLLER_COUNT = 0;
        private const uint PKT_REQUEST_CONTROLLER_DATA = 1;
        private const uint PKT_REQUEST_PROTOCOL_VERSION = 40;
        private const uint PKT_SET_CLIENT_NAME = 50;
        private const uint PKT_RGBCONTROLLER_RESIZEZONE = 1000;
        private const uint PKT_RGBCONTROLLER_UPDATELEDS = 1050;
        private const uint PKT_RGBCONTROLLER_SETCUSTOMMODE = 1100;
        private const uint PKT_RGBCONTROLLER_UPDATEMODE = 1101;

        private const uint TARGET_PROTOCOL_VERSION = 3;

        private TcpClient _tcp;
        private NetworkStream _stream;
        private uint _protocolVersion;
        private readonly object _ioLock = new object();

        public bool IsConnected
        {
            get
            {
                lock (_ioLock)
                {
                    return _tcp != null && _tcp.Connected && _stream != null;
                }
            }
        }

        public uint NegotiatedProtocolVersion
        {
            get { return _protocolVersion; }
        }

        public List<OpenRgbDeviceInfo> Devices { get; private set; }

        public OpenRgbClient()
        {
            Devices = new List<OpenRgbDeviceInfo>();
        }

        public static string DiscoverOpenRgbExecutable(string configuredPath)
        {
            if (!string.IsNullOrEmpty(configuredPath) && File.Exists(configuredPath))
            {
                return configuredPath;
            }

            List<string> candidates = new List<string>();
            candidates.Add(@"C:\Program Files\OpenRGB\OpenRGB.exe");
            candidates.Add(@"C:\Program Files (x86)\OpenRGB\OpenRGB.exe");
            candidates.Add(@"C:\OpenRGB\OpenRGB.exe");

            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(localApp))
                {
                    candidates.Add(Path.Combine(localApp, @"Programs\OpenRGB\OpenRGB.exe"));
                    candidates.Add(Path.Combine(localApp, @"OpenRGB\OpenRGB.exe"));
                }
            }
            catch { }

            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                candidates.Add(Path.Combine(baseDir, @"OpenRGB\OpenRGB.exe"));
                candidates.Add(Path.Combine(baseDir, "OpenRGB.exe"));
            }
            catch { }

            try
            {
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(userProfile))
                {
                    string dl = Path.Combine(userProfile, "Downloads");
                    if (Directory.Exists(dl))
                    {
                        string[] dirs = Directory.GetDirectories(dl, "*OpenRGB*");
                        for (int i = 0; i < dirs.Length; i++)
                        {
                            candidates.Add(Path.Combine(dirs[i], "OpenRGB.exe"));
                            string nested = Path.Combine(dirs[i], @"OpenRGB Windows 64-bit\OpenRGB.exe");
                            candidates.Add(nested);
                        }
                    }
                }
            }
            catch { }

            for (int i = 0; i < candidates.Count; i++)
            {
                try
                {
                    if (!string.IsNullOrEmpty(candidates[i]) && File.Exists(candidates[i]))
                    {
                        return candidates[i];
                    }
                }
                catch { }
            }

            return "";
        }

        public static bool IsOpenRgbProcessRunning()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("OpenRGB");
                return procs != null && procs.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsOpenRgbServiceConfiguredAuto()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\OpenRGB"))
                {
                    if (key != null)
                    {
                        object startVal = key.GetValue("Start");
                        if (startVal != null && Convert.ToInt32(startVal) == 2)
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

        public static bool TryLaunchOpenRgbServer(string exePath, int port, out string message)
        {
            message = "";
            if (IsOpenRgbServiceConfiguredAuto())
            {
                message = "OpenRGB Windows Service is configured for auto-start; waiting for service on port " + (port > 0 ? port : 6742) + ".";
                return false;
            }
            string resolved = DiscoverOpenRgbExecutable(exePath);
            if (string.IsNullOrEmpty(resolved))
            {
                message = "OpenRGB.exe not found. Install OpenRGB or set OpenRGB Path in Settings.";
                return false;
            }

            try
            {
                int targetPort = port > 0 ? port : 6742;
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = resolved;
                psi.Arguments = string.Format("--startminimized --server --server-port {0}", targetPort);
                psi.WorkingDirectory = Path.GetDirectoryName(resolved);
                psi.UseShellExecute = true;
                Process.Start(psi);
                message = "Launched OpenRGB SDK server on port " + targetPort + ".";
                return true;
            }
            catch (Exception ex)
            {
                message = "Failed to launch OpenRGB: " + ex.Message;
                return false;
            }
        }

        public bool Connect(string host, int port, out string error)
        {
            error = "";
            Disconnect();

            string h = string.IsNullOrEmpty(host) ? "127.0.0.1" : host.Trim();
            int p = port > 0 ? port : 6742;

            lock (_ioLock)
            {
                try
                {
                    TcpClient client = new TcpClient();
                    IAsyncResult ar = client.BeginConnect(h, p, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(1500, false))
                    {
                        try { client.Close(); } catch { }
                        error = string.Format("OpenRGB server not responding at {0}:{1}.", h, p);
                        return false;
                    }
                    client.EndConnect(ar);
                    client.NoDelay = true;
                    client.ReceiveTimeout = 2500;
                    client.SendTimeout = 2500;

                    _tcp = client;
                    _stream = client.GetStream();

                    // 1. Negotiate protocol version (request v3, fall back to server's max)
                    _protocolVersion = NegotiateProtocolVersion();

                    // 2. Register client name
                    SendClientName("GamingRigController");

                    // 3. Enumerate devices
                    RefreshDevicesInternal();

                    return true;
                }
                catch (Exception ex)
                {
                    DisconnectInternal();
                    error = "OpenRGB connect failed: " + ex.Message;
                    return false;
                }
            }
        }

        public void Disconnect()
        {
            lock (_ioLock)
            {
                DisconnectInternal();
            }
        }

        private void DisconnectInternal()
        {
            if (_stream != null)
            {
                try { _stream.Close(); } catch { }
                _stream = null;
            }
            if (_tcp != null)
            {
                try { _tcp.Close(); } catch { }
                _tcp = null;
            }
        }

        public bool RefreshDevices(out string error)
        {
            error = "";
            lock (_ioLock)
            {
                if (_tcp == null || !_tcp.Connected || _stream == null)
                {
                    error = "Not connected to OpenRGB.";
                    return false;
                }
                try
                {
                    RefreshDevicesInternal();
                    return true;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    DisconnectInternal();
                    return false;
                }
            }
        }

        public bool EnsureMotherboardArgbZonesSized(int fallbackLedCount)
        {
            lock (_ioLock)
            {
                if (_tcp == null || !_tcp.Connected || _stream == null) return false;

                int preferredCount = ReadAuraAddressableLedCount(fallbackLedCount > 0 ? fallbackLedCount : 120);
                bool resizedAny = false;

                for (int i = 0; i < Devices.Count; i++)
                {
                    OpenRgbDeviceInfo dev = Devices[i];
                    if (dev.SkipSync || dev.DeviceType != OpenRgbDeviceType.Motherboard || dev.Zones == null)
                    {
                        continue;
                    }

                    for (int z = 0; z < dev.Zones.Count; z++)
                    {
                        OpenRgbZoneInfo zone = dev.Zones[z];
                        string zName = (zone.Name ?? "").ToLowerInvariant();
                        if (zone.ZoneType == 1 &&
                            zone.LedsCount == 0 &&
                            zone.LedsMax > 0 &&
                            zName.Contains("addressable"))
                        {
                            int target = Math.Max(zone.LedsMin, Math.Min(zone.LedsMax, preferredCount));
                            if (target > 0)
                            {
                                try
                                {
                                    byte[] payload = new byte[8];
                                    WriteInt32(payload, 0, z);
                                    WriteInt32(payload, 4, target);
                                    SendPacketInternal((uint)dev.DeviceIndex, PKT_RGBCONTROLLER_RESIZEZONE, payload);
                                    resizedAny = true;
                                }
                                catch
                                {
                                }
                            }
                        }
                    }
                }

                if (resizedAny)
                {
                    try
                    {
                        Thread.Sleep(200);
                        RefreshDevicesInternal();
                    }
                    catch
                    {
                    }
                }

                return resizedAny;
            }
        }

        private static int ReadAuraAddressableLedCount(int fallback)
        {
            try
            {
                string path = @"C:\Program Files (x86)\LightingService\LastProfile.xml";
                if (File.Exists(path))
                {
                    XmlDocument doc = new XmlDocument();
                    doc.Load(path);
                    XmlNode node = doc.SelectSingleNode("//addressable_strip_led_count");
                    int val;
                    if (node != null && int.TryParse((node.InnerText ?? "").Trim(), out val) && val > 0 && val <= 500)
                    {
                        return val;
                    }
                }
            }
            catch
            {
            }
            return fallback;
        }

        public void PrepareDevicesForDirectControl()
        {
            lock (_ioLock)
            {
                if (_tcp == null || !_tcp.Connected || _stream == null) return;

                for (int i = 0; i < Devices.Count; i++)
                {
                    OpenRgbDeviceInfo dev = Devices[i];
                    if (dev.SkipSync || dev.LedCount <= 0)
                    {
                        continue;
                    }

                    try
                    {
                        if (dev.HasDirectMode && dev.DirectModeIndex >= 0 && dev.DirectModeIndex < dev.Modes.Count)
                        {
                            if (dev.ActiveModeIndex != dev.DirectModeIndex)
                            {
                                SendUpdateModeInternal(dev.DeviceIndex, dev.Modes[dev.DirectModeIndex]);
                                dev.ActiveModeIndex = dev.DirectModeIndex;
                            }
                        }
                        else
                        {
                            // Fall back to OpenRGB SetCustomMode (switches to Direct/Static/Custom per device driver)
                            SendPacketInternal((uint)dev.DeviceIndex, PKT_RGBCONTROLLER_SETCUSTOMMODE, null);
                        }
                    }
                    catch
                    {
                        // Ignore individual device mode switch errors and continue with other devices
                    }
                }
            }
        }

        public bool UpdateDeviceLeds(int deviceIndex, Color[] colors)
        {
            if (colors == null || colors.Length == 0)
            {
                return true;
            }

            lock (_ioLock)
            {
                if (_tcp == null || !_tcp.Connected || _stream == null)
                {
                    return false;
                }

                try
                {
                    int count = colors.Length;
                    int payloadLen = 4 + 2 + (count * 4);
                    byte[] payload = new byte[payloadLen];
                    WriteUInt32(payload, 0, (uint)payloadLen);
                    WriteUInt16(payload, 4, (ushort)count);

                    int offset = 6;
                    for (int i = 0; i < count; i++)
                    {
                        Color c = colors[i];
                        payload[offset++] = c.R;
                        payload[offset++] = c.G;
                        payload[offset++] = c.B;
                        payload[offset++] = 0;
                    }

                    SendPacketInternal((uint)deviceIndex, PKT_RGBCONTROLLER_UPDATELEDS, payload);
                    return true;
                }
                catch
                {
                    DisconnectInternal();
                    return false;
                }
            }
        }

        private uint NegotiateProtocolVersion()
        {
            try
            {
                byte[] req = new byte[4];
                WriteUInt32(req, 0, TARGET_PROTOCOL_VERSION);
                SendPacketInternal(0, PKT_REQUEST_PROTOCOL_VERSION, req);

                uint respDev, respId;
                byte[] resp = ReadPacketInternal(out respDev, out respId);
                if (resp != null && resp.Length >= 4)
                {
                    uint serverVer = ReadUInt32(resp, 0);
                    return Math.Min(TARGET_PROTOCOL_VERSION, serverVer);
                }
            }
            catch
            {
            }
            return 0;
        }

        private void SendClientName(string name)
        {
            byte[] strBytes = Encoding.UTF8.GetBytes((name ?? "GamingRigController") + "\0");
            SendPacketInternal(0, PKT_SET_CLIENT_NAME, strBytes);
        }

        private void RefreshDevicesInternal()
        {
            List<OpenRgbDeviceInfo> list = new List<OpenRgbDeviceInfo>();

            SendPacketInternal(0, PKT_REQUEST_CONTROLLER_COUNT, null);
            uint respDev, respId;
            byte[] countPayload = ReadPacketInternal(out respDev, out respId);
            if (countPayload == null || countPayload.Length < 4)
            {
                Devices = list;
                return;
            }

            uint count = ReadUInt32(countPayload, 0);
            if (count > 256) count = 256; // Safety cap

            for (uint devIdx = 0; devIdx < count; devIdx++)
            {
                byte[] reqPayload = null;
                if (_protocolVersion >= 1)
                {
                    reqPayload = new byte[4];
                    WriteUInt32(reqPayload, 0, _protocolVersion);
                }

                SendPacketInternal(devIdx, PKT_REQUEST_CONTROLLER_DATA, reqPayload);
                byte[] data = ReadPacketInternal(out respDev, out respId);
                if (data != null && data.Length > 12)
                {
                    OpenRgbDeviceInfo parsed = ParseControllerData((int)devIdx, data, _protocolVersion);
                    if (parsed != null)
                    {
                        list.Add(parsed);
                    }
                }
            }

            Devices = list;
        }

        private void SendUpdateModeInternal(int deviceIndex, OpenRgbModeInfo mode)
        {
            if (mode == null || mode.RawModeBytes == null || mode.RawModeBytes.Length == 0)
            {
                return;
            }

            int payloadLen = 4 + 4 + mode.RawModeBytes.Length;
            byte[] payload = new byte[payloadLen];
            WriteUInt32(payload, 0, (uint)payloadLen);
            WriteInt32(payload, 4, mode.Index);
            Buffer.BlockCopy(mode.RawModeBytes, 0, payload, 8, mode.RawModeBytes.Length);

            SendPacketInternal((uint)deviceIndex, PKT_RGBCONTROLLER_UPDATEMODE, payload);
        }

        private static OpenRgbDeviceInfo ParseControllerData(int deviceIndex, byte[] data, uint protoVer)
        {
            try
            {
                OpenRgbDeviceInfo info = new OpenRgbDeviceInfo();
                info.DeviceIndex = deviceIndex;

                int pos = 0;
                uint dataSize = ReadUInt32Safe(data, ref pos);
                int devType = ReadInt32Safe(data, ref pos);
                info.DeviceType = Enum.IsDefined(typeof(OpenRgbDeviceType), devType)
                    ? (OpenRgbDeviceType)devType
                    : OpenRgbDeviceType.Unknown;

                info.Name = ReadStringSafe(data, ref pos);
                if (protoVer >= 1)
                {
                    info.Vendor = ReadStringSafe(data, ref pos);
                }
                info.Description = ReadStringSafe(data, ref pos);
                string version = ReadStringSafe(data, ref pos);
                string serial = ReadStringSafe(data, ref pos);
                info.Location = ReadStringSafe(data, ref pos);

                // Prevent feedback loops (Nanoleaf) and avoid overwriting LCD key displays (Elgato Stream Deck)
                string combinedIdent = ((info.Name ?? "") + " " + (info.Vendor ?? "") + " " + (info.Description ?? "")).ToLowerInvariant();
                if (combinedIdent.Contains("nanoleaf") ||
                    combinedIdent.Contains("stream deck") ||
                    combinedIdent.Contains("streamdeck"))
                {
                    info.SkipSync = true;
                }

                ushort numModes = ReadUInt16Safe(data, ref pos);
                info.ActiveModeIndex = ReadInt32Safe(data, ref pos);

                for (int m = 0; m < numModes && pos < data.Length; m++)
                {
                    int modeStart = pos;
                    OpenRgbModeInfo mode = new OpenRgbModeInfo();
                    mode.Index = m;
                    mode.Name = ReadStringSafe(data, ref pos);
                    mode.Value = ReadInt32Safe(data, ref pos);
                    mode.Flags = ReadUInt32Safe(data, ref pos);
                    mode.SpeedMin = ReadUInt32Safe(data, ref pos);
                    mode.SpeedMax = ReadUInt32Safe(data, ref pos);
                    if (protoVer >= 3)
                    {
                        mode.BrightnessMin = ReadUInt32Safe(data, ref pos);
                        mode.BrightnessMax = ReadUInt32Safe(data, ref pos);
                    }
                    mode.ColorsMin = ReadUInt32Safe(data, ref pos);
                    mode.ColorsMax = ReadUInt32Safe(data, ref pos);
                    mode.Speed = ReadUInt32Safe(data, ref pos);
                    if (protoVer >= 3)
                    {
                        mode.Brightness = ReadUInt32Safe(data, ref pos);
                    }
                    mode.Direction = ReadUInt32Safe(data, ref pos);
                    mode.ColorMode = ReadUInt32Safe(data, ref pos);
                    ushort modeColors = ReadUInt16Safe(data, ref pos);
                    pos += modeColors * 4;
                    if (pos > data.Length) pos = data.Length;

                    int modeLen = pos - modeStart;
                    if (modeLen > 0 && modeStart + modeLen <= data.Length)
                    {
                        mode.RawModeBytes = new byte[modeLen];
                        Buffer.BlockCopy(data, modeStart, mode.RawModeBytes, 0, modeLen);
                    }

                    string modeLower = (mode.Name ?? "").Trim().ToLowerInvariant();
                    if (modeLower == "direct" && !info.HasDirectMode)
                    {
                        info.HasDirectMode = true;
                        info.DirectModeIndex = m;
                    }
                    else if ((modeLower == "static" || modeLower == "custom") && info.StaticModeIndex < 0)
                    {
                        info.StaticModeIndex = m;
                    }

                    info.Modes.Add(mode);
                }

                ushort numZones = ReadUInt16Safe(data, ref pos);
                int runningLedStart = 0;
                for (int z = 0; z < numZones && pos < data.Length; z++)
                {
                    OpenRgbZoneInfo zone = new OpenRgbZoneInfo();
                    zone.Name = ReadStringSafe(data, ref pos);
                    zone.ZoneType = ReadInt32Safe(data, ref pos);
                    zone.LedsMin = (int)ReadUInt32Safe(data, ref pos);
                    zone.LedsMax = (int)ReadUInt32Safe(data, ref pos);
                    zone.LedsCount = (int)ReadUInt32Safe(data, ref pos);
                    zone.LedStartIndex = runningLedStart;
                    runningLedStart += Math.Max(0, zone.LedsCount);

                    ushort matrixLen = ReadUInt16Safe(data, ref pos);
                    if (matrixLen > 0)
                    {
                        int matrixEnd = Math.Min(data.Length, pos + matrixLen);
                        if (matrixLen >= 8 && pos + 8 <= data.Length)
                        {
                            zone.MatrixHeight = (int)ReadUInt32Safe(data, ref pos);
                            zone.MatrixWidth = (int)ReadUInt32Safe(data, ref pos);
                            int cellCount = zone.MatrixHeight * zone.MatrixWidth;
                            if (cellCount > 0 && cellCount <= 4096 && pos + (cellCount * 4) <= matrixEnd)
                            {
                                zone.MatrixMap = new uint[cellCount];
                                for (int c = 0; c < cellCount; c++)
                                {
                                    zone.MatrixMap[c] = ReadUInt32Safe(data, ref pos);
                                }
                            }
                        }
                        pos = matrixEnd;
                    }

                    info.Zones.Add(zone);
                }

                ushort numLeds = ReadUInt16Safe(data, ref pos);
                info.LedCount = numLeds;
                for (int l = 0; l < numLeds && pos < data.Length; l++)
                {
                    ReadStringSafe(data, ref pos); // led name
                    ReadUInt32Safe(data, ref pos); // led value
                }

                if (pos + 2 <= data.Length)
                {
                    ushort numColors = ReadUInt16Safe(data, ref pos);
                    if (info.LedCount == 0 && numColors > 0)
                    {
                        info.LedCount = numColors;
                    }
                }

                return info;
            }
            catch
            {
                return null;
            }
        }

        private void SendPacketInternal(uint deviceIndex, uint packetId, byte[] payload)
        {
            int payloadLen = payload != null ? payload.Length : 0;
            byte[] header = new byte[16];
            header[0] = (byte)'O';
            header[1] = (byte)'R';
            header[2] = (byte)'G';
            header[3] = (byte)'B';
            WriteUInt32(header, 4, deviceIndex);
            WriteUInt32(header, 8, packetId);
            WriteUInt32(header, 12, (uint)payloadLen);

            _stream.Write(header, 0, 16);
            if (payloadLen > 0)
            {
                _stream.Write(payload, 0, payloadLen);
            }
            _stream.Flush();
        }

        private byte[] ReadPacketInternal(out uint deviceIndex, out uint packetId)
        {
            deviceIndex = 0;
            packetId = 0;

            byte[] header = ReadExact(_stream, 16);
            if (header[0] != (byte)'O' || header[1] != (byte)'R' || header[2] != (byte)'G' || header[3] != (byte)'B')
            {
                throw new IOException("Invalid OpenRGB packet magic.");
            }

            deviceIndex = ReadUInt32(header, 4);
            packetId = ReadUInt32(header, 8);
            uint payloadLen = ReadUInt32(header, 12);

            if (payloadLen == 0)
            {
                return new byte[0];
            }
            if (payloadLen > 16 * 1024 * 1024)
            {
                throw new IOException("OpenRGB packet too large: " + payloadLen);
            }

            return ReadExact(_stream, (int)payloadLen);
        }

        private static byte[] ReadExact(NetworkStream stream, int count)
        {
            byte[] buf = new byte[count];
            int readTotal = 0;
            while (readTotal < count)
            {
                int n = stream.Read(buf, readTotal, count - readTotal);
                if (n <= 0)
                {
                    throw new IOException("OpenRGB connection closed.");
                }
                readTotal += n;
            }
            return buf;
        }

        private static void WriteUInt32(byte[] buf, int offset, uint val)
        {
            buf[offset] = (byte)(val & 0xFF);
            buf[offset + 1] = (byte)((val >> 8) & 0xFF);
            buf[offset + 2] = (byte)((val >> 16) & 0xFF);
            buf[offset + 3] = (byte)((val >> 24) & 0xFF);
        }

        private static void WriteInt32(byte[] buf, int offset, int val)
        {
            WriteUInt32(buf, offset, (uint)val);
        }

        private static void WriteUInt16(byte[] buf, int offset, ushort val)
        {
            buf[offset] = (byte)(val & 0xFF);
            buf[offset + 1] = (byte)((val >> 8) & 0xFF);
        }

        private static uint ReadUInt32(byte[] buf, int offset)
        {
            return (uint)(buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24));
        }

        private static uint ReadUInt32Safe(byte[] buf, ref int pos)
        {
            if (pos + 4 > buf.Length) { pos = buf.Length; return 0; }
            uint v = ReadUInt32(buf, pos);
            pos += 4;
            return v;
        }

        private static int ReadInt32Safe(byte[] buf, ref int pos)
        {
            return (int)ReadUInt32Safe(buf, ref pos);
        }

        private static ushort ReadUInt16Safe(byte[] buf, ref int pos)
        {
            if (pos + 2 > buf.Length) { pos = buf.Length; return 0; }
            ushort v = (ushort)(buf[pos] | (buf[pos + 1] << 8));
            pos += 2;
            return v;
        }

        private static string ReadStringSafe(byte[] buf, ref int pos)
        {
            ushort len = ReadUInt16Safe(buf, ref pos);
            if (len == 0) return "";
            if (pos + len > buf.Length)
            {
                len = (ushort)Math.Max(0, buf.Length - pos);
            }
            string s = Encoding.UTF8.GetString(buf, pos, len);
            pos += len;
            return s.TrimEnd('\0');
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
