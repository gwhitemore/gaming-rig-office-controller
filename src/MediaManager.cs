using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace GamingRigController
{
    public class MediaSnapshot
    {
        public bool Available { get; set; }
        public bool WindowOpen { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string Status { get; set; } // "Playing", "Paused", "Stopped", "None"
        public bool IsPlaying { get; set; }
        public string Source { get; set; } // e.g. "Spotify", "YouTube"
        public DateTime LastUpdatedUtc { get; set; }

        public MediaSnapshot()
        {
            Available = false;
            WindowOpen = false;
            Title = "";
            Artist = "";
            Album = "";
            Status = "None";
            IsPlaying = false;
            Source = "";
            LastUpdatedUtc = DateTime.UtcNow;
        }
    }

    public static class MediaManager
    {
        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int SW_RESTORE = 9;
        private const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        private const byte VK_MEDIA_PREV_TRACK = 0xB1;
        private const byte VK_MEDIA_STOP = 0xB2;
        private const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private static Thread _refreshThread;
        private static volatile bool _running = false;
        private static readonly object _syncLock = new object();
        private static MediaSnapshot _currentSnapshot = new MediaSnapshot();
        private static MediaSnapshot _youtubeSnapshot = new MediaSnapshot();

        public static MediaSnapshot CurrentSnapshot
        {
            get
            {
                lock (_syncLock)
                {
                    return _currentSnapshot;
                }
            }
        }

        public static MediaSnapshot CurrentYouTubeSnapshot
        {
            get
            {
                lock (_syncLock)
                {
                    return _youtubeSnapshot;
                }
            }
        }

        public static void Start()
        {
            if (_running) return;
            _running = true;

            _refreshThread = new Thread(RefreshLoop)
            {
                IsBackground = true,
                Name = "MediaManagerRefreshThread"
            };
            _refreshThread.SetApartmentState(ApartmentState.MTA);
            _refreshThread.Start();
        }

        public static void Stop()
        {
            _running = false;
        }

        private static GlobalSystemMediaTransportControlsSession FindBestSession(GlobalSystemMediaTransportControlsSessionManager mgr)
        {
            if (mgr == null) return null;
            try
            {
                var sessions = mgr.GetSessions();
                if (sessions != null)
                {
                    GlobalSystemMediaTransportControlsSession spotifySession = null;
                    GlobalSystemMediaTransportControlsSession anyPlaying = null;

                    foreach (var s in sessions)
                    {
                        if (s == null) continue;
                        string appId = s.SourceAppUserModelId ?? "";
                        bool isSpotify = appId.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0;

                        var pb = s.GetPlaybackInfo();
                        bool isPlaying = pb != null && pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                        if (isSpotify)
                        {
                            if (isPlaying) return s; // Active playing Spotify is #1 priority
                            if (spotifySession == null) spotifySession = s;
                        }
                        else if (isPlaying && anyPlaying == null)
                        {
                            anyPlaying = s;
                        }
                    }

                    if (spotifySession != null) return spotifySession;
                    if (anyPlaying != null) return anyPlaying;
                }
            }
            catch
            {
            }

            try
            {
                return mgr.GetCurrentSession();
            }
            catch
            {
                return null;
            }
        }

        public static void TogglePlayPause()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool handled = false;
                try
                {
                    var mgrTask = WindowsRuntimeSystemExtensions.AsTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    var mgr = mgrTask.GetAwaiter().GetResult();
                    var session = FindBestSession(mgr);
                    if (session != null)
                    {
                        var toggleTask = WindowsRuntimeSystemExtensions.AsTask(session.TryTogglePlayPauseAsync());
                        handled = toggleTask.GetAwaiter().GetResult();
                    }
                }
                catch
                {
                }

                if (!handled)
                {
                    SendMediaKey(VK_MEDIA_PLAY_PAUSE);
                }

                Thread.Sleep(200);
                PollMediaInfo();
            });
        }

        public static void NextTrack()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool handled = false;
                try
                {
                    var mgrTask = WindowsRuntimeSystemExtensions.AsTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    var mgr = mgrTask.GetAwaiter().GetResult();
                    var session = FindBestSession(mgr);
                    if (session != null)
                    {
                        var nextTask = WindowsRuntimeSystemExtensions.AsTask(session.TrySkipNextAsync());
                        handled = nextTask.GetAwaiter().GetResult();
                    }
                }
                catch
                {
                }

                if (!handled)
                {
                    SendMediaKey(VK_MEDIA_NEXT_TRACK);
                }

                Thread.Sleep(300);
                PollMediaInfo();
            });
        }

        public static void PreviousTrack()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool handled = false;
                try
                {
                    var mgrTask = WindowsRuntimeSystemExtensions.AsTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    var mgr = mgrTask.GetAwaiter().GetResult();
                    var session = FindBestSession(mgr);
                    if (session != null)
                    {
                        var prevTask = WindowsRuntimeSystemExtensions.AsTask(session.TrySkipPreviousAsync());
                        handled = prevTask.GetAwaiter().GetResult();
                    }
                }
                catch
                {
                }

                if (!handled)
                {
                    SendMediaKey(VK_MEDIA_PREV_TRACK);
                }

                Thread.Sleep(300);
                PollMediaInfo();
            });
        }

        public static void LaunchOrFocusSpotify()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Process.Start("spotify:");
                }
                catch
                {
                }
                Thread.Sleep(500);
                PollMediaInfo();
            });
        }

        private static bool IsBrowserOrYouTubeAppId(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return false;
            if (appId.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return appId.IndexOf("youtube", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("chrome", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("msedge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("edge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("brave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("firefox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("opera", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("vivaldi", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("waterfox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   appId.IndexOf("zen", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static GlobalSystemMediaTransportControlsSession FindYouTubeSession(GlobalSystemMediaTransportControlsSessionManager mgr)
        {
            if (mgr == null) return null;
            try
            {
                var sessions = mgr.GetSessions();
                if (sessions != null)
                {
                    GlobalSystemMediaTransportControlsSession playingYouTubeApp = null;
                    GlobalSystemMediaTransportControlsSession playingBrowser = null;
                    GlobalSystemMediaTransportControlsSession anyYouTubeApp = null;
                    GlobalSystemMediaTransportControlsSession anyBrowser = null;

                    foreach (var s in sessions)
                    {
                        if (s == null) continue;
                        string appId = s.SourceAppUserModelId ?? "";
                        if (!IsBrowserOrYouTubeAppId(appId)) continue;

                        bool isYtApp = appId.IndexOf("youtube", StringComparison.OrdinalIgnoreCase) >= 0;
                        var pb = s.GetPlaybackInfo();
                        bool isPlaying = pb != null && pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                        if (isYtApp && isPlaying) return s;
                        if (isYtApp && anyYouTubeApp == null) anyYouTubeApp = s;
                        if (isPlaying && playingBrowser == null) playingBrowser = s;
                        if (anyBrowser == null) anyBrowser = s;
                    }

                    if (playingYouTubeApp != null) return playingYouTubeApp;
                    if (playingBrowser != null) return playingBrowser;
                    if (anyYouTubeApp != null) return anyYouTubeApp;
                    if (anyBrowser != null) return anyBrowser;
                }
            }
            catch
            {
            }
            return null;
        }

        private static bool HasYouTubeWindowOpen(out string windowTitle)
        {
            windowTitle = "";
            try
            {
                string[] browserProcs = new string[] { "chrome", "msedge", "brave", "firefox", "opera", "vivaldi" };
                for (int i = 0; i < browserProcs.Length; i++)
                {
                    Process[] procs = Process.GetProcessesByName(browserProcs[i]);
                    if (procs == null) continue;
                    for (int j = 0; j < procs.Length; j++)
                    {
                        try
                        {
                            string title = procs[j].MainWindowTitle ?? "";
                            if (title.IndexOf("YouTube", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                windowTitle = title;
                                return true;
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool FocusYouTubeWindow()
        {
            try
            {
                string[] browserProcs = new string[] { "chrome", "msedge", "brave", "firefox", "opera", "vivaldi" };
                for (int i = 0; i < browserProcs.Length; i++)
                {
                    Process[] procs = Process.GetProcessesByName(browserProcs[i]);
                    if (procs == null) continue;
                    for (int j = 0; j < procs.Length; j++)
                    {
                        try
                        {
                            string title = procs[j].MainWindowTitle ?? "";
                            if (procs[j].MainWindowHandle != IntPtr.Zero &&
                                title.IndexOf("YouTube", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                ShowWindow(procs[j].MainWindowHandle, SW_RESTORE);
                                SetForegroundWindow(procs[j].MainWindowHandle);
                                return true;
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static void YouTubeTogglePlayPause()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool handled = false;
                try
                {
                    var mgrTask = WindowsRuntimeSystemExtensions.AsTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    var mgr = mgrTask.GetAwaiter().GetResult();
                    var session = FindYouTubeSession(mgr);
                    if (session != null)
                    {
                        var toggleTask = WindowsRuntimeSystemExtensions.AsTask(session.TryTogglePlayPauseAsync());
                        handled = toggleTask.GetAwaiter().GetResult();
                    }
                }
                catch
                {
                }

                if (!handled)
                {
                    SendMediaKey(VK_MEDIA_PLAY_PAUSE);
                }

                Thread.Sleep(200);
                PollMediaInfo();
            });
        }

        public static void YouTubeNext()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool handled = false;
                try
                {
                    var mgrTask = WindowsRuntimeSystemExtensions.AsTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    var mgr = mgrTask.GetAwaiter().GetResult();
                    var session = FindYouTubeSession(mgr);
                    if (session != null)
                    {
                        var nextTask = WindowsRuntimeSystemExtensions.AsTask(session.TrySkipNextAsync());
                        handled = nextTask.GetAwaiter().GetResult();
                    }
                }
                catch
                {
                }

                if (!handled)
                {
                    SendMediaKey(VK_MEDIA_NEXT_TRACK);
                }

                Thread.Sleep(300);
                PollMediaInfo();
            });
        }

        public static void YouTubePrevious()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool handled = false;
                try
                {
                    var mgrTask = WindowsRuntimeSystemExtensions.AsTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    var mgr = mgrTask.GetAwaiter().GetResult();
                    var session = FindYouTubeSession(mgr);
                    if (session != null)
                    {
                        var prevTask = WindowsRuntimeSystemExtensions.AsTask(session.TrySkipPreviousAsync());
                        handled = prevTask.GetAwaiter().GetResult();
                    }
                }
                catch
                {
                }

                if (!handled)
                {
                    SendMediaKey(VK_MEDIA_PREV_TRACK);
                }

                Thread.Sleep(300);
                PollMediaInfo();
            });
        }

        public static void YouTubeSeekRelative(int deltaSeconds)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var mgrTask = WindowsRuntimeSystemExtensions.AsTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    var mgr = mgrTask.GetAwaiter().GetResult();
                    var session = FindYouTubeSession(mgr);
                    if (session != null)
                    {
                        var tl = session.GetTimelineProperties();
                        if (tl != null)
                        {
                            TimeSpan target = tl.Position + TimeSpan.FromSeconds(deltaSeconds);
                            if (target < tl.StartTime) target = tl.StartTime;
                            if (tl.EndTime > tl.StartTime && target > tl.EndTime) target = tl.EndTime;
                            var seekTask = WindowsRuntimeSystemExtensions.AsTask(session.TryChangePlaybackPositionAsync(target.Ticks));
                            seekTask.GetAwaiter().GetResult();
                        }
                    }
                }
                catch
                {
                }

                Thread.Sleep(200);
                PollMediaInfo();
            });
        }

        public static void LaunchOrFocusYouTube(string url)
        {
            string targetUrl = string.IsNullOrEmpty(url) ? "https://www.youtube.com" : url;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (!FocusYouTubeWindow())
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = targetUrl;
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                }
                catch
                {
                }
                Thread.Sleep(600);
                PollMediaInfo();
            });
        }

        private static void SendMediaKey(byte vk)
        {
            try
            {
                keybd_event(vk, 0, 0, UIntPtr.Zero);
                keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            }
            catch
            {
            }
        }

        private static void RefreshLoop()
        {
            while (_running)
            {
                try
                {
                    PollMediaInfo();
                }
                catch
                {
                }

                Thread.Sleep(1000);
            }
        }

        public static void PollMediaInfo()
        {
            try
            {
                var mgrTask = WindowsRuntimeSystemExtensions.AsTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                var mgr = mgrTask.GetAwaiter().GetResult();
                var session = FindBestSession(mgr);

                if (session != null)
                {
                    var propsTask = WindowsRuntimeSystemExtensions.AsTask(session.TryGetMediaPropertiesAsync());
                    var props = propsTask.GetAwaiter().GetResult();
                    var playbackInfo = session.GetPlaybackInfo();
                    string statusStr = playbackInfo != null ? playbackInfo.PlaybackStatus.ToString() : "None";
                    bool isPlaying = string.Equals(statusStr, "Playing", StringComparison.OrdinalIgnoreCase);

                    string appId = session.SourceAppUserModelId ?? "";
                    string sourceName = "Media";
                    if (appId.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        sourceName = "Spotify";
                    }
                    else if (IsBrowserOrYouTubeAppId(appId))
                    {
                        sourceName = "YouTube";
                    }

                    MediaSnapshot snap = new MediaSnapshot
                    {
                        Available = true,
                        WindowOpen = true,
                        Title = props != null ? (props.Title ?? "") : "",
                        Artist = props != null ? (props.Artist ?? "") : "",
                        Album = props != null ? (props.AlbumTitle ?? "") : "",
                        Status = statusStr,
                        IsPlaying = isPlaying,
                        Source = sourceName,
                        LastUpdatedUtc = DateTime.UtcNow
                    };

                    lock (_syncLock)
                    {
                        _currentSnapshot = snap;
                    }
                }
                else
                {
                    // Check if Spotify process is running even if no active playback session yet
                    bool spotifyProcRunning = false;
                    try
                    {
                        Process[] procs = Process.GetProcessesByName("Spotify");
                        spotifyProcRunning = procs != null && procs.Length > 0;
                    }
                    catch
                    {
                    }

                    lock (_syncLock)
                    {
                        _currentSnapshot = new MediaSnapshot
                        {
                            Available = spotifyProcRunning,
                            WindowOpen = spotifyProcRunning,
                            Title = spotifyProcRunning ? "Spotify Open" : "No Media",
                            Artist = spotifyProcRunning ? "Ready to play" : "",
                            Album = "",
                            Status = spotifyProcRunning ? "Paused" : "None",
                            IsPlaying = false,
                            Source = "Spotify",
                            LastUpdatedUtc = DateTime.UtcNow
                        };
                    }
                }

                PollYouTubeInfo(mgr);
            }
            catch
            {
            }
        }

        private static void PollYouTubeInfo(GlobalSystemMediaTransportControlsSessionManager mgr)
        {
            try
            {
                string winTitle;
                bool winOpen = HasYouTubeWindowOpen(out winTitle);
                var ytSession = FindYouTubeSession(mgr);

                if (ytSession != null)
                {
                    var propsTask = WindowsRuntimeSystemExtensions.AsTask(ytSession.TryGetMediaPropertiesAsync());
                    var props = propsTask.GetAwaiter().GetResult();
                    var playbackInfo = ytSession.GetPlaybackInfo();
                    string statusStr = playbackInfo != null ? playbackInfo.PlaybackStatus.ToString() : "None";
                    bool isPlaying = string.Equals(statusStr, "Playing", StringComparison.OrdinalIgnoreCase);

                    string title = props != null ? (props.Title ?? "") : "";
                    string artist = props != null ? (props.Artist ?? "") : "";
                    if (string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(winTitle))
                    {
                        title = winTitle;
                    }

                    MediaSnapshot ytSnap = new MediaSnapshot
                    {
                        Available = true,
                        WindowOpen = true,
                        Title = title,
                        Artist = artist,
                        Album = props != null ? (props.AlbumTitle ?? "") : "",
                        Status = statusStr,
                        IsPlaying = isPlaying,
                        Source = "YouTube",
                        LastUpdatedUtc = DateTime.UtcNow
                    };

                    lock (_syncLock)
                    {
                        _youtubeSnapshot = ytSnap;
                    }
                    return;
                }

                // Fallback: YouTube tab/window open even before playback starts
                string cleanTitle = "";
                if (winOpen && !string.IsNullOrEmpty(winTitle))
                {
                    cleanTitle = winTitle;
                    int ytIdx = cleanTitle.IndexOf(" - YouTube", StringComparison.OrdinalIgnoreCase);
                    if (ytIdx > 0)
                    {
                        cleanTitle = cleanTitle.Substring(0, ytIdx).Trim();
                    }
                }

                lock (_syncLock)
                {
                    _youtubeSnapshot = new MediaSnapshot
                    {
                        Available = winOpen,
                        WindowOpen = winOpen,
                        Title = winOpen ? (string.IsNullOrEmpty(cleanTitle) ? "YouTube Open" : cleanTitle) : "",
                        Artist = winOpen ? "Ready in Browser" : "",
                        Album = "",
                        Status = winOpen ? "Ready" : "None",
                        IsPlaying = false,
                        Source = "YouTube",
                        LastUpdatedUtc = DateTime.UtcNow
                    };
                }
            }
            catch
            {
            }
        }

        public static object GetStatusJsonObj()
        {
            MediaSnapshot snap = CurrentSnapshot;
            return new
            {
                available = snap.Available,
                title = snap.Title,
                artist = snap.Artist,
                album = snap.Album,
                status = snap.Status,
                isPlaying = snap.IsPlaying,
                source = snap.Source
            };
        }

        public static object GetYouTubeStatusJsonObj()
        {
            MediaSnapshot snap = CurrentYouTubeSnapshot;
            return new
            {
                available = snap.Available,
                windowOpen = snap.WindowOpen,
                title = snap.Title,
                artist = snap.Artist,
                album = snap.Album,
                status = snap.Status,
                isPlaying = snap.IsPlaying,
                source = snap.Source
            };
        }
    }
}
