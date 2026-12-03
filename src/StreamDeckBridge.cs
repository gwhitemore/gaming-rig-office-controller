using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace GamingRigController
{
    public class StreamDeckBridge : IDisposable
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetHandleInformation(IntPtr hObject, uint dwMask, uint dwFlags);
        private const uint HANDLE_FLAG_INHERIT = 0x00000001;
        private static readonly HashSet<string> AllowedRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "/status",
            "/profile/main",
            "/profile/f1",
            "/profile/galactic",
            "/profile/toggle",
            "/audio/toggle",
            "/audio/main",
            "/audio/f1",
            "/audio/atmos",
            "/audio/wake",
            "/audio/volup",
            "/audio/voldown",
            "/audio/setvol",
            "/mic/ugreen/toggle",
            "/mic/tonor/toggle",
            "/nanoleaf/toggle",
            "/nanoleaf/syncrgb",
            "/nanoleaf/syncpc/toggle",
            "/nanoleaf/syncpc/on",
            "/nanoleaf/syncpc/off",
            "/nanoleaf/syncpc/rescan",
            "/nanoleaf/scene",
            "/nanoleaf/setscene",
            "/nanoleaf/brightness",
            "/nanoleaf/setbrightness",
            "/nanoleaf/color",
            "/nanoleaf/setcolor",
            "/nanoleaf/app",
            "/tv/volup",
            "/tv/voldown",
            "/tv/mute",
            "/tv/source",
            "/tv/arc",
            "/tv/power",
            "/tv/on",
            "/tv/off",
            "/sim/arcade",
            "/hud/toggle",
            "/hud/show",
            "/hud/hide",
            "/hud/wheel",
            "/hud/wheel/close",
            "/hud/wheel/hide",
            "/hud/wheel/toggle",
            "/wheel/profile/toggle",
            "/wheel/profile/gt3",
            "/wheel/profile/formula",
            "/deck/run",
            "/deck/image",
            "/sim/simhub",
            "/sim/simhub/launch",
            "/sim/simhub/show",
            "/sim/simhub/toggle",
            "/sim/fanatec",
            "/sim/crewchief",
            "/media/playpause",
            "/media/next",
            "/media/prev",
            "/media/launch",
            "/spotify/playpause",
            "/spotify/next",
            "/spotify/prev",
            "/spotify/launch",
            "/youtube/playpause",
            "/youtube/next",
            "/youtube/prev",
            "/youtube/rewind",
            "/youtube/forward",
            "/youtube/launch",
            "/tablet/wake",
            "/tablet/sleep",
            "/tablet/toggle",
            "/exit"
        };

        private static bool IsRouteAllowed(string route)
        {
            if (string.IsNullOrEmpty(route)) return false;
            if (AllowedRoutes.Contains(route)) return true;
            if (route.StartsWith("/deck/run", StringComparison.OrdinalIgnoreCase)) return true;
            if (route.StartsWith("/deck/image", StringComparison.OrdinalIgnoreCase)) return true;
            if (route.StartsWith("/audio/setvol", StringComparison.OrdinalIgnoreCase)) return true;
            if (route.StartsWith("/nanoleaf/scene", StringComparison.OrdinalIgnoreCase)) return true;
            if (route.StartsWith("/nanoleaf/setscene", StringComparison.OrdinalIgnoreCase)) return true;
            if (route.StartsWith("/nanoleaf/brightness", StringComparison.OrdinalIgnoreCase)) return true;
            if (route.StartsWith("/nanoleaf/setbrightness", StringComparison.OrdinalIgnoreCase)) return true;
            if (route.StartsWith("/nanoleaf/color", StringComparison.OrdinalIgnoreCase)) return true;
            if (route.StartsWith("/nanoleaf/setcolor", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool IsPrivateNetwork(IPAddress address)
        {
            if (address == null) return false;
            if (IPAddress.IsLoopback(address)) return true;
            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] bytes = address.GetAddressBytes();
                if (bytes[0] == 10) return true;
                if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true;
                if (bytes[0] == 192 && bytes[1] == 168) return true;
                if (bytes[0] == 169 && bytes[1] == 254) return true; // Link-local (USB direct / tether)
            }
            else if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal) return true;
                byte[] bytes = address.GetAddressBytes();
                if ((bytes[0] & 0xfe) == 0xfc) return true;
            }
            return false;
        }

        public delegate byte[] ImageRouteHandler(string rawPath, out string contentType);

        private readonly int _port;
        private readonly Func<string, string> _onRoute;
        private readonly ImageRouteHandler _onGetImage;
        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _running;

        public StreamDeckBridge(int port, Func<string, string> onRoute, ImageRouteHandler onGetImage = null)
        {
            _port = port > 0 ? port : 17500;
            _onRoute = onRoute;
            _onGetImage = onGetImage;
        }

        public bool Start(out string error)
        {
            error = "";
            if (_running)
            {
                return true;
            }

            try
            {
                _listener = new TcpListener(IPAddress.Any, _port);
                _listener.Start();
                try
                {
                    // Prevent child processes (like adb.exe daemon) from inheriting port 17500
                    // which would otherwise hold the port open as a zombie socket after restart.
                    SetHandleInformation(_listener.Server.Handle, HANDLE_FLAG_INHERIT, 0);
                }
                catch { }
                _running = true;

                _acceptThread = new Thread(AcceptLoop);
                _acceptThread.IsBackground = true;
                _acceptThread.Name = "StreamDeckBridgeHttp";
                _acceptThread.Start();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                _running = false;
                return false;
            }
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
                catch
                {
                    if (!_running)
                    {
                        break;
                    }
                    Thread.Sleep(50);
                }
            }
        }

        private void HandleClient(object state)
        {
            TcpClient client = state as TcpClient;
            if (client == null)
            {
                return;
            }

            try
            {
                IPEndPoint remote = client.Client.RemoteEndPoint as IPEndPoint;
                if (remote == null || !IsPrivateNetwork(remote.Address))
                {
                    return;
                }

                client.ReceiveTimeout = 3000;
                client.SendTimeout = 3000;
                using (NetworkStream ns = client.GetStream())
                {
                    StreamReader reader = new StreamReader(ns, Encoding.ASCII);
                    string requestLine = reader.ReadLine();
                    if (string.IsNullOrEmpty(requestLine))
                    {
                        return;
                    }

                    // Drain headers (bounded to prevent abuse)
                    string line;
                    int headerLines = 0;
                    while (!string.IsNullOrEmpty(line = reader.ReadLine()) && headerLines++ < 64)
                    {
                    }

                    string[] parts = requestLine.Split(' ');
                    string method = parts.Length >= 1 ? parts[0].Trim().ToUpperInvariant() : "";

                    if (method == "OPTIONS")
                    {
                        WriteOptionsResponse(ns);
                        return;
                    }

                    if (method != "GET" && method != "POST")
                    {
                        WriteJsonResponse(ns, "405 Method Not Allowed", "{\"ok\":false,\"error\":\"Method not allowed\"}");
                        return;
                    }

                    string rawPath = parts.Length >= 2 ? parts[1] : "/";
                    int qIdx = rawPath.IndexOf('?');
                    string pathOnly = qIdx >= 0 ? rawPath.Substring(0, qIdx) : rawPath;
                    string route = pathOnly.Trim().ToLowerInvariant();

                    if (route == "" || route == "/" || route == "/index.html" || route == "/app")
                    {
                        string html = LoadDashboardHtml();
                        WriteHtmlResponse(ns, "200 OK", html);
                        return;
                    }

                    if (route == "/manifest.json")
                    {
                        string mfPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web", "manifest.json");
                        byte[] mfBytes = File.Exists(mfPath) ? File.ReadAllBytes(mfPath) : Encoding.UTF8.GetBytes("{\"name\":\"Cockpit Control Centre\",\"short_name\":\"Cockpit\",\"start_url\":\"/\",\"display\":\"standalone\",\"orientation\":\"landscape\",\"background_color\":\"#000000\",\"theme_color\":\"#000000\",\"icons\":[{\"src\":\"/icon.png\",\"sizes\":\"512x512\",\"type\":\"image/png\"}]}");
                        WriteContentResponse(ns, "200 OK", "application/manifest+json; charset=utf-8", mfBytes);
                        return;
                    }

                    if (route == "/sw.js")
                    {
                        string swPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web", "sw.js");
                        byte[] swBytes = File.Exists(swPath) ? File.ReadAllBytes(swPath) : Encoding.UTF8.GetBytes("self.addEventListener('fetch',e=>e.respondWith(fetch(e.request)));");
                        WriteContentResponse(ns, "200 OK", "application/javascript; charset=utf-8", swBytes);
                        return;
                    }

                    if (route == "/icon.png" || route == "/favicon.ico")
                    {
                        string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web", "icon.png");
                        if (File.Exists(iconPath))
                        {
                            byte[] imgBytes = File.ReadAllBytes(iconPath);
                            WriteContentResponse(ns, "200 OK", "image/png", imgBytes);
                            return;
                        }
                        WriteContentResponse(ns, "204 No Content", "text/plain", new byte[0]);
                        return;
                    }

                    if (route == "/cockpitcontroller.apk")
                    {
                        string apkPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "CockpitController.apk");
                        if (!File.Exists(apkPath))
                        {
                            apkPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "android", "CockpitController.apk");
                        }
                        if (File.Exists(apkPath))
                        {
                            byte[] apkBytes = File.ReadAllBytes(apkPath);
                            WriteContentResponse(ns, "200 OK", "application/vnd.android.package-archive", apkBytes);
                            return;
                        }
                    }

                    if (route == "/img/wheel/formula")
                    {
                        string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "src", "formula_v25.png");
                        if (!File.Exists(p)) p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web", "formula_v25.png");
                        if (File.Exists(p))
                        {
                            WriteContentResponse(ns, "200 OK", "image/png", File.ReadAllBytes(p));
                            return;
                        }
                    }

                    if (route == "/img/wheel/gt3")
                    {
                        string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "src", "csl_gt3.png");
                        if (!File.Exists(p)) p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web", "csl_gt3.png");
                        if (File.Exists(p))
                        {
                            WriteContentResponse(ns, "200 OK", "image/png", File.ReadAllBytes(p));
                            return;
                        }
                    }

                    if (route.StartsWith("/deck/image", StringComparison.OrdinalIgnoreCase))
                    {
                        if (_onGetImage != null)
                        {
                            string cType = "image/jpeg";
                            byte[] imgBytes = _onGetImage(rawPath, out cType);
                            if (imgBytes != null && imgBytes.Length > 0)
                            {
                                WriteContentResponse(ns, "200 OK", cType, imgBytes);
                                return;
                            }
                        }
                        WriteContentResponse(ns, "404 Not Found", "text/plain", new byte[0]);
                        return;
                    }

                    if (!IsRouteAllowed(route))
                    {
                        WriteJsonResponse(ns, "404 Not Found", "{\"ok\":false,\"error\":\"Unknown route\"}");
                        return;
                    }

                    string jsonResult = "{\"ok\":true}";
                    if (_onRoute != null)
                    {
                        jsonResult = _onRoute(rawPath);
                    }

                    WriteJsonResponse(ns, "200 OK", jsonResult ?? "{\"ok\":true}");
                }
            }
            catch
            {
            }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private static string LoadDashboardHtml()
        {
            try
            {
                string webFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web", "index.html");
                if (File.Exists(webFile))
                {
                    return File.ReadAllText(webFile, Encoding.UTF8);
                }
            }
            catch
            {
            }
            return GetFallbackHtml();
        }

        private static string GetFallbackHtml()
        {
            return "<!DOCTYPE html><html><head><meta charset='utf-8'><title>PC Control Centre</title><style>body{background:#000;color:#fff;font-family:sans-serif;padding:2rem;text-align:center;}a{color:#00f0ff;font-size:1.5rem;}</style></head><body><h1>Gaming Rig Control Centre</h1><p>Dashboard file missing. Please ensure /web/index.html is installed.</p><p><a href='/status'>View Raw JSON Status</a></p></body></html>";
        }

        private static void WriteJsonResponse(NetworkStream ns, string statusText, string jsonBody)
        {
            byte[] bodyBytes = Encoding.UTF8.GetBytes(jsonBody);
            string headers = string.Format(
                "HTTP/1.1 {0}\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {1}\r\nAccess-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\nAccess-Control-Allow-Headers: *\r\nX-Content-Type-Options: nosniff\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n",
                statusText,
                bodyBytes.Length);
            byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
            ns.Write(headerBytes, 0, headerBytes.Length);
            ns.Write(bodyBytes, 0, bodyBytes.Length);
            ns.Flush();
        }

        private static void WriteHtmlResponse(NetworkStream ns, string statusText, string htmlBody)
        {
            byte[] bodyBytes = Encoding.UTF8.GetBytes(htmlBody);
            string headers = string.Format(
                "HTTP/1.1 {0}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {1}\r\nAccess-Control-Allow-Origin: *\r\nCache-Control: no-cache, no-store, must-revalidate\r\nConnection: close\r\n\r\n",
                statusText,
                bodyBytes.Length);
            byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
            ns.Write(headerBytes, 0, headerBytes.Length);
            ns.Write(bodyBytes, 0, bodyBytes.Length);
            ns.Flush();
        }

        private static void WriteContentResponse(NetworkStream ns, string statusText, string contentType, byte[] bodyBytes)
        {
            string headers = string.Format(
                "HTTP/1.1 {0}\r\nContent-Type: {1}\r\nContent-Length: {2}\r\nAccess-Control-Allow-Origin: *\r\nConnection: close\r\n\r\n",
                statusText,
                contentType,
                bodyBytes != null ? bodyBytes.Length : 0);
            byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
            ns.Write(headerBytes, 0, headerBytes.Length);
            if (bodyBytes != null && bodyBytes.Length > 0)
            {
                ns.Write(bodyBytes, 0, bodyBytes.Length);
            }
            ns.Flush();
        }

        private static void WriteOptionsResponse(NetworkStream ns)
        {
            string headers = "HTTP/1.1 204 No Content\r\nAccess-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\nAccess-Control-Allow-Headers: *\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
            byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
            ns.Write(headerBytes, 0, headerBytes.Length);
            ns.Flush();
        }

        public static bool TryForwardToRunningInstance(int port, string route)
        {
            try
            {
                int p = port > 0 ? port : 17500;
                string url = string.Format("http://127.0.0.1:{0}{1}", p, route);
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 1500;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    return (int)resp.StatusCode == 200;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SyncPhysicalStreamDeckProfile(string profileName, AppConfig config)
        {
            if (config == null || !config.SyncPhysicalStreamDeck)
            {
                return;
            }

            bool isRig = string.Equals(profileName, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(profileName, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase);
            string targetExe = isRig ? "StreamDeck_F1Mode.exe" : "StreamDeck_MainMode.exe";
            string oppositeProc = isRig ? "StreamDeck_MainMode" : "StreamDeck_F1Mode";

            HardwareAndProcessManager.StopProcesses(new string[] { oppositeProc });

            string fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, targetExe);
            if (File.Exists(fullPath))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = fullPath;
                    psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch
                {
                }
            }
        }

        public static void StopHelpers()
        {
            HardwareAndProcessManager.StopProcesses(new string[] { "StreamDeck_MainMode", "StreamDeck_F1Mode" });
        }

        public static string SerializeJson(object obj)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            return ser.Serialize(obj);
        }

        public void Dispose()
        {
            _running = false;
            try
            {
                if (_listener != null)
                {
                    _listener.Stop();
                }
            }
            catch
            {
            }
        }
    }
}
