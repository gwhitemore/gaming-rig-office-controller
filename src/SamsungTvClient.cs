using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace GamingRigController
{
    public class SamsungTvStatus
    {
        public bool Reachable { get; set; }
        public bool IsPaired { get; set; }
        public bool CloudConfigured { get; set; }
        public string TvName { get; set; }
        public string PowerState { get; set; }
        public int Volume { get; set; }
        public bool IsMuted { get; set; }
        public string ActiveSource { get; set; }
        public string AudioOutputMode { get; set; }
        public string Message { get; set; }

        public SamsungTvStatus()
        {
            TvName = "";
            PowerState = "";
            Volume = -1;
            ActiveSource = "";
            AudioOutputMode = "";
            Message = "Not configured";
        }
    }

    public static class SamsungTvClient
    {
        private const int HttpTimeoutMs = 2000;
        private const int CloudTimeoutMs = 4500;
        private const string SmartThingsBaseUrl = "https://api.smartthings.com/v1";

        private static void EnsureTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch
            {
            }
        }

        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(int destIP, int srcIP, byte[] pMacAddr, ref uint physAddrLen);

        public static string ResolveMacAddress(string ipStr)
        {
            if (string.IsNullOrEmpty(ipStr)) return "";
            try
            {
                IPAddress ip;
                if (!IPAddress.TryParse(ipStr.Trim(), out ip)) return "";
                byte[] mac = new byte[6];
                uint len = (uint)mac.Length;
                int dest = BitConverter.ToInt32(ip.GetAddressBytes(), 0);
                if (SendARP(dest, 0, mac, ref len) == 0 && len == 6)
                {
                    return string.Format("{0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2}",
                        mac[0], mac[1], mac[2], mac[3], mac[4], mac[5]);
                }
            }
            catch { }
            return "";
        }

        public static bool SendWakeOnLan(string macAddress, string targetIp = null)
        {
            if (string.IsNullOrEmpty(macAddress)) return false;
            try
            {
                string clean = macAddress.Replace(":", "").Replace("-", "").Replace(" ", "").Trim();
                if (clean.Length != 12) return false;

                byte[] macBytes = new byte[6];
                for (int i = 0; i < 6; i++)
                {
                    macBytes[i] = Convert.ToByte(clean.Substring(i * 2, 2), 16);
                }

                byte[] packet = new byte[102];
                for (int i = 0; i < 6; i++) packet[i] = 0xFF;
                for (int i = 1; i <= 16; i++)
                {
                    Buffer.BlockCopy(macBytes, 0, packet, i * 6, 6);
                }

                List<IPAddress> localIps = GetLocalIpv4Addresses();
                if (localIps.Count == 0) localIps.Add(IPAddress.Any);

                IPAddress targetIpParsed = null;
                if (!string.IsNullOrEmpty(targetIp))
                {
                    IPAddress.TryParse(targetIp.Trim(), out targetIpParsed);
                }

                for (int burst = 0; burst < 4; burst++)
                {
                    for (int i = 0; i < localIps.Count; i++)
                    {
                        try
                        {
                            using (UdpClient client = new UdpClient(new IPEndPoint(localIps[i], 0)))
                            {
                                client.EnableBroadcast = true;
                                client.Send(packet, packet.Length, new IPEndPoint(IPAddress.Broadcast, 9));
                                client.Send(packet, packet.Length, new IPEndPoint(IPAddress.Broadcast, 7));

                                byte[] ipB = localIps[i].GetAddressBytes();
                                if (ipB.Length == 4)
                                {
                                    ipB[3] = 255;
                                    IPAddress subnetBcast = new IPAddress(ipB);
                                    client.Send(packet, packet.Length, new IPEndPoint(subnetBcast, 9));
                                    client.Send(packet, packet.Length, new IPEndPoint(subnetBcast, 7));
                                }

                                if (targetIpParsed != null)
                                {
                                    client.Send(packet, packet.Length, new IPEndPoint(targetIpParsed, 9));
                                    client.Send(packet, packet.Length, new IPEndPoint(targetIpParsed, 7));
                                }
                            }
                        }
                        catch { }
                    }
                    Thread.Sleep(40);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsLocalConfigured(AppConfig cfg)
        {
            return cfg != null && !string.IsNullOrEmpty(cfg.SamsungTvIp);
        }

        public static bool IsCloudConfigured(AppConfig cfg)
        {
            return cfg != null &&
                !string.IsNullOrEmpty(cfg.SmartThingsToken) &&
                !string.IsNullOrEmpty(cfg.SmartThingsDeviceId);
        }

        public static bool IsConfigured(AppConfig cfg)
        {
            return IsLocalConfigured(cfg) || IsCloudConfigured(cfg);
        }

        public static void DiscoverAsync(AppConfig cfg, Action<List<string>, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> found = new List<string>();
                string summary = "";
                try
                {
                    string foundName = "";
                    found = DiscoverLocalTvIps(cfg != null && cfg.SamsungTvPort > 0 ? cfg.SamsungTvPort : 8002, out foundName);
                    if (cfg != null && !string.IsNullOrEmpty(foundName))
                    {
                        cfg.SamsungTvName = foundName;
                    }

                    string cloudNote = "";
                    if (cfg != null && !string.IsNullOrEmpty(cfg.SmartThingsToken))
                    {
                        string devId;
                        string devName;
                        string cloudErr;
                        if (DiscoverCloudTv(cfg.SmartThingsToken, out devId, out devName, out cloudErr))
                        {
                            cfg.SmartThingsDeviceId = devId;
                            if (!string.IsNullOrEmpty(devName))
                            {
                                cfg.SamsungTvName = devName;
                            }
                            cloudNote = " + SmartThings Cloud linked (" + devName + ")";
                        }
                        else if (!string.IsNullOrEmpty(cloudErr))
                        {
                            cloudNote = " (Cloud: " + cloudErr + ")";
                        }
                    }

                    if (found.Count > 0)
                    {
                        summary = string.Format("Found {0} Samsung TV(s){1}.", found.Count, cloudNote);
                    }
                    else if (!string.IsNullOrEmpty(cloudNote) && IsCloudConfigured(cfg))
                    {
                        summary = "SmartThings Cloud TV linked" + cloudNote + ". Enter LAN IP if local key control is needed.";
                    }
                    else
                    {
                        summary = "No Samsung TV responded to SSDP/mDNS. Turn TV on or enter its IP manually." + cloudNote;
                    }
                }
                catch (Exception ex)
                {
                    summary = "TV discovery error: " + ex.Message;
                }

                if (callback != null)
                {
                    callback(found, summary);
                }
            });
        }

        public static List<string> DiscoverLocalTvIps(int port, out string firstTvName)
        {
            firstTvName = "";
            List<string> discovered = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<IPAddress> localIps = GetLocalIpv4Addresses();

            // Stage 1: SSDP Multicast Discovery
            string[] targets = new string[]
            {
                "urn:samsung.com:device:RemoteControlReceiver:1",
                "urn:schemas-upnp-org:service:RenderingControl:1",
                "urn:dial-multiscreen-org:service:dial:1",
                "upnp:rootdevice"
            };

            List<IPAddress> bindList = new List<IPAddress>(localIps);
            if (bindList.Count == 0)
            {
                bindList.Add(IPAddress.Any);
            }

            IPEndPoint ssdpEp = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            for (int n = 0; n < bindList.Count; n++)
            {
                UdpClient udp = null;
                try
                {
                    udp = new UdpClient(new IPEndPoint(bindList[n], 0));
                    udp.Client.ReceiveTimeout = 350;

                    for (int s = 0; s < targets.Length; s++)
                    {
                        string msg = string.Format(
                            "M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 1\r\nST: {0}\r\n\r\n",
                            targets[s]);
                        byte[] payload = Encoding.ASCII.GetBytes(msg);
                        udp.Send(payload, payload.Length, ssdpEp);
                    }

                    DateTime deadline = DateTime.UtcNow.AddMilliseconds(950);
                    while (DateTime.UtcNow < deadline)
                    {
                        try
                        {
                            IPEndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                            byte[] resp = udp.Receive(ref remoteEp);
                            string ip = remoteEp.Address.ToString();
                            if (!seen.Contains(ip))
                            {
                                string text = Encoding.ASCII.GetString(resp).ToLowerInvariant();
                                if (text.Contains("samsung") || text.Contains("remotecontrolreceiver") ||
                                    text.Contains("renderingcontrol") || text.Contains("dial"))
                                {
                                    string name;
                                    string pState;
                                    if (ProbeLocalTvRest(ip, out name, out pState) || IsTcpPortOpen(ip, port > 0 ? port : 8002, 500))
                                    {
                                        seen.Add(ip);
                                        discovered.Add(ip);
                                        if (string.IsNullOrEmpty(firstTvName) && !string.IsNullOrEmpty(name))
                                        {
                                            firstTvName = name;
                                        }
                                    }
                                }
                            }
                        }
                        catch (SocketException)
                        {
                            break;
                        }
                    }
                }
                catch
                {
                }
                finally
                {
                    if (udp != null)
                    {
                        try { udp.Close(); } catch { }
                    }
                }
            }

            // Stage 2: mDNS Discovery (_samsungtvremote._tcp.local)
            byte[] qQu = BuildMdnsPtrQuery("_samsungtvremote._tcp.local", true);
            byte[] qQm = BuildMdnsPtrQuery("_samsungtvremote._tcp.local", false);
            IPEndPoint mdnsEp = new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353);

            for (int n = 0; n < bindList.Count; n++)
            {
                UdpClient udp = null;
                try
                {
                    udp = new UdpClient(new IPEndPoint(bindList[n], 0));
                    udp.Client.ReceiveTimeout = 400;
                    udp.Send(qQu, qQu.Length, mdnsEp);
                    udp.Send(qQm, qQm.Length, mdnsEp);

                    DateTime deadline = DateTime.UtcNow.AddMilliseconds(900);
                    while (DateTime.UtcNow < deadline)
                    {
                        try
                        {
                            IPEndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                            byte[] resp = udp.Receive(ref remoteEp);
                            if (resp != null && resp.Length > 12)
                            {
                                string ip = remoteEp.Address.ToString();
                                if (!seen.Contains(ip))
                                {
                                    string name;
                                    string pState;
                                    if (ProbeLocalTvRest(ip, out name, out pState) || IsTcpPortOpen(ip, port > 0 ? port : 8002, 500))
                                    {
                                        seen.Add(ip);
                                        discovered.Add(ip);
                                        if (string.IsNullOrEmpty(firstTvName) && !string.IsNullOrEmpty(name))
                                        {
                                            firstTvName = name;
                                        }
                                    }
                                }
                            }
                        }
                        catch (SocketException)
                        {
                            break;
                        }
                    }
                }
                catch
                {
                }
                finally
                {
                    if (udp != null)
                    {
                        try { udp.Close(); } catch { }
                    }
                }
            }

            return discovered;
        }

        public static bool DiscoverCloudTv(string smartThingsToken, out string deviceId, out string deviceName, out string error)
        {
            deviceId = "";
            deviceName = "";
            error = "";

            if (string.IsNullOrEmpty(smartThingsToken))
            {
                error = "SmartThings PAT token is empty.";
                return false;
            }

            int statusCode;
            string respBody;
            if (!SendHttp(SmartThingsBaseUrl + "/devices", "GET", null, smartThingsToken.Trim(), CloudTimeoutMs, out statusCode, out respBody, out error))
            {
                return false;
            }

            if (statusCode < 200 || statusCode >= 300)
            {
                error = string.Format("SmartThings HTTP {0}", statusCode);
                return false;
            }

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = int.MaxValue;
                Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(respBody);
                if (root == null || !root.ContainsKey("items") || !(root["items"] is ArrayList))
                {
                    error = "No devices returned by SmartThings.";
                    return false;
                }

                ArrayList items = (ArrayList)root["items"];
                string fallbackId = "";
                string fallbackName = "";

                for (int i = 0; i < items.Count; i++)
                {
                    Dictionary<string, object> dev = items[i] as Dictionary<string, object>;
                    if (dev == null) continue;

                    string id = dev.ContainsKey("deviceId") ? (Convert.ToString(dev["deviceId"]) ?? "") : "";
                    string label = dev.ContainsKey("label") ? (Convert.ToString(dev["label"]) ?? "") : "";
                    string name = dev.ContainsKey("name") ? (Convert.ToString(dev["name"]) ?? "") : "";
                    string display = !string.IsNullOrEmpty(label) ? label : name;
                    string ocf = dev.ContainsKey("ocfDeviceType") ? (Convert.ToString(dev["ocfDeviceType"]) ?? "") : "";

                    if (string.Equals(ocf, "oic.d.tv", StringComparison.OrdinalIgnoreCase))
                    {
                        deviceId = id;
                        deviceName = display;
                        return !string.IsNullOrEmpty(deviceId);
                    }

                    string up = display.ToUpperInvariant();
                    if (string.IsNullOrEmpty(fallbackId) &&
                        (up.Contains("TV") || up.Contains("SAMSUNG") || up.Contains("ODYSSEY") || up.Contains("QLED") || up.Contains("OLED")))
                    {
                        fallbackId = id;
                        fallbackName = display;
                    }
                }

                if (!string.IsNullOrEmpty(fallbackId))
                {
                    deviceId = fallbackId;
                    deviceName = fallbackName;
                    return true;
                }

                error = "No Samsung TV found in SmartThings account.";
                return false;
            }
            catch (Exception ex)
            {
                error = "Cloud parse error: " + ex.Message;
                return false;
            }
        }

        public static SamsungTvStatus GetStatus(AppConfig cfg)
        {
            SamsungTvStatus st = new SamsungTvStatus();
            if (cfg == null)
            {
                return st;
            }

            st.IsPaired = !string.IsNullOrEmpty(cfg.SamsungTvToken);
            st.CloudConfigured = IsCloudConfigured(cfg);
            st.TvName = cfg.SamsungTvName ?? "";

            if (!IsConfigured(cfg))
            {
                st.Message = "Click Search";
                return st;
            }

            if (IsLocalConfigured(cfg))
            {
                string name;
                string powerState;
                string tvMac;
                if (ProbeLocalTvRest(cfg.SamsungTvIp.Trim(), out name, out powerState, out tvMac))
                {
                    st.Reachable = true;
                    if (!string.IsNullOrEmpty(name))
                    {
                        st.TvName = name;
                    }
                    st.PowerState = string.IsNullOrEmpty(powerState) ? "on" : powerState;
                    st.Message = "LAN Connected";

                    if (!string.IsNullOrEmpty(tvMac) && !string.Equals(cfg.SamsungTvMac, tvMac, StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.SamsungTvMac = tvMac;
                        ConfigManager.Save(cfg);
                    }

                    int upnpVol;
                    if (TryUpnpGetVolume(cfg.SamsungTvIp.Trim(), out upnpVol))
                    {
                        st.Volume = upnpVol;
                    }
                }
                else
                {
                    st.PowerState = "standby";
                    st.Message = "TV Offline / Standby";

                    if (string.IsNullOrEmpty(cfg.SamsungTvMac))
                    {
                        string resolvedMac = ResolveMacAddress(cfg.SamsungTvIp);
                        if (!string.IsNullOrEmpty(resolvedMac))
                        {
                            cfg.SamsungTvMac = resolvedMac;
                            ConfigManager.Save(cfg);
                        }
                    }
                }
            }

            if (IsCloudConfigured(cfg))
            {
                Dictionary<string, object> mainComp;
                string cloudErr;
                if (FetchCloudStatus(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, st, out mainComp, out cloudErr))
                {
                    st.Reachable = true;
                    st.Message = IsLocalConfigured(cfg) ? "LAN + Cloud Ready" : "Cloud Ready";
                }
                else if (!st.Reachable && !string.IsNullOrEmpty(cloudErr))
                {
                    st.Message = cloudErr;
                }
            }

            return st;
        }

        public static void PairLocalAsync(AppConfig cfg, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (cfg == null || string.IsNullOrEmpty(cfg.SamsungTvIp))
                {
                    if (callback != null) callback(false, "Enter or Search Samsung TV IP first.");
                    return;
                }

                string ip = cfg.SamsungTvIp.Trim();
                int port = cfg.SamsungTvPort > 0 ? cfg.SamsungTvPort : 8002;
                string newToken;
                string err;
                bool ok = SendWebSocketSession(ip, port, true, cfg.SamsungTvToken, null, null, 12000, out newToken, out err);
                if (!ok && port == 8002)
                {
                    // Some older models only expose unencrypted ws:// on port 8001
                    string fallbackToken;
                    string fallbackErr;
                    if (SendWebSocketSession(ip, 8001, false, cfg.SamsungTvToken, null, null, 12000, out fallbackToken, out fallbackErr))
                    {
                        ok = true;
                        newToken = fallbackToken;
                        cfg.SamsungTvPort = 8001;
                        err = "";
                    }
                }

                if (ok)
                {
                    if (!string.IsNullOrEmpty(newToken))
                    {
                        cfg.SamsungTvToken = newToken;
                    }
                    else if (string.IsNullOrEmpty(cfg.SamsungTvToken))
                    {
                        cfg.SamsungTvToken = "LOCAL_OK";
                    }
                    ConfigManager.Save(cfg);
                    if (callback != null) callback(true, "Samsung TV paired!");
                }
                else
                {
                    if (callback != null) callback(false, err);
                }
            });
        }

        public static void VolumeStepAsync(AppConfig cfg, bool up, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (cfg == null || !IsConfigured(cfg))
                {
                    if (callback != null) callback(false, "Configure Samsung TV first.");
                    return;
                }

                string key = up ? "KEY_VOLUP" : "KEY_VOLDOWN";
                if (IsLocalConfigured(cfg))
                {
                    string err;
                    if (SendLocalKeySync(cfg, key, out err))
                    {
                        if (callback != null) callback(true, up ? "TV Volume +" : "TV Volume -");
                        return;
                    }
                    // Fallback via UPnP RenderingControl if TV supports it without WS pairing
                    if (TryUpnpStepVolume(cfg.SamsungTvIp.Trim(), up ? 2 : -2))
                    {
                        if (callback != null) callback(true, up ? "TV Volume + (UPnP)" : "TV Volume - (UPnP)");
                        return;
                    }
                    if (!IsCloudConfigured(cfg))
                    {
                        if (callback != null) callback(false, err);
                        return;
                    }
                }

                if (IsCloudConfigured(cfg))
                {
                    string cloudErr;
                    bool ok = SendCloudCommand(
                        cfg.SmartThingsToken,
                        cfg.SmartThingsDeviceId,
                        "main",
                        "audioVolume",
                        up ? "volumeUp" : "volumeDown",
                        null,
                        out cloudErr);
                    if (callback != null) callback(ok, ok ? (up ? "TV Volume + (Cloud)" : "TV Volume - (Cloud)") : cloudErr);
                }
            });
        }

        public static void ToggleMuteAsync(AppConfig cfg, bool currentMuted, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (cfg == null || !IsConfigured(cfg))
                {
                    if (callback != null) callback(false, "Configure Samsung TV first.");
                    return;
                }

                if (IsLocalConfigured(cfg))
                {
                    string err;
                    if (SendLocalKeySync(cfg, "KEY_MUTE", out err))
                    {
                        if (callback != null) callback(true, "TV Mute toggled.");
                        return;
                    }
                    if (!IsCloudConfigured(cfg))
                    {
                        if (callback != null) callback(false, err);
                        return;
                    }
                }

                if (IsCloudConfigured(cfg))
                {
                    string cloudErr;
                    string cmd = currentMuted ? "unmute" : "mute";
                    bool ok = SendCloudCommand(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, "main", "audioMute", cmd, null, out cloudErr);
                    if (callback != null) callback(ok, ok ? ("TV " + cmd + " sent.") : cloudErr);
                }
            });
        }

        public static void TogglePowerAsync(AppConfig cfg, string currentPowerState, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (cfg == null || !IsConfigured(cfg))
                {
                    if (callback != null) callback(false, "Configure Samsung TV first.");
                    return;
                }

                int port = cfg.SamsungTvPort > 0 ? cfg.SamsungTvPort : 8002;
                bool isPortOpen = IsTcpPortOpen(cfg.SamsungTvIp, port, 350);

                if (isPortOpen)
                {
                    PowerOffInternal(cfg, callback);
                }
                else
                {
                    PowerOnInternal(cfg, callback);
                }
            });
        }

        public static void PowerOnAsync(AppConfig cfg, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (cfg == null || !IsConfigured(cfg))
                {
                    if (callback != null) callback(false, "Configure Samsung TV first.");
                    return;
                }
                PowerOnInternal(cfg, callback);
            });
        }

        public static void PowerOffAsync(AppConfig cfg, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (cfg == null || !IsConfigured(cfg))
                {
                    if (callback != null) callback(false, "Configure Samsung TV first.");
                    return;
                }
                PowerOffInternal(cfg, callback);
            });
        }

        private static void PowerOnInternal(AppConfig cfg, Action<bool, string> callback)
        {
            string mac = cfg.SamsungTvMac;
            if (string.IsNullOrEmpty(mac))
            {
                mac = ResolveMacAddress(cfg.SamsungTvIp);
                if (!string.IsNullOrEmpty(mac))
                {
                    cfg.SamsungTvMac = mac;
                    ConfigManager.Save(cfg);
                }
            }

            bool wolSent = false;
            if (!string.IsNullOrEmpty(mac))
            {
                wolSent = SendWakeOnLan(mac, cfg.SamsungTvIp);
            }

            bool cloudSent = false;
            if (IsCloudConfigured(cfg))
            {
                string cloudErr;
                cloudSent = SendCloudCommand(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, "main", "switch", "on", null, out cloudErr);
            }

            if (wolSent || cloudSent)
            {
                string detail = wolSent ? string.Format("Wake-on-LAN sent to {0}", mac) : "SmartThings Cloud ON sent";
                if (callback != null) callback(true, "TV Power ON sent (" + detail + ").");
                return;
            }

            string wsErr;
            if (IsLocalConfigured(cfg) && SendLocalKeySync(cfg, "KEY_POWER", out wsErr))
            {
                if (callback != null) callback(true, "Sent TV Power toggle (KEY_POWER).");
                return;
            }

            if (callback != null)
            {
                callback(false, "Could not turn on TV. Enable 'Power On with Mobile' in TV settings, or verify TV MAC.");
            }
        }

        private static void PowerOffInternal(AppConfig cfg, Action<bool, string> callback)
        {
            if (IsLocalConfigured(cfg))
            {
                string err;
                if (SendLocalKeySync(cfg, "KEY_POWER", out err))
                {
                    if (callback != null) callback(true, "Sent TV Power OFF.");
                    return;
                }
            }

            if (IsCloudConfigured(cfg))
            {
                string cloudErr;
                bool ok = SendCloudCommand(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, "main", "switch", "off", null, out cloudErr);
                if (callback != null) callback(ok, ok ? "TV Power OFF sent (Cloud)." : cloudErr);
                return;
            }

            if (callback != null) callback(false, "TV not reachable to turn off.");
        }

        public static void SendKeyAsync(AppConfig cfg, string keyCode, string friendlyLabel, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (cfg == null || !IsLocalConfigured(cfg))
                {
                    if (callback != null) callback(false, "Configure Samsung TV IP first.");
                    return;
                }

                string err;
                bool ok = SendLocalKeySync(cfg, keyCode, out err);
                string label = string.IsNullOrEmpty(friendlyLabel) ? keyCode : friendlyLabel;
                if (callback != null) callback(ok, ok ? ("TV -> " + label) : err);
            });
        }

        public static void ApplyAudioOrInputSourceAsync(AppConfig cfg, string selection, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (cfg == null)
                {
                    if (callback != null) callback(false, "Invalid config.");
                    return;
                }

                string sel = (selection ?? "").Trim();
                if (!string.IsNullOrEmpty(sel))
                {
                    cfg.SamsungTvDefaultSource = sel;
                    ConfigManager.Save(cfg);
                }

                if (string.Equals(sel, "Cycle HDMI (Sky / FireTV / ARC)", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(sel, "HDMI ARC (Stage 360)", StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsLocalConfigured(cfg))
                    {
                        if (callback != null) callback(false, "Configure Samsung TV IP first.");
                        return;
                    }

                    string localErr;
                    bool ok = SendLocalKeySync(cfg, "KEY_HDMI", out localErr);
                    if (callback != null)
                    {
                        callback(ok, ok ? "Cycled TV HDMI (Sky TV <-> Fire TV / ARC)." : localErr);
                    }
                    return;
                }

                if (string.Equals(sel, "Stage 360 + Cycle TV HDMI", StringComparison.OrdinalIgnoreCase))
                {
                    string audioMsg;
                    AudioManager.SwitchAudioForProfile(ConfigManager.ProfileMain, cfg, out audioMsg);

                    if (!IsLocalConfigured(cfg))
                    {
                        if (callback != null) callback(true, "PC -> Stage 360. Configure TV IP for HDMI cycle.");
                        return;
                    }

                    string localErr;
                    bool ok = SendLocalKeySync(cfg, "KEY_HDMI", out localErr);
                    if (callback != null)
                    {
                        callback(ok, ok ? "PC -> Stage 360 & cycled TV HDMI (Sky / FireTV / ARC)." : ("PC -> Stage 360; TV: " + localErr));
                    }
                    return;
                }

                if (string.Equals(sel, "TV Speaker (Auto Select)", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(sel, "TV Speaker <-> ARC (Auto Toggle)", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(sel, "TV Speaker", StringComparison.OrdinalIgnoreCase))
                {
                    bool cloudOk = false;
                    string cloudDetail = "";
                    if (IsCloudConfigured(cfg))
                    {
                        cloudOk = TryCloudSoundOutput(cfg, false, out cloudDetail);
                    }
                    if (cloudOk)
                    {
                        if (callback != null) callback(true, "TV Sound Output -> TV Speaker (" + cloudDetail + ").");
                        return;
                    }

                    if (!IsLocalConfigured(cfg))
                    {
                        if (callback != null) callback(false, !string.IsNullOrEmpty(cloudDetail) ? cloudDetail : "Configure Samsung TV IP first.");
                        return;
                    }

                    string[] keys = new string[] { "KEY_MENU", "KEY_DOWN", "KEY_ENTER", "KEY_ENTER", "KEY_UP", "KEY_ENTER", "KEY_EXIT" };
                    int[] delays = new int[] { 850, 450, 550, 650, 450, 2400, 150 };
                    string seqErr;
                    bool ok = SendLocalKeySequenceSync(cfg, keys, delays, out seqErr);
                    if (callback != null)
                    {
                        callback(ok, ok ? "TV Sound Output -> TV Speaker (scrolled Up 1 + OK)." : seqErr);
                    }
                    return;
                }

                if (string.Equals(sel, "Receiver HDMI-ARC (Auto Select)", StringComparison.OrdinalIgnoreCase))
                {
                    bool cloudOk = false;
                    string cloudDetail = "";
                    if (IsCloudConfigured(cfg))
                    {
                        cloudOk = TryCloudSoundOutput(cfg, true, out cloudDetail);
                    }
                    if (cloudOk)
                    {
                        if (callback != null) callback(true, "TV Sound Output -> Receiver HDMI-ARC (" + cloudDetail + ").");
                        return;
                    }

                    if (!IsLocalConfigured(cfg))
                    {
                        if (callback != null) callback(false, !string.IsNullOrEmpty(cloudDetail) ? cloudDetail : "Configure Samsung TV IP first.");
                        return;
                    }

                    string[] keys = new string[] { "KEY_MENU", "KEY_DOWN", "KEY_ENTER", "KEY_ENTER", "KEY_DOWN", "KEY_ENTER", "KEY_EXIT" };
                    int[] delays = new int[] { 850, 450, 550, 650, 450, 1800, 150 };
                    string seqErr;
                    bool ok = SendLocalKeySequenceSync(cfg, keys, delays, out seqErr);
                    if (callback != null)
                    {
                        callback(ok, ok ? "TV Sound Output -> Receiver (HDMI-ARC) (scrolled Down 1 + OK)." : seqErr);
                    }
                    return;
                }

                if (string.Equals(sel, "Sound Output Menu (TV Speaker / ARC)", StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsLocalConfigured(cfg))
                    {
                        if (callback != null) callback(false, "Configure Samsung TV IP first.");
                        return;
                    }

                    string[] keys = new string[] { "KEY_MENU", "KEY_DOWN", "KEY_ENTER", "KEY_ENTER" };
                    int[] delays = new int[] { 850, 450, 550, 200 };
                    string seqErr;
                    bool ok = SendLocalKeySequenceSync(cfg, keys, delays, out seqErr);
                    if (callback != null)
                    {
                        callback(ok, ok ? "Opened TV Sound Output selector (use Up/Down + OK)." : seqErr);
                    }
                    return;
                }

                if (string.Equals(sel, "Source Menu Bar", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(sel, "Source Menu (Cycle)", StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsLocalConfigured(cfg))
                    {
                        if (callback != null) callback(false, "Set Samsung TV LAN IP for Source button.");
                        return;
                    }
                    string srcErr;
                    bool ok = SendLocalKeySync(cfg, "KEY_SOURCE", out srcErr);
                    if (callback != null) callback(ok, ok ? "Opened TV Source bar (use < OK > to pick)." : srcErr);
                    return;
                }

                if (!IsLocalConfigured(cfg))
                {
                    if (callback != null) callback(false, "Configure Samsung TV first.");
                    return;
                }

                string defErr;
                bool defOk = SendLocalKeySync(cfg, "KEY_HDMI", out defErr);
                if (callback != null) callback(defOk, defOk ? "Cycled TV HDMI (Sky TV <-> Fire TV / ARC)." : defErr);
            });
        }

        private static bool TryCloudSoundOutput(AppConfig cfg, bool arcReceiver, out string detail)
        {
            detail = "";
            SamsungTvStatus dummy = new SamsungTvStatus();
            Dictionary<string, object> mainComp;
            string err;
            FetchCloudStatus(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, dummy, out mainComp, out err);

            string targetSoundFrom = arcReceiver ? "Receiver (HDMI)" : "TV Speaker";
            string[] arcCandidates = new string[] { "Receiver (HDMI)", "HDMI", "HDMI-ARC", "HDMI e-ARC", "External", "Audio Out" };
            string[] tvCandidates = new string[] { "TV Speaker", "Internal", "Speaker" };
            string[] list = arcReceiver ? arcCandidates : tvCandidates;

            // Check samsungvd.soundFrom capability if present in status
            if (mainComp != null && mainComp.ContainsKey("samsungvd.soundFrom") && mainComp["samsungvd.soundFrom"] is Dictionary<string, object>)
            {
                Dictionary<string, object> sf = (Dictionary<string, object>)mainComp["samsungvd.soundFrom"];
                string matched = FindMatchingSupportedValue(sf, arcReceiver ? new string[] { "arc", "hdmi", "receiver", "stage", "soundbar", "optical" } : new string[] { "tv", "speaker", "internal" });
                if (!string.IsNullOrEmpty(matched))
                {
                    targetSoundFrom = matched;
                }

                if (SendCloudCommand(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, "main", "samsungvd.soundFrom", "setSoundFrom", new object[] { targetSoundFrom }, out err) ||
                    SendCloudCommand(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, "main", "samsungvd.soundFrom", "setSoundMode", new object[] { targetSoundFrom }, out err))
                {
                    detail = targetSoundFrom;
                    return true;
                }
            }

            // Check samsungvd.audioInputSource capability if exposed by the model
            if (mainComp != null && mainComp.ContainsKey("samsungvd.audioInputSource") && mainComp["samsungvd.audioInputSource"] is Dictionary<string, object>)
            {
                Dictionary<string, object> ais = (Dictionary<string, object>)mainComp["samsungvd.audioInputSource"];
                string matched = FindMatchingSupportedValue(ais, arcReceiver ? new string[] { "arc", "hdmi", "earc", "receiver" } : new string[] { "tv", "speaker" });
                string arg = !string.IsNullOrEmpty(matched) ? matched : (arcReceiver ? "HDMI" : "TV Speaker");
                if (SendCloudCommand(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, "main", "samsungvd.audioInputSource", "setInputSource", new object[] { arg }, out err))
                {
                    detail = arg;
                    return true;
                }
            }

            // Fallback direct attempts in order
            for (int i = 0; i < list.Length; i++)
            {
                if (SendCloudCommand(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, "main", "samsungvd.soundFrom", "setSoundFrom", new object[] { list[i] }, out err))
                {
                    detail = list[i];
                    return true;
                }
            }

            if (arcReceiver)
            {
                if (SendCloudCommand(cfg.SmartThingsToken, cfg.SmartThingsDeviceId, "main", "mediaInputSource", "setInputSource", new object[] { "HDMI1" }, out err))
                {
                    detail = "HDMI1";
                    return true;
                }
            }

            detail = string.IsNullOrEmpty(err) ? "Sound output capability not exposed cleanly via Cloud" : err;
            return false;
        }

        private static string FindMatchingSupportedValue(Dictionary<string, object> capObj, string[] keywords)
        {
            if (capObj == null || keywords == null) return "";
            foreach (KeyValuePair<string, object> kv in capObj)
            {
                if (!kv.Key.ToLowerInvariant().Contains("supported")) continue;
                Dictionary<string, object> inner = kv.Value as Dictionary<string, object>;
                if (inner == null || !inner.ContainsKey("value")) continue;
                ArrayList arr = inner["value"] as ArrayList;
                if (arr == null) continue;

                for (int k = 0; k < keywords.Length; k++)
                {
                    string kw = keywords[k].ToLowerInvariant();
                    for (int i = 0; i < arr.Count; i++)
                    {
                        string val = Convert.ToString(arr[i]) ?? "";
                        if (val.ToLowerInvariant().Contains(kw))
                        {
                            return val;
                        }
                    }
                }
            }
            return "";
        }

        private static bool FetchCloudStatus(string token, string deviceId, SamsungTvStatus status, out Dictionary<string, object> mainComp, out string error)
        {
            mainComp = null;
            error = "";
            string url = string.Format("{0}/devices/{1}/status", SmartThingsBaseUrl, Uri.EscapeDataString(deviceId.Trim()));
            int code;
            string body;
            if (!SendHttp(url, "GET", null, token.Trim(), CloudTimeoutMs, out code, out body, out error))
            {
                return false;
            }
            if (code < 200 || code >= 300)
            {
                error = string.Format("SmartThings HTTP {0}", code);
                return false;
            }

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = int.MaxValue;
                Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(body);
                if (root == null || !root.ContainsKey("components") || !(root["components"] is Dictionary<string, object>))
                {
                    return false;
                }
                Dictionary<string, object> comps = (Dictionary<string, object>)root["components"];
                if (!comps.ContainsKey("main") || !(comps["main"] is Dictionary<string, object>))
                {
                    return false;
                }
                mainComp = (Dictionary<string, object>)comps["main"];

                string sw = ReadCapabilityValue(mainComp, "switch", "switch");
                if (!string.IsNullOrEmpty(sw))
                {
                    status.PowerState = sw;
                }

                string volStr = ReadCapabilityValue(mainComp, "audioVolume", "volume");
                int volVal;
                if (int.TryParse(volStr, out volVal))
                {
                    status.Volume = volVal;
                }

                string muteStr = ReadCapabilityValue(mainComp, "audioMute", "mute");
                if (!string.IsNullOrEmpty(muteStr))
                {
                    status.IsMuted = string.Equals(muteStr, "muted", StringComparison.OrdinalIgnoreCase);
                }

                string inp = ReadCapabilityValue(mainComp, "samsungvd.mediaInputSource", "inputSource");
                if (string.IsNullOrEmpty(inp))
                {
                    inp = ReadCapabilityValue(mainComp, "mediaInputSource", "inputSource");
                }
                if (!string.IsNullOrEmpty(inp))
                {
                    status.ActiveSource = inp;
                }

                string sf = ReadCapabilityValue(mainComp, "samsungvd.soundFrom", "mode");
                if (string.IsNullOrEmpty(sf))
                {
                    sf = ReadCapabilityValue(mainComp, "samsungvd.soundFrom", "soundFrom");
                }
                if (string.IsNullOrEmpty(sf))
                {
                    sf = ReadCapabilityValue(mainComp, "samsungvd.audioInputSource", "inputSource");
                }
                if (!string.IsNullOrEmpty(sf))
                {
                    status.AudioOutputMode = sf;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = "Cloud status error: " + ex.Message;
                return false;
            }
        }

        private static string ReadCapabilityValue(Dictionary<string, object> mainComp, string capName, string attrName)
        {
            if (mainComp == null || !mainComp.ContainsKey(capName)) return "";
            Dictionary<string, object> cap = mainComp[capName] as Dictionary<string, object>;
            if (cap == null || !cap.ContainsKey(attrName)) return "";
            Dictionary<string, object> attr = cap[attrName] as Dictionary<string, object>;
            if (attr == null || !attr.ContainsKey("value") || attr["value"] == null) return "";
            return Convert.ToString(attr["value"]) ?? "";
        }

        private static bool SendCloudCommand(string token, string deviceId, string component, string capability, string command, object[] arguments, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(deviceId))
            {
                error = "SmartThings Cloud not configured.";
                return false;
            }

            Dictionary<string, object> cmdObj = new Dictionary<string, object>();
            cmdObj["component"] = component;
            cmdObj["capability"] = capability;
            cmdObj["command"] = command;
            if (arguments != null && arguments.Length > 0)
            {
                cmdObj["arguments"] = arguments;
            }

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["commands"] = new object[] { cmdObj };

            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(payload);
            string url = string.Format("{0}/devices/{1}/commands", SmartThingsBaseUrl, Uri.EscapeDataString(deviceId.Trim()));

            int code;
            string respBody;
            if (!SendHttp(url, "POST", json, token.Trim(), CloudTimeoutMs, out code, out respBody, out error))
            {
                return false;
            }
            if (code >= 200 && code < 300)
            {
                return true;
            }
            error = string.Format("SmartThings HTTP {0}", code);
            return false;
        }

        private static bool ProbeLocalTvRest(string ip, out string tvName, out string powerState, out string macAddress)
        {
            tvName = "";
            powerState = "";
            macAddress = "";
            if (string.IsNullOrEmpty(ip)) return false;

            string url = string.Format("http://{0}:8001/api/v2/", ip.Trim());
            int code;
            string body;
            string err;
            if (!SendHttp(url, "GET", null, null, 1200, out code, out body, out err) || code != 200 || string.IsNullOrEmpty(body))
            {
                return false;
            }

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(body);
                if (root != null && root.ContainsKey("device") && root["device"] is Dictionary<string, object>)
                {
                    Dictionary<string, object> dev = (Dictionary<string, object>)root["device"];
                    if (dev.ContainsKey("name"))
                    {
                        tvName = Convert.ToString(dev["name"]) ?? "";
                    }
                    if (dev.ContainsKey("PowerState"))
                    {
                        powerState = Convert.ToString(dev["PowerState"]) ?? "";
                    }
                    if (dev.ContainsKey("wifiMac"))
                    {
                        macAddress = Convert.ToString(dev["wifiMac"]) ?? "";
                    }
                    else if (dev.ContainsKey("mac"))
                    {
                        macAddress = Convert.ToString(dev["mac"]) ?? "";
                    }
                    return true;
                }
            }
            catch
            {
            }

            return body.IndexOf("samsung", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   body.IndexOf("TokenAuthSupport", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ProbeLocalTvRest(string ip, out string tvName, out string powerState)
        {
            string dummyMac;
            return ProbeLocalTvRest(ip, out tvName, out powerState, out dummyMac);
        }

        private static bool SendLocalKeySync(AppConfig cfg, string keyCode, out string error)
        {
            if (string.IsNullOrEmpty(keyCode))
            {
                error = "Empty key code.";
                return false;
            }
            return SendLocalKeySequenceSync(cfg, new string[] { keyCode }, new int[] { 100 }, out error);
        }

        private static bool SendLocalKeySequenceSync(AppConfig cfg, string[] keyCodes, int[] delaysMs, out string error)
        {
            error = "";
            if (cfg == null || string.IsNullOrEmpty(cfg.SamsungTvIp))
            {
                error = "Samsung TV IP not set.";
                return false;
            }

            string ip = cfg.SamsungTvIp.Trim();
            int port = cfg.SamsungTvPort > 0 ? cfg.SamsungTvPort : 8002;
            bool useSsl = (port == 8002);
            int waitMs = string.IsNullOrEmpty(cfg.SamsungTvToken) ? 12000 : 3500;

            string newToken;
            bool ok = SendWebSocketSession(ip, port, useSsl, cfg.SamsungTvToken, keyCodes, delaysMs, waitMs, out newToken, out error);
            if (!ok && port == 8002)
            {
                string fbToken;
                string fbErr;
                if (SendWebSocketSession(ip, 8001, false, cfg.SamsungTvToken, keyCodes, delaysMs, waitMs, out fbToken, out fbErr))
                {
                    ok = true;
                    newToken = fbToken;
                    error = "";
                }
            }

            if (ok && !string.IsNullOrEmpty(newToken) && !string.Equals(newToken, cfg.SamsungTvToken, StringComparison.Ordinal))
            {
                cfg.SamsungTvToken = newToken;
                ConfigManager.Save(cfg);
            }

            return ok;
        }

        private static bool ConnectWebSocketStream(
            string ip,
            int port,
            bool useSsl,
            int receiveTimeoutMs,
            out TcpClient client,
            out Stream stream,
            out string error)
        {
            client = null;
            stream = null;
            error = "";

            if (!useSsl)
            {
                TcpClient plainClient = null;
                try
                {
                    plainClient = new TcpClient();
                    IAsyncResult ar = plainClient.BeginConnect(ip, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(2000, false))
                    {
                        plainClient.Close();
                        error = string.Format("Samsung TV {0}:{1} timed out (TV off or standby).", ip, port);
                        return false;
                    }
                    plainClient.EndConnect(ar);
                    plainClient.ReceiveTimeout = receiveTimeoutMs;
                    plainClient.SendTimeout = 2500;
                    client = plainClient;
                    stream = plainClient.GetStream();
                    return true;
                }
                catch (Exception ex)
                {
                    if (plainClient != null)
                    {
                        try { plainClient.Close(); } catch { }
                    }
                    error = ex.InnerException != null ? (ex.Message + " (" + ex.InnerException.Message + ")") : ex.Message;
                    return false;
                }
            }

            SslProtocols[] protoAttempts = new SslProtocols[]
            {
                (SslProtocols)3072,
                (SslProtocols)3072,
                (SslProtocols)(3072 | 768 | 192),
                SslProtocols.None,
                (SslProtocols)192
            };
            string[] hostAttempts = new string[]
            {
                ip,
                "",
                "",
                "",
                ""
            };

            string lastErr = "";
            for (int i = 0; i < protoAttempts.Length; i++)
            {
                TcpClient attemptClient = null;
                SslStream attemptSsl = null;
                try
                {
                    attemptClient = new TcpClient();
                    IAsyncResult ar = attemptClient.BeginConnect(ip, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(2000, false))
                    {
                        attemptClient.Close();
                        error = string.Format("Samsung TV {0}:{1} timed out (TV off or standby).", ip, port);
                        return false;
                    }
                    attemptClient.EndConnect(ar);
                    attemptClient.ReceiveTimeout = receiveTimeoutMs;
                    attemptClient.SendTimeout = 2500;

                    attemptSsl = new SslStream(
                        attemptClient.GetStream(),
                        false,
                        delegate(object s, X509Certificate cert, X509Chain chain, SslPolicyErrors errs) { return true; });
                    attemptSsl.AuthenticateAsClient(hostAttempts[i], null, protoAttempts[i], false);

                    client = attemptClient;
                    stream = attemptSsl;
                    return true;
                }
                catch (Exception ex)
                {
                    lastErr = ex.InnerException != null ? (ex.Message + " (" + ex.InnerException.Message + ")") : ex.Message;
                    if (attemptSsl != null)
                    {
                        try { attemptSsl.Close(); } catch { }
                    }
                    if (attemptClient != null)
                    {
                        try { attemptClient.Close(); } catch { }
                    }
                    if (ex is SocketException)
                    {
                        error = lastErr;
                        return false;
                    }
                }
            }

            error = string.IsNullOrEmpty(lastErr) ? "TLS handshake with Samsung TV failed." : lastErr;
            return false;
        }

        private static bool SendWebSocketSession(
            string ip,
            int port,
            bool useSsl,
            string existingToken,
            string[] keyCodes,
            int[] delaysMs,
            int connectWaitMs,
            out string returnedToken,
            out string error)
        {
            returnedToken = "";
            error = "";
            TcpClient client = null;
            Stream stream = null;

            try
            {
                if (!ConnectWebSocketStream(ip, port, useSsl, connectWaitMs, out client, out stream, out error))
                {
                    return false;
                }

                string b64Name = Convert.ToBase64String(Encoding.UTF8.GetBytes("GamingRigController"));
                string path = "/api/v2/channels/samsung.remote.control?name=" + Uri.EscapeDataString(b64Name);
                if (!string.IsNullOrEmpty(existingToken) && !string.Equals(existingToken, "LOCAL_OK", StringComparison.Ordinal))
                {
                    path += "&token=" + Uri.EscapeDataString(existingToken.Trim());
                }

                string wsKey = Convert.ToBase64String(Guid.NewGuid().ToByteArray());
                string reqHeaders = string.Format(
                    "GET {0} HTTP/1.1\r\nHost: {1}:{2}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: {3}\r\nSec-WebSocket-Version: 13\r\n\r\n",
                    path, ip, port, wsKey);
                byte[] headerBytes = Encoding.ASCII.GetBytes(reqHeaders);
                stream.Write(headerBytes, 0, headerBytes.Length);
                stream.Flush();

                string respHeaders = ReadHttpUpgradeHeaders(stream);
                if (respHeaders.IndexOf("101", StringComparison.Ordinal) < 0)
                {
                    error = "TV rejected WebSocket upgrade (" + respHeaders.Split('\n')[0].Trim() + ").";
                    return false;
                }

                DateTime waitEnd = DateTime.UtcNow.AddMilliseconds(connectWaitMs);
                bool channelReady = false;
                while (DateTime.UtcNow < waitEnd)
                {
                    string frameText = ReadWebSocketTextFrame(stream);
                    if (frameText == null)
                    {
                        break;
                    }
                    if (frameText.Length == 0)
                    {
                        continue;
                    }

                    if (frameText.IndexOf("ms.channel.unauthorized", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        error = "TV rejected connection. Click 'Allow' on Samsung TV screen, then Pair again.";
                        return false;
                    }
                    if (frameText.IndexOf("ms.channel.timeOut", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        error = "TV authorization prompt timed out. Click Pair and accept on TV.";
                        return false;
                    }
                    if (frameText.IndexOf("ms.channel.connect", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        returnedToken = ExtractTokenFromConnectJson(frameText);
                        channelReady = true;
                        break;
                    }
                }

                if (!channelReady)
                {
                    error = "Samsung TV did not complete pairing handshake (check TV Allow prompt).";
                    return false;
                }

                if (keyCodes != null && keyCodes.Length > 0)
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    for (int k = 0; k < keyCodes.Length; k++)
                    {
                        string keyCode = keyCodes[k];
                        if (string.IsNullOrEmpty(keyCode))
                        {
                            continue;
                        }

                        Dictionary<string, object> p = new Dictionary<string, object>();
                        p["Cmd"] = "Click";
                        p["DataOfCmd"] = keyCode;
                        p["Option"] = "false";
                        p["TypeOfRemote"] = "SendRemoteKey";

                        Dictionary<string, object> cmd = new Dictionary<string, object>();
                        cmd["method"] = "ms.remote.control";
                        cmd["params"] = p;

                        string jsonCmd = ser.Serialize(cmd);
                        WriteWebSocketMaskedFrame(stream, 0x81, Encoding.UTF8.GetBytes(jsonCmd));
                        stream.Flush();

                        int waitKeyMs = (delaysMs != null && k < delaysMs.Length && delaysMs[k] > 0) ? delaysMs[k] : 100;
                        Thread.Sleep(waitKeyMs);
                    }
                }

                try
                {
                    WriteWebSocketMaskedFrame(stream, 0x88, new byte[0]);
                    stream.Flush();
                }
                catch
                {
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.InnerException != null ? (ex.Message + " (" + ex.InnerException.Message + ")") : ex.Message;
                return false;
            }
            finally
            {
                if (stream != null)
                {
                    try { stream.Close(); } catch { }
                }
                if (client != null)
                {
                    try { client.Close(); } catch { }
                }
            }
        }

        private static string ExtractTokenFromConnectJson(string json)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(json);
                if (root != null && root.ContainsKey("data") && root["data"] is Dictionary<string, object>)
                {
                    Dictionary<string, object> data = (Dictionary<string, object>)root["data"];
                    if (data.ContainsKey("token") && data["token"] != null)
                    {
                        return Convert.ToString(data["token"]) ?? "";
                    }
                }
            }
            catch
            {
            }
            return "";
        }

        private static string ReadHttpUpgradeHeaders(Stream stream)
        {
            List<byte> buf = new List<byte>();
            while (buf.Count < 8192)
            {
                int b = stream.ReadByte();
                if (b < 0) break;
                buf.Add((byte)b);
                int n = buf.Count;
                if (n >= 4 && buf[n - 4] == 13 && buf[n - 3] == 10 && buf[n - 2] == 13 && buf[n - 1] == 10)
                {
                    break;
                }
            }
            return Encoding.ASCII.GetString(buf.ToArray());
        }

        private static string ReadWebSocketTextFrame(Stream stream)
        {
            int b1 = stream.ReadByte();
            if (b1 < 0) return null;
            int b2 = stream.ReadByte();
            if (b2 < 0) return null;

            int opcode = b1 & 0x0F;
            bool masked = (b2 & 0x80) != 0;
            long len = b2 & 0x7F;

            if (len == 126)
            {
                byte[] ext = ReadExactBytes(stream, 2);
                if (ext == null) return null;
                len = ((int)ext[0] << 8) | ext[1];
            }
            else if (len == 127)
            {
                byte[] ext = ReadExactBytes(stream, 8);
                if (ext == null) return null;
                len = 0;
                for (int i = 0; i < 8; i++)
                {
                    len = (len << 8) | ext[i];
                }
            }

            if (len > 1048576 || len < 0) return null;

            byte[] mask = null;
            if (masked)
            {
                mask = ReadExactBytes(stream, 4);
                if (mask == null) return null;
            }

            byte[] payload = len > 0 ? ReadExactBytes(stream, (int)len) : new byte[0];
            if (payload == null) return null;

            if (masked && mask != null)
            {
                for (int i = 0; i < payload.Length; i++)
                {
                    payload[i] = (byte)(payload[i] ^ mask[i % 4]);
                }
            }

            if (opcode == 0x8) return null;
            if (opcode == 0x9)
            {
                WriteWebSocketMaskedFrame(stream, 0x8A, payload);
                return "";
            }
            if (opcode == 0xA) return "";

            return Encoding.UTF8.GetString(payload);
        }

        private static byte[] ReadExactBytes(Stream stream, int count)
        {
            byte[] data = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(data, offset, count - offset);
                if (read <= 0) return null;
                offset += read;
            }
            return data;
        }

        private static void WriteWebSocketMaskedFrame(Stream stream, byte firstByte, byte[] payload)
        {
            List<byte> frame = new List<byte>();
            frame.Add(firstByte);

            int len = payload != null ? payload.Length : 0;
            if (len < 126)
            {
                frame.Add((byte)(0x80 | len));
            }
            else if (len <= 65535)
            {
                frame.Add((byte)(0x80 | 126));
                frame.Add((byte)((len >> 8) & 0xFF));
                frame.Add((byte)(len & 0xFF));
            }
            else
            {
                frame.Add((byte)(0x80 | 127));
                long l64 = len;
                for (int i = 7; i >= 0; i--)
                {
                    frame.Add((byte)((l64 >> (i * 8)) & 0xFF));
                }
            }

            byte[] mask = Guid.NewGuid().ToByteArray();
            frame.Add(mask[0]);
            frame.Add(mask[1]);
            frame.Add(mask[2]);
            frame.Add(mask[3]);

            for (int i = 0; i < len; i++)
            {
                frame.Add((byte)(payload[i] ^ mask[i % 4]));
            }

            byte[] raw = frame.ToArray();
            stream.Write(raw, 0, raw.Length);
        }

        private static bool TryUpnpGetVolume(string ip, out int volume)
        {
            volume = -1;
            if (string.IsNullOrEmpty(ip)) return false;

            string soap =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                "<s:Body><u:GetVolume xmlns:u=\"urn:schemas-upnp-org:service:RenderingControl:1\">" +
                "<InstanceID>0</InstanceID><Channel>Master</Channel></u:GetVolume></s:Body></s:Envelope>";

            string resp = SendUpnpSoap(ip, "GetVolume", soap);
            if (string.IsNullOrEmpty(resp)) return false;

            string open = "<CurrentVolume>";
            string close = "</CurrentVolume>";
            int i1 = resp.IndexOf(open, StringComparison.OrdinalIgnoreCase);
            int i2 = i1 >= 0 ? resp.IndexOf(close, i1 + open.Length, StringComparison.OrdinalIgnoreCase) : -1;
            if (i1 >= 0 && i2 > i1)
            {
                string val = resp.Substring(i1 + open.Length, i2 - (i1 + open.Length)).Trim();
                int v;
                if (int.TryParse(val, out v))
                {
                    volume = Math.Max(0, Math.Min(100, v));
                    return true;
                }
            }
            return false;
        }

        private static bool TryUpnpStepVolume(string ip, int delta)
        {
            int cur;
            if (!TryUpnpGetVolume(ip, out cur)) return false;
            int next = Math.Max(0, Math.Min(100, cur + delta));
            string soap = string.Format(
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                "<s:Body><u:SetVolume xmlns:u=\"urn:schemas-upnp-org:service:RenderingControl:1\">" +
                "<InstanceID>0</InstanceID><Channel>Master</Channel><DesiredVolume>{0}</DesiredVolume></u:SetVolume></s:Body></s:Envelope>",
                next);
            string resp = SendUpnpSoap(ip, "SetVolume", soap);
            return !string.IsNullOrEmpty(resp);
        }

        private static string SendUpnpSoap(string ip, string action, string soapXml)
        {
            try
            {
                string url = string.Format("http://{0}:9197/upnp/control/RenderingControl1", ip);
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.Timeout = 700;
                req.ReadWriteTimeout = 700;
                req.ContentType = "text/xml; charset=\"utf-8\"";
                req.Headers.Add("SOAPACTION", "\"urn:schemas-upnp-org:service:RenderingControl:1#" + action + "\"");

                byte[] bytes = Encoding.UTF8.GetBytes(soapXml);
                req.ContentLength = bytes.Length;
                using (Stream rs = req.GetRequestStream())
                {
                    rs.Write(bytes, 0, bytes.Length);
                }
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                {
                    if (s != null)
                    {
                        using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                        {
                            return sr.ReadToEnd();
                        }
                    }
                }
            }
            catch
            {
            }
            return "";
        }

        private static bool IsTcpPortOpen(string ip, int port, int timeoutMs)
        {
            TcpClient tcp = null;
            try
            {
                tcp = new TcpClient();
                IAsyncResult ar = tcp.BeginConnect(ip, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs, false)) return false;
                tcp.EndConnect(ar);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (tcp != null)
                {
                    try { tcp.Close(); } catch { }
                }
            }
        }

        private static bool SendHttp(
            string url,
            string method,
            string jsonBody,
            string bearerToken,
            int timeoutMs,
            out int statusCode,
            out string responseBody,
            out string error)
        {
            statusCode = 0;
            responseBody = "";
            error = "";
            EnsureTls12();

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = method;
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                if (!string.IsNullOrEmpty(bearerToken))
                {
                    req.Headers.Add("Authorization", "Bearer " + bearerToken);
                }

                if (jsonBody != null)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(jsonBody);
                    req.ContentType = "application/json";
                    req.ContentLength = bytes.Length;
                    using (Stream rs = req.GetRequestStream())
                    {
                        rs.Write(bytes, 0, bytes.Length);
                    }
                }

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    statusCode = (int)resp.StatusCode;
                    using (Stream s = resp.GetResponseStream())
                    {
                        if (s != null)
                        {
                            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                            {
                                responseBody = sr.ReadToEnd();
                            }
                        }
                    }
                }
                return true;
            }
            catch (WebException wex)
            {
                if (wex.Response is HttpWebResponse)
                {
                    HttpWebResponse errResp = (HttpWebResponse)wex.Response;
                    statusCode = (int)errResp.StatusCode;
                }
                error = wex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = ex.InnerException != null ? (ex.Message + " (" + ex.InnerException.Message + ")") : ex.Message;
                return false;
            }
        }

        private static byte[] BuildMdnsPtrQuery(string serviceName, bool unicastResponse)
        {
            List<byte> pkt = new List<byte>();
            pkt.AddRange(new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 });

            string[] labels = serviceName.Split('.');
            for (int i = 0; i < labels.Length; i++)
            {
                byte[] labelBytes = Encoding.ASCII.GetBytes(labels[i]);
                pkt.Add((byte)labelBytes.Length);
                pkt.AddRange(labelBytes);
            }
            pkt.Add(0x00);
            pkt.Add(0x00);
            pkt.Add(0x0C);
            pkt.Add((byte)(unicastResponse ? 0x80 : 0x00));
            pkt.Add(0x01);

            return pkt.ToArray();
        }

        private static List<IPAddress> GetLocalIpv4Addresses()
        {
            List<IPAddress> list = new List<IPAddress>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    string descLower = (nic.Description ?? "").ToLowerInvariant();
                    string nameLower = (nic.Name ?? "").ToLowerInvariant();
                    if (descLower.Contains("hyper-v") || descLower.Contains("virtualbox") ||
                        descLower.Contains("vmware") || nameLower.Contains("vethernet") ||
                        nameLower.Contains("wsl")) continue;

                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props == null) continue;

                    UnicastIPAddressInformationCollection addrs = props.UnicastAddresses;
                    for (int j = 0; j < addrs.Count; j++)
                    {
                        IPAddress addr = addrs[j].Address;
                        if (addr.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr))
                        {
                            byte[] b = addr.GetAddressBytes();
                            if (b[0] == 169 && b[1] == 254) continue;
                            list.Add(addr);
                        }
                    }
                }
            }
            catch
            {
            }
            return list;
        }
    }
}
