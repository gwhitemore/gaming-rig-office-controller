using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace GamingRigController
{
    public class NanoleafStatus
    {
        public bool Reachable { get; set; }
        public bool IsOn { get; set; }
        public int Brightness { get; set; }
        public int Hue { get; set; }
        public int Sat { get; set; }
        public int ColorTemp { get; set; }
        public string ColorMode { get; set; }
        public string SelectedEffect { get; set; }
        public List<string> Effects { get; set; }
        public string Message { get; set; }

        public NanoleafStatus()
        {
            Brightness = 100;
            Hue = 180;
            Sat = 100;
            ColorTemp = 4000;
            ColorMode = "";
            SelectedEffect = "";
            Effects = new List<string>();
            Message = "Not configured";
        }
    }

    public class NanoleafThemeSnapshot
    {
        public bool Reachable { get; set; }
        public bool IsOn { get; set; }
        public int Brightness { get; set; }
        public string ColorMode { get; set; }
        public string SelectedEffect { get; set; }
        public string AnimType { get; set; }
        public List<Color> Palette { get; set; }
        public double SuggestedCycleSeconds { get; set; }
        public string Message { get; set; }

        public NanoleafThemeSnapshot()
        {
            Brightness = 100;
            ColorMode = "";
            SelectedEffect = "";
            AnimType = "";
            Palette = new List<Color>();
            SuggestedCycleSeconds = 8.0;
            Message = "";
        }
    }

    public static class NanoleafClient
    {
        private const int TimeoutMs = 2500;

        public static bool IsConfigured(AppConfig cfg)
        {
            return cfg != null && !string.IsNullOrEmpty(cfg.NanoleafIp) && !string.IsNullOrEmpty(cfg.NanoleafToken);
        }

        public static bool PairDevice(string ip, int port, out string token, out string error)
        {
            token = "";
            error = "";

            if (string.IsNullOrEmpty(ip))
            {
                error = "Enter Nanoleaf IP address first.";
                return false;
            }

            string url = string.Format("http://{0}:{1}/api/v1/new", ip.Trim(), port > 0 ? port : 16021);
            string respBody;
            int statusCode;
            if (!SendRequest(url, "POST", "", out statusCode, out respBody, out error))
            {
                return false;
            }

            if (statusCode == 200 || statusCode == 201)
            {
                try
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> obj = ser.Deserialize<Dictionary<string, object>>(respBody);
                    if (obj != null && obj.ContainsKey("auth_token"))
                    {
                        token = Convert.ToString(obj["auth_token"]);
                        return !string.IsNullOrEmpty(token);
                    }
                }
                catch (Exception ex)
                {
                    error = "Invalid Nanoleaf pairing JSON: " + ex.Message;
                    return false;
                }
            }

            error = string.Format("HTTP {0}. Hold Nanoleaf power button 5-7s until LED flashes, then click Pair.", statusCode);
            return false;
        }

        public static NanoleafStatus GetStatus(AppConfig cfg)
        {
            NanoleafStatus st = new NanoleafStatus();
            if (!IsConfigured(cfg))
            {
                st.Message = string.IsNullOrEmpty(cfg != null ? cfg.NanoleafIp : "") ? "Enter IP & Pair" : "Click Pair";
                return st;
            }

            string url = BuildBaseUrl(cfg) + "/";
            string respBody;
            int statusCode;
            string err;
            if (!SendRequest(url, "GET", null, out statusCode, out respBody, out err))
            {
                st.Message = err;
                return st;
            }

            if (statusCode != 200)
            {
                st.Message = string.Format("HTTP {0}", statusCode);
                return st;
            }

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(respBody);
                if (root != null)
                {
                    st.Reachable = true;
                    st.Message = "Connected";

                    if (root.ContainsKey("state") && root["state"] is Dictionary<string, object>)
                    {
                        Dictionary<string, object> state = (Dictionary<string, object>)root["state"];
                        if (state.ContainsKey("on") && state["on"] is Dictionary<string, object>)
                        {
                            Dictionary<string, object> onObj = (Dictionary<string, object>)state["on"];
                            if (onObj.ContainsKey("value"))
                            {
                                st.IsOn = Convert.ToBoolean(onObj["value"]);
                            }
                        }
                        if (state.ContainsKey("brightness") && state["brightness"] is Dictionary<string, object>)
                        {
                            Dictionary<string, object> brObj = (Dictionary<string, object>)state["brightness"];
                            if (brObj.ContainsKey("value"))
                            {
                                st.Brightness = Convert.ToInt32(brObj["value"]);
                            }
                        }
                        if (state.ContainsKey("hue") && state["hue"] is Dictionary<string, object>)
                        {
                            Dictionary<string, object> hueObj = (Dictionary<string, object>)state["hue"];
                            if (hueObj.ContainsKey("value"))
                            {
                                st.Hue = Convert.ToInt32(hueObj["value"]);
                            }
                        }
                        if (state.ContainsKey("sat") && state["sat"] is Dictionary<string, object>)
                        {
                            Dictionary<string, object> satObj = (Dictionary<string, object>)state["sat"];
                            if (satObj.ContainsKey("value"))
                            {
                                st.Sat = Convert.ToInt32(satObj["value"]);
                            }
                        }
                        if (state.ContainsKey("ct") && state["ct"] is Dictionary<string, object>)
                        {
                            Dictionary<string, object> ctObj = (Dictionary<string, object>)state["ct"];
                            if (ctObj.ContainsKey("value"))
                            {
                                st.ColorTemp = Convert.ToInt32(ctObj["value"]);
                            }
                        }
                        if (state.ContainsKey("colorMode"))
                        {
                            st.ColorMode = Convert.ToString(state["colorMode"]) ?? "";
                        }
                    }

                    if (root.ContainsKey("effects") && root["effects"] is Dictionary<string, object>)
                    {
                        Dictionary<string, object> eff = (Dictionary<string, object>)root["effects"];
                        if (eff.ContainsKey("select"))
                        {
                            st.SelectedEffect = Convert.ToString(eff["select"]) ?? "";
                        }
                        if (eff.ContainsKey("effectsList") && eff["effectsList"] is System.Collections.ArrayList)
                        {
                            System.Collections.ArrayList list = (System.Collections.ArrayList)eff["effectsList"];
                            for (int i = 0; i < list.Count; i++)
                            {
                                string s = Convert.ToString(list[i]);
                                if (!string.IsNullOrEmpty(s))
                                {
                                    st.Effects.Add(s);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                st.Message = "Parse error: " + ex.Message;
            }

            return st;
        }

        public static NanoleafThemeSnapshot GetLiveThemeSnapshot(
            AppConfig cfg,
            ref string cachedEffectName,
            ref List<Color> cachedPalette,
            ref string cachedAnimType,
            ref double cachedCycleSec,
            ref DateTime lastPaletteFetchUtc)
        {
            NanoleafThemeSnapshot snap = new NanoleafThemeSnapshot();
            NanoleafStatus st = GetStatus(cfg);
            snap.Reachable = st.Reachable;
            snap.IsOn = st.IsOn;
            snap.Brightness = st.Brightness;
            snap.ColorMode = st.ColorMode ?? "";
            snap.SelectedEffect = st.SelectedEffect ?? "";
            snap.Message = st.Message;

            if (!st.Reachable)
            {
                return snap;
            }

            string modeLower = (st.ColorMode ?? "").Trim().ToLowerInvariant();
            string effName = (st.SelectedEffect ?? "").Trim();

            // Case 1: Color Temperature (white light)
            if (modeLower == "ct")
            {
                Color ctCol = KelvinToRgb(st.ColorTemp > 0 ? st.ColorTemp : 4000);
                snap.Palette.Add(ctCol);
                snap.AnimType = "ct";
                return snap;
            }

            // Case 2: Solid HSV color (or *Solid* effect)
            if (modeLower == "hs" ||
                string.IsNullOrEmpty(effName) ||
                string.Equals(effName, "*Solid*", StringComparison.OrdinalIgnoreCase))
            {
                Color hsCol = HsvToRgb(st.Hue, st.Sat, 100);
                snap.Palette.Add(hsCol);
                snap.AnimType = "solid";
                return snap;
            }

            // Case 3: Dynamic/Effect Scene — fetch & cache the scene's palette from Nanoleaf
            bool cacheValid =
                cachedPalette != null &&
                cachedPalette.Count > 0 &&
                string.Equals(cachedEffectName, effName, StringComparison.OrdinalIgnoreCase) &&
                (DateTime.UtcNow - lastPaletteFetchUtc).TotalSeconds < 25.0;

            if (!cacheValid)
            {
                List<Color> fetchedPalette;
                string animType;
                double cycleSec;
                if (TryFetchEffectPalette(cfg, effName, out fetchedPalette, out animType, out cycleSec) &&
                    fetchedPalette != null && fetchedPalette.Count > 0)
                {
                    cachedEffectName = effName;
                    cachedPalette = fetchedPalette;
                    cachedAnimType = animType;
                    cachedCycleSec = cycleSec;
                    lastPaletteFetchUtc = DateTime.UtcNow;
                }
            }

            if (cachedPalette != null && cachedPalette.Count > 0 &&
                string.Equals(cachedEffectName, effName, StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < cachedPalette.Count; i++)
                {
                    snap.Palette.Add(cachedPalette[i]);
                }
                snap.AnimType = cachedAnimType ?? "effect";
                snap.SuggestedCycleSeconds = cachedCycleSec > 1.0 ? cachedCycleSec : 8.0;
            }
            else
            {
                // Graceful fallback for *ExtControl* / *Dynamic* / rhythm modes
                Color fallbackCol = HsvToRgb(st.Hue, st.Sat > 0 ? st.Sat : 80, 100);
                snap.Palette.Add(fallbackCol);
                snap.AnimType = "fallback";
            }

            return snap;
        }

        public static bool TryFetchEffectPalette(
            AppConfig cfg,
            string effectName,
            out List<Color> palette,
            out string animType,
            out double suggestedCycleSeconds)
        {
            palette = new List<Color>();
            animType = "effect";
            suggestedCycleSeconds = 8.0;

            if (!IsConfigured(cfg) || string.IsNullOrEmpty(effectName))
            {
                return false;
            }

            // Special internal Nanoleaf markers (*Solid*, *ExtControl*, *Dynamic*) do not respond to command:request
            if (effectName.StartsWith("*") && effectName.EndsWith("*"))
            {
                return false;
            }

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> writeObj = new Dictionary<string, object>();
                writeObj["command"] = "request";
                writeObj["animName"] = effectName;
                Dictionary<string, object> reqObj = new Dictionary<string, object>();
                reqObj["write"] = writeObj;

                string body = ser.Serialize(reqObj);
                string url = BuildBaseUrl(cfg) + "/effects";
                int statusCode;
                string respBody;
                string err;
                if (!SendRequest(url, "PUT", body, out statusCode, out respBody, out err) || statusCode < 200 || statusCode >= 300)
                {
                    return false;
                }

                Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(respBody);
                if (root == null)
                {
                    return false;
                }

                if (root.ContainsKey("animType"))
                {
                    animType = Convert.ToString(root["animType"]) ?? "effect";
                }

                // Estimate a pleasant cycle duration from transTime if provided (values are in 0.1s units)
                if (root.ContainsKey("transTime") && root["transTime"] is Dictionary<string, object>)
                {
                    Dictionary<string, object> tt = (Dictionary<string, object>)root["transTime"];
                    int minT = tt.ContainsKey("minValue") ? Convert.ToInt32(tt["minValue"]) : 20;
                    int maxT = tt.ContainsKey("maxValue") ? Convert.ToInt32(tt["maxValue"]) : 40;
                    double avgSec = Math.Max(0.8, ((minT + maxT) * 0.5) / 10.0);
                    suggestedCycleSeconds = Math.Max(3.5, Math.Min(18.0, avgSec * 2.5));
                }

                // Primary source: Nanoleaf palette array [{ hue, saturation, brightness, probability }]
                if (root.ContainsKey("palette") && root["palette"] is ArrayList)
                {
                    ArrayList arr = (ArrayList)root["palette"];
                    for (int i = 0; i < arr.Count; i++)
                    {
                        Dictionary<string, object> item = arr[i] as Dictionary<string, object>;
                        if (item == null) continue;

                        int h = item.ContainsKey("hue") ? Convert.ToInt32(item["hue"]) : 0;
                        int s = item.ContainsKey("saturation") ? Convert.ToInt32(item["saturation"]) : 100;
                        int b = item.ContainsKey("brightness") ? Convert.ToInt32(item["brightness"]) : 100;

                        // Keep very dark/black palette stops only if all stops are dark; otherwise keep vibrant stops
                        Color col = HsvToRgb(h, s, Math.Max(12, b));
                        if (b > 0 || arr.Count == 1)
                        {
                            palette.Add(col);
                        }
                    }
                }

                // Fallback source: Custom/Static animData ("<numPanels> <panelId> <numFrames> <R> <G> <B> <W> <T> ...")
                if (palette.Count == 0 && root.ContainsKey("animData"))
                {
                    string animData = Convert.ToString(root["animData"]);
                    if (!string.IsNullOrEmpty(animData))
                    {
                        ExtractColorsFromAnimData(animData, palette);
                    }
                }

                return palette.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        private static void ExtractColorsFromAnimData(string animData, List<Color> outColors)
        {
            try
            {
                string[] toks = animData.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (toks.Length < 8) return;

                int idx = 0;
                int numPanels;
                if (!int.TryParse(toks[idx++], out numPanels) || numPanels <= 0) return;

                for (int p = 0; p < numPanels && idx + 1 < toks.Length && outColors.Count < 8; p++)
                {
                    idx++; // panelId
                    int numFrames;
                    if (!int.TryParse(toks[idx++], out numFrames) || numFrames <= 0) break;

                    for (int f = 0; f < numFrames && idx + 4 < toks.Length; f++)
                    {
                        int r, g, b;
                        int.TryParse(toks[idx], out r);
                        int.TryParse(toks[idx + 1], out g);
                        int.TryParse(toks[idx + 2], out b);
                        idx += 5; // R G B W T

                        if (r + g + b < 18) continue;
                        Color c = Color.FromArgb(
                            Math.Max(0, Math.Min(255, r)),
                            Math.Max(0, Math.Min(255, g)),
                            Math.Max(0, Math.Min(255, b)));

                        bool duplicate = false;
                        for (int k = 0; k < outColors.Count; k++)
                        {
                            int dist = Math.Abs(outColors[k].R - c.R) + Math.Abs(outColors[k].G - c.G) + Math.Abs(outColors[k].B - c.B);
                            if (dist < 42)
                            {
                                duplicate = true;
                                break;
                            }
                        }
                        if (!duplicate && outColors.Count < 8)
                        {
                            outColors.Add(c);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static Color HsvToRgb(int hue360, int sat100, int val100)
        {
            double h = ((hue360 % 360) + 360) % 360;
            double s = Math.Max(0.0, Math.Min(1.0, sat100 / 100.0));
            double v = Math.Max(0.0, Math.Min(1.0, val100 / 100.0));

            double c = v * s;
            double x = c * (1.0 - Math.Abs(((h / 60.0) % 2.0) - 1.0));
            double m = v - c;

            double rf = 0, gf = 0, bf = 0;
            if (h < 60.0) { rf = c; gf = x; bf = 0; }
            else if (h < 120.0) { rf = x; gf = c; bf = 0; }
            else if (h < 180.0) { rf = 0; gf = c; bf = x; }
            else if (h < 240.0) { rf = 0; gf = x; bf = c; }
            else if (h < 300.0) { rf = x; gf = 0; bf = c; }
            else { rf = c; gf = 0; bf = x; }

            int r = Math.Max(0, Math.Min(255, (int)Math.Round((rf + m) * 255.0)));
            int g = Math.Max(0, Math.Min(255, (int)Math.Round((gf + m) * 255.0)));
            int b = Math.Max(0, Math.Min(255, (int)Math.Round((bf + m) * 255.0)));
            return Color.FromArgb(r, g, b);
        }

        public static Color KelvinToRgb(int kelvin)
        {
            double temp = Math.Max(1000, Math.Min(12000, kelvin)) / 100.0;
            double r, g, b;

            if (temp <= 66.0)
            {
                r = 255.0;
                g = 99.4708025861 * Math.Log(temp) - 161.1195681661;
                b = temp <= 19.0 ? 0.0 : (138.5177312231 * Math.Log(temp - 10.0) - 305.0447927307);
            }
            else
            {
                r = 329.698727446 * Math.Pow(temp - 60.0, -0.1332047592);
                g = 288.1221695283 * Math.Pow(temp - 60.0, -0.0755148492);
                b = 255.0;
            }

            return Color.FromArgb(
                Math.Max(0, Math.Min(255, (int)Math.Round(r))),
                Math.Max(0, Math.Min(255, (int)Math.Round(g))),
                Math.Max(0, Math.Min(255, (int)Math.Round(b))));
        }

        public static void SetPowerAsync(AppConfig cfg, bool on, Action<bool, string> callback)
        {
            if (!IsConfigured(cfg))
            {
                if (callback != null) callback(false, "Nanoleaf not paired.");
                return;
            }

            string url = BuildBaseUrl(cfg) + "/state";
            string body = string.Format("{{\"on\":{{\"value\":{0}}}}}", on ? "true" : "false");
            ExecutePutAsync(url, body, callback);
        }

        public static void SetBrightnessAsync(AppConfig cfg, int value, Action<bool, string> callback)
        {
            if (!IsConfigured(cfg))
            {
                if (callback != null) callback(false, "Nanoleaf not paired.");
                return;
            }

            int clamped = Math.Max(0, Math.Min(100, value));
            string url = BuildBaseUrl(cfg) + "/state";
            string body = string.Format("{{\"brightness\":{{\"value\":{0}}}}}", clamped);
            ExecutePutAsync(url, body, callback);
        }

        public static void SetColorHsvAsync(AppConfig cfg, int hue, int sat, Action<bool, string> callback)
        {
            if (!IsConfigured(cfg))
            {
                if (callback != null) callback(false, "Nanoleaf not paired.");
                return;
            }

            int h = Math.Max(0, Math.Min(360, hue));
            int s = Math.Max(0, Math.Min(100, sat));
            string url = BuildBaseUrl(cfg) + "/state";
            string body = string.Format("{{\"on\":{{\"value\":true}},\"hue\":{{\"value\":{0}}},\"sat\":{{\"value\":{1}}}}}", h, s);
            ExecutePutAsync(url, body, callback);
        }

        public static void SetEffectAsync(AppConfig cfg, string effectName, Action<bool, string> callback)
        {
            if (!IsConfigured(cfg) || string.IsNullOrEmpty(effectName))
            {
                if (callback != null) callback(false, "Nanoleaf not configured or empty scene.");
                return;
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["select"] = effectName;
            string body = ser.Serialize(payload);
            string url = BuildBaseUrl(cfg) + "/effects";
            ExecutePutAsync(url, body, callback);
        }

        public static void ApplyProfileSceneAsync(string profileName, AppConfig cfg, Action<bool, string> callback)
        {
            if (cfg == null || !cfg.AutoSwitchNanoleaf || !IsConfigured(cfg))
            {
                return;
            }

            bool isF1 = string.Equals(profileName, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase);
            string scene = isF1 ? cfg.NanoleafF1Scene : cfg.NanoleafDeskScene;
            if (!string.IsNullOrEmpty(scene))
            {
                SetEffectAsync(cfg, scene, callback);
            }
        }

        public static void DiscoverAsync(int port, Action<List<string>, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> found = new List<string>();
                string summary = "";
                try
                {
                    found = DiscoverNanoleafIps(port);
                    summary = found.Count > 0
                        ? string.Format("Found {0} Nanoleaf controller(s).", found.Count)
                        : "No Nanoleaf lights responded to SSDP/mDNS. Enter IP manually if on another VLAN.";
                }
                catch (Exception ex)
                {
                    summary = "Discovery error: " + ex.Message;
                }

                if (callback != null)
                {
                    callback(found, summary);
                }
            });
        }

        public static List<string> DiscoverNanoleafIps(int port)
        {
            int targetPort = port > 0 ? port : 16021;
            List<string> discovered = new List<string>();
            HashSet<string> seen = new HashSet<string>();

            List<IPAddress> localIps = GetLocalIpv4Addresses();

            // Stage 1: SSDP Multicast Discovery (239.255.255.250:1900)
            DiscoverViaSsdp(localIps, targetPort, seen, discovered);

            // Stage 2: mDNS Service Discovery (224.0.0.251:5353 for _nanoleafapi._tcp.local)
            DiscoverViaMdns(localIps, targetPort, seen, discovered);

            return discovered;
        }

        private static void DiscoverViaSsdp(List<IPAddress> localIps, int targetPort, HashSet<string> seen, List<string> discovered)
        {
            string[] searchTargets = new string[]
            {
                "nanoleaf:nl29",
                "nanoleaf:nl42",
                "upnp:rootdevice"
            };

            List<IPAddress> bindList = new List<IPAddress>();
            for (int i = 0; i < localIps.Count; i++)
            {
                bindList.Add(localIps[i]);
            }
            if (bindList.Count == 0)
            {
                bindList.Add(IPAddress.Any);
            }

            IPEndPoint multicastEp = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);

            for (int n = 0; n < bindList.Count; n++)
            {
                UdpClient udp = null;
                try
                {
                    udp = new UdpClient(new IPEndPoint(bindList[n], 0));
                    udp.Client.ReceiveTimeout = 350;

                    for (int s = 0; s < searchTargets.Length; s++)
                    {
                        string msg = string.Format(
                            "M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 1\r\nST: {0}\r\n\r\n",
                            searchTargets[s]);
                        byte[] payload = Encoding.ASCII.GetBytes(msg);
                        udp.Send(payload, payload.Length, multicastEp);
                    }

                    DateTime deadline = DateTime.UtcNow.AddMilliseconds(900);
                    while (DateTime.UtcNow < deadline)
                    {
                        try
                        {
                            IPEndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                            byte[] resp = udp.Receive(ref remoteEp);
                            string text = Encoding.ASCII.GetString(resp).ToLowerInvariant();
                            if (text.Contains("nanoleaf") || text.Contains("nl-deviceid") || text.Contains(":" + targetPort))
                            {
                                string ip = remoteEp.Address.ToString();
                                if (!seen.Contains(ip) && ProbeNanoleafHttp(ip, targetPort))
                                {
                                    seen.Add(ip);
                                    discovered.Add(ip);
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
        }

        private static void DiscoverViaMdns(List<IPAddress> localIps, int targetPort, HashSet<string> seen, List<string> discovered)
        {
            List<IPAddress> bindList = new List<IPAddress>();
            for (int i = 0; i < localIps.Count; i++)
            {
                bindList.Add(localIps[i]);
            }
            if (bindList.Count == 0)
            {
                bindList.Add(IPAddress.Any);
            }

            byte[] mdnsQueryQu = BuildMdnsPtrQuery("_nanoleafapi._tcp.local", true);
            byte[] mdnsQueryQm = BuildMdnsPtrQuery("_nanoleafapi._tcp.local", false);
            IPEndPoint mdnsEp = new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353);

            for (int n = 0; n < bindList.Count; n++)
            {
                UdpClient udp = null;
                try
                {
                    udp = new UdpClient(new IPEndPoint(bindList[n], 0));
                    udp.Client.ReceiveTimeout = 400;
                    udp.Send(mdnsQueryQu, mdnsQueryQu.Length, mdnsEp);
                    udp.Send(mdnsQueryQm, mdnsQueryQm.Length, mdnsEp);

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
                                if (!seen.Contains(ip) && ProbeNanoleafHttp(ip, targetPort))
                                {
                                    seen.Add(ip);
                                    discovered.Add(ip);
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
        }

        private static byte[] BuildMdnsPtrQuery(string serviceName, bool unicastResponse)
        {
            List<byte> pkt = new List<byte>();
            // DNS Header: ID=0, Flags=0, QDCOUNT=1, AN=0, NS=0, AR=0
            pkt.AddRange(new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 });

            string[] labels = serviceName.Split('.');
            for (int i = 0; i < labels.Length; i++)
            {
                byte[] labelBytes = Encoding.ASCII.GetBytes(labels[i]);
                pkt.Add((byte)labelBytes.Length);
                pkt.AddRange(labelBytes);
            }
            pkt.Add(0x00); // Root label

            // QTYPE = PTR (0x000C)
            pkt.Add(0x00);
            pkt.Add(0x0C);

            // QCLASS = IN (0x0001) | QU bit (0x8000)
            pkt.Add((byte)(unicastResponse ? 0x80 : 0x00));
            pkt.Add(0x01);

            return pkt.ToArray();
        }

        private static bool ProbeNanoleafHttp(string ip, int port)
        {
            string url = string.Format("http://{0}:{1}/api/v1/probe", ip, port);
            int statusCode;
            string respBody;
            string err;
            SendRequest(url, "GET", null, out statusCode, out respBody, out err);
            // Nanoleaf returns 401/403/404 for an invalid probe token
            return statusCode > 0;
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
                    if (nic.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }

                    string descLower = (nic.Description ?? "").ToLowerInvariant();
                    string nameLower = (nic.Name ?? "").ToLowerInvariant();
                    if (descLower.Contains("hyper-v") || descLower.Contains("virtualbox") ||
                        descLower.Contains("vmware") || nameLower.Contains("vethernet") ||
                        nameLower.Contains("wsl"))
                    {
                        continue;
                    }

                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props == null)
                    {
                        continue;
                    }

                    UnicastIPAddressInformationCollection addrs = props.UnicastAddresses;
                    for (int j = 0; j < addrs.Count; j++)
                    {
                        IPAddress addr = addrs[j].Address;
                        if (addr.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr))
                        {
                            byte[] b = addr.GetAddressBytes();
                            if (b[0] == 169 && b[1] == 254)
                            {
                                continue;
                            }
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

        private static string BuildBaseUrl(AppConfig cfg)
        {
            int port = cfg.NanoleafPort > 0 ? cfg.NanoleafPort : 16021;
            return string.Format("http://{0}:{1}/api/v1/{2}", cfg.NanoleafIp.Trim(), port, cfg.NanoleafToken.Trim());
        }

        private static void ExecutePutAsync(string url, string body, Action<bool, string> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                int code;
                string resp;
                string err;
                bool ok = SendRequest(url, "PUT", body, out code, out resp, out err);
                bool success = ok && code >= 200 && code < 300;
                if (callback != null)
                {
                    callback(success, success ? "OK" : (string.IsNullOrEmpty(err) ? string.Format("HTTP {0}", code) : err));
                }
            });
        }

        private static bool SendRequest(string url, string method, string jsonBody, out int statusCode, out string responseBody, out string error)
        {
            statusCode = 0;
            responseBody = "";
            error = "";

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = method;
                req.Timeout = TimeoutMs;
                req.ReadWriteTimeout = TimeoutMs;

                if (jsonBody != null)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(jsonBody);
                    req.ContentType = "application/json";
                    req.ContentLength = bytes.Length;
                    using (Stream reqStream = req.GetRequestStream())
                    {
                        reqStream.Write(bytes, 0, bytes.Length);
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
                error = ex.Message;
                return false;
            }
        }
    }
}
