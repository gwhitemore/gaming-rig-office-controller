using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace GamingRigController
{
    public class MonitorTargetInfo
    {
        public string FriendlyName { get; set; }
        public string DevicePath { get; set; }
        public string GdiDeviceName { get; set; }
        public uint AdapterLowPart { get; set; }
        public int AdapterHighPart { get; set; }
        public uint TargetId { get; set; }
        public uint SourceId { get; set; }
        public bool IsActive { get; set; }
        public bool IsPrimary { get; set; }
        public bool TargetAvailable { get; set; }
        public int PosX { get; set; }
        public int PosY { get; set; }
        public uint Width { get; set; }
        public uint Height { get; set; }
        public double RefreshRateHz { get; set; }

        public MonitorTargetInfo()
        {
            FriendlyName = "";
            DevicePath = "";
            GdiDeviceName = "";
        }
    }

    public static class DisplayManager
    {
        private const int ERROR_SUCCESS = 0;

        private const uint QDC_ALL_PATHS = 0x00000001;
        private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;

        private const uint SDC_TOPOLOGY_INTERNAL = 0x00000001;
        private const uint SDC_TOPOLOGY_CLONE = 0x00000002;
        private const uint SDC_TOPOLOGY_EXTEND = 0x00000004;
        private const uint SDC_USE_SUPPLIED_DISPLAY_CONFIG = 0x00000020;
        private const uint SDC_VALIDATE = 0x00000040;
        private const uint SDC_APPLY = 0x00000080;
        private const uint SDC_SAVE_TO_DATABASE = 0x00000200;
        private const uint SDC_ALLOW_CHANGES = 0x00000400;

        private const uint DISPLAYCONFIG_PATH_ACTIVE = 0x00000001;
        private const uint DISPLAYCONFIG_PATH_MODE_IDX_INVALID = 0xFFFFFFFF;

        private const int DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;
        private const int DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;

        private const uint DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE = 1;
        private const uint DISPLAYCONFIG_MODE_INFO_TYPE_TARGET = 2;
        private const uint DISPLAYCONFIG_MODE_INFO_TYPE_DESKTOP_IMAGE = 3;

        private const uint DISPLAYCONFIG_PIXELFORMAT_32BPP = 4;
        private const uint DISPLAYCONFIG_ROTATION_IDENTITY = 1;
        private const uint DISPLAYCONFIG_SCALING_IDENTITY = 1;
        private const uint DISPLAYCONFIG_SCALING_PREFERRED = 128;
        private const uint DISPLAYCONFIG_SCANLINE_ORDERING_PROGRESSIVE = 1;

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINTL
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECTL
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_RATIONAL
        {
            public uint Numerator;
            public uint Denominator;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_2DREGION
        {
            public uint cx;
            public uint cy;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_SOURCE_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint outputTechnology;
            public uint rotation;
            public uint scaling;
            public DISPLAYCONFIG_RATIONAL refreshRate;
            public uint scanLineOrdering;
            [MarshalAs(UnmanagedType.Bool)]
            public bool targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_INFO
        {
            public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
            public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_VIDEO_SIGNAL_INFO
        {
            public ulong pixelRate;
            public DISPLAYCONFIG_RATIONAL hSyncFreq;
            public DISPLAYCONFIG_RATIONAL vSyncFreq;
            public DISPLAYCONFIG_2DREGION activeSize;
            public DISPLAYCONFIG_2DREGION totalSize;
            public uint videoStandard;
            public uint scanLineOrdering;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_TARGET_MODE
        {
            public DISPLAYCONFIG_VIDEO_SIGNAL_INFO targetVideoSignalInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_SOURCE_MODE
        {
            public uint width;
            public uint height;
            public uint pixelFormat;
            public POINTL position;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_DESKTOP_IMAGE_INFO
        {
            public POINTL PathSourceSize;
            public RECTL DesktopImageRegion;
            public RECTL DesktopImageClip;
        }

        [StructLayout(LayoutKind.Explicit, Size = 64)]
        public struct DISPLAYCONFIG_MODE_INFO
        {
            [FieldOffset(0)]
            public uint infoType;
            [FieldOffset(4)]
            public uint id;
            [FieldOffset(8)]
            public LUID adapterId;
            [FieldOffset(16)]
            public DISPLAYCONFIG_TARGET_MODE targetMode;
            [FieldOffset(16)]
            public DISPLAYCONFIG_SOURCE_MODE sourceMode;
            [FieldOffset(16)]
            public DISPLAYCONFIG_DESKTOP_IMAGE_INFO desktopImageInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_DEVICE_INFO_HEADER
        {
            public int type;
            public int size;
            public LUID adapterId;
            public uint id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            public uint flags;
            public uint outputTechnology;
            public ushort edidManufactureId;
            public ushort edidProductCodeId;
            public uint connectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string monitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string monitorDevicePath;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string viewGdiDeviceName;
        }

        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(
            uint flags,
            out uint numPathArrayElements,
            out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(
            uint flags,
            ref uint numPathArrayElements,
            [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
            ref uint numModeInfoArrayElements,
            [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
            IntPtr currentTopologyId);

        [DllImport("user32.dll")]
        private static extern int SetDisplayConfig(
            uint numPathArrayElements,
            [In] DISPLAYCONFIG_PATH_INFO[] pathArray,
            uint numModeInfoArrayElements,
            [In] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
            uint flags);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(
            ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(
            ref DISPLAYCONFIG_SOURCE_DEVICE_NAME requestPacket);

        public static string GetStructSizesReport()
        {
            return string.Format(
                "PATH_INFO={0}B, MODE_INFO={1}B, TARGET_NAME={2}B, SOURCE_NAME={3}B",
                Marshal.SizeOf(typeof(DISPLAYCONFIG_PATH_INFO)),
                Marshal.SizeOf(typeof(DISPLAYCONFIG_MODE_INFO)),
                Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_DEVICE_NAME)),
                Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME)));
        }

        public static List<MonitorTargetInfo> GetConnectedMonitors()
        {
            List<MonitorTargetInfo> result = new List<MonitorTargetInfo>();
            Dictionary<string, MonitorTargetInfo> byTargetKey = new Dictionary<string, MonitorTargetInfo>();

            DISPLAYCONFIG_PATH_INFO[] activePaths;
            DISPLAYCONFIG_MODE_INFO[] activeModes;
            if (QueryDisplayPaths(QDC_ONLY_ACTIVE_PATHS, out activePaths, out activeModes) == ERROR_SUCCESS)
            {
                for (int i = 0; i < activePaths.Length; i++)
                {
                    DISPLAYCONFIG_PATH_INFO p = activePaths[i];
                    string key = MakeTargetKey(p.targetInfo.adapterId, p.targetInfo.id);
                    if (byTargetKey.ContainsKey(key))
                    {
                        continue;
                    }

                    MonitorTargetInfo info = BuildMonitorInfo(p, activeModes, true);
                    if (!string.IsNullOrEmpty(info.FriendlyName) || info.TargetAvailable)
                    {
                        byTargetKey[key] = info;
                        result.Add(info);
                    }
                }
            }

            DISPLAYCONFIG_PATH_INFO[] allPaths;
            DISPLAYCONFIG_MODE_INFO[] allModes;
            if (QueryDisplayPaths(QDC_ALL_PATHS, out allPaths, out allModes) == ERROR_SUCCESS)
            {
                for (int i = 0; i < allPaths.Length; i++)
                {
                    DISPLAYCONFIG_PATH_INFO p = allPaths[i];
                    if (!p.targetInfo.targetAvailable)
                    {
                        continue;
                    }

                    string key = MakeTargetKey(p.targetInfo.adapterId, p.targetInfo.id);
                    if (byTargetKey.ContainsKey(key))
                    {
                        continue;
                    }

                    MonitorTargetInfo info = BuildMonitorInfo(p, allModes, false);
                    if (!string.IsNullOrEmpty(info.FriendlyName))
                    {
                        byTargetKey[key] = info;
                        result.Add(info);
                    }
                }
            }

            return result;
        }

        public static string DetectCurrentProfile(List<MonitorTargetInfo> monitors)
        {
            if (monitors == null)
            {
                return ConfigManager.ProfileMain;
            }

            bool f1Active = false;
            bool mainActive = false;
            bool f1Primary = false;
            bool mainPrimary = false;

            for (int i = 0; i < monitors.Count; i++)
            {
                MonitorTargetInfo m = monitors[i];
                if (!m.IsActive)
                {
                    continue;
                }

                string upper = (m.FriendlyName ?? "").ToUpperInvariant();
                if (upper.Contains("C49RG9") || upper.Contains("P2422"))
                {
                    f1Active = true;
                    if (upper.Contains("C49RG9") && m.IsPrimary)
                    {
                        f1Primary = true;
                    }
                }
                if (upper.Contains("LC34G55") || upper.Contains("STAGE 360"))
                {
                    mainActive = true;
                    if (upper.Contains("LC34G55") && m.IsPrimary)
                    {
                        mainPrimary = true;
                    }
                }
            }

            if (f1Active && mainActive)
            {
                if (f1Primary)
                {
                    if (ArcadeWheelBridge.IsRunning)
                    {
                        return ConfigManager.ProfileGalactic;
                    }
                    return ConfigManager.ProfileF1;
                }
                if (mainPrimary) return ConfigManager.ProfileMain;
                return ConfigManager.ProfileMain;
            }
            if (f1Active)
            {
                if (ArcadeWheelBridge.IsRunning)
                {
                    return ConfigManager.ProfileGalactic;
                }
                return ConfigManager.ProfileF1;
            }
            if (mainActive)
            {
                return ConfigManager.ProfileMain;
            }

            return ConfigManager.ProfileMain;
        }

        public static bool IsCleanProfileState(string profileName, List<MonitorTargetInfo> monitors)
        {
            if (monitors == null || monitors.Count == 0 || string.IsNullOrEmpty(profileName))
            {
                return false;
            }

            bool c49Active = false;
            bool c49PrimaryAtOrigin = false;
            bool dellActive = false;
            bool dellAvailable = false;
            bool dellCenteredAbove = false;
            bool lc34Active = false;
            bool lc34PrimaryAtOrigin = false;
            bool stageActive = false;

            for (int i = 0; i < monitors.Count; i++)
            {
                MonitorTargetInfo m = monitors[i];
                string upper = (m.FriendlyName ?? "").ToUpperInvariant();
                if ((upper.Contains("P2422") || upper.Contains("DELL")) && m.TargetAvailable)
                {
                    dellAvailable = true;
                }
                if (!m.IsActive)
                {
                    continue;
                }

                if (upper.Contains("C49RG9"))
                {
                    c49Active = true;
                    if (m.IsPrimary && m.PosX == 0 && m.PosY == 0)
                    {
                        c49PrimaryAtOrigin = true;
                    }
                }
                else if (upper.Contains("P2422"))
                {
                    dellActive = true;
                    if (m.PosX == 1600 && m.PosY == -1080)
                    {
                        dellCenteredAbove = true;
                    }
                }
                else if (upper.Contains("LC34G55"))
                {
                    lc34Active = true;
                    if (m.IsPrimary && m.PosX == 0 && m.PosY == 0)
                    {
                        lc34PrimaryAtOrigin = true;
                    }
                }
                else if (upper.Contains("STAGE 360"))
                {
                    stageActive = true;
                }
            }

            if (string.Equals(profileName, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(profileName, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase))
            {
                if (!c49Active || !c49PrimaryAtOrigin || lc34Active || stageActive)
                {
                    return false;
                }
                if (dellAvailable && (!dellActive || !dellCenteredAbove))
                {
                    return false;
                }
                if (dellActive && !dellCenteredAbove)
                {
                    return false;
                }
                return true;
            }

            return lc34Active && lc34PrimaryAtOrigin && !c49Active && !dellActive;
        }

        public static bool SanitizeSavedSnapshots(AppConfig config)
        {
            if (config == null || config.SavedMonitorSnapshots == null)
            {
                return false;
            }

            bool changed = false;

            if (config.SavedMonitorSnapshots.ContainsKey(ConfigManager.ProfileF1))
            {
                SavedDisplaySnapshot f1Snap = config.SavedMonitorSnapshots[ConfigManager.ProfileF1];
                if (!IsSnapshotCleanForF1(f1Snap))
                {
                    SavedDisplaySnapshot repaired = TryRepairF1Snapshot(f1Snap);
                    if (repaired != null)
                    {
                        config.SavedMonitorSnapshots[ConfigManager.ProfileF1] = repaired;
                    }
                    else
                    {
                        config.SavedMonitorSnapshots.Remove(ConfigManager.ProfileF1);
                    }
                    changed = true;
                }
            }

            if (config.SavedMonitorSnapshots.ContainsKey(ConfigManager.ProfileGalactic))
            {
                SavedDisplaySnapshot galSnap = config.SavedMonitorSnapshots[ConfigManager.ProfileGalactic];
                if (!IsSnapshotCleanForGalactic(galSnap))
                {
                    SavedDisplaySnapshot repaired = TryRepairF1Snapshot(galSnap);
                    if (repaired != null && repaired.PathCount == 2)
                    {
                        repaired.ProfileName = ConfigManager.ProfileGalactic;
                        config.SavedMonitorSnapshots[ConfigManager.ProfileGalactic] = repaired;
                    }
                    else
                    {
                        config.SavedMonitorSnapshots.Remove(ConfigManager.ProfileGalactic);
                    }
                    changed = true;
                }
            }

            if (config.SavedMonitorSnapshots.ContainsKey(ConfigManager.ProfileMain))
            {
                SavedDisplaySnapshot mainSnap = config.SavedMonitorSnapshots[ConfigManager.ProfileMain];
                if (!IsSnapshotCleanForMain(mainSnap))
                {
                    config.SavedMonitorSnapshots.Remove(ConfigManager.ProfileMain);
                    changed = true;
                }
            }

            if (changed)
            {
                ConfigManager.Save(config);
            }

            return changed;
        }

        private static bool IsSnapshotCleanForF1(SavedDisplaySnapshot snap)
        {
            return IsRigSnapshotClean(snap, false);
        }

        private static bool IsSnapshotCleanForGalactic(SavedDisplaySnapshot snap)
        {
            return IsRigSnapshotClean(snap, true);
        }

        private static bool IsRigSnapshotClean(SavedDisplaySnapshot snap, bool requireDellHud)
        {
            if (snap == null || string.IsNullOrEmpty(snap.PathsBase64) || snap.PathCount == 0 || snap.PathCount > 2)
            {
                return false;
            }

            try
            {
                DISPLAYCONFIG_PATH_INFO[] paths = BytesToStructArray<DISPLAYCONFIG_PATH_INFO>(
                    Convert.FromBase64String(snap.PathsBase64), (int)snap.PathCount);
                DISPLAYCONFIG_MODE_INFO[] modes = BytesToStructArray<DISPLAYCONFIG_MODE_INFO>(
                    Convert.FromBase64String(snap.ModesBase64 ?? ""), (int)snap.ModeCount);

                bool hasC49AtOrigin = false;
                bool hasDellAtHud = false;
                bool dellOkOrAbsent = true;

                for (int i = 0; i < paths.Length; i++)
                {
                    DISPLAYCONFIG_PATH_INFO p = paths[i];
                    string nameUpper = (GetTargetFriendlyName(p.targetInfo.adapterId, p.targetInfo.id) ?? "").ToUpperInvariant();
                    if (nameUpper.Contains("LC34G55") || nameUpper.Contains("STAGE 360"))
                    {
                        return false;
                    }
                    if (p.targetInfo.modeInfoIdx == DISPLAYCONFIG_PATH_MODE_IDX_INVALID ||
                        p.targetInfo.modeInfoIdx >= p.sourceInfo.modeInfoIdx)
                    {
                        return false;
                    }

                    int sx = 0;
                    int sy = 0;
                    bool hasSrc = false;
                    if (p.sourceInfo.modeInfoIdx < (uint)modes.Length &&
                        modes[p.sourceInfo.modeInfoIdx].infoType == DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
                    {
                        hasSrc = true;
                        sx = modes[p.sourceInfo.modeInfoIdx].sourceMode.position.x;
                        sy = modes[p.sourceInfo.modeInfoIdx].sourceMode.position.y;
                    }

                    if (nameUpper.Contains("C49RG9"))
                    {
                        if (hasSrc && sx == 0 && sy == 0)
                        {
                            hasC49AtOrigin = true;
                        }
                    }
                    else if (nameUpper.Contains("P2422") || nameUpper.Contains("DELL"))
                    {
                        if (hasSrc && sx == 1600 && sy == -1080)
                        {
                            hasDellAtHud = true;
                        }
                        else
                        {
                            dellOkOrAbsent = false;
                        }
                    }
                }

                return hasC49AtOrigin && dellOkOrAbsent && (!requireDellHud || hasDellAtHud);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsSnapshotCleanForMain(SavedDisplaySnapshot snap)
        {
            if (snap == null || string.IsNullOrEmpty(snap.PathsBase64) || snap.PathCount == 0 || snap.PathCount > 2)
            {
                return false;
            }

            try
            {
                DISPLAYCONFIG_PATH_INFO[] paths = BytesToStructArray<DISPLAYCONFIG_PATH_INFO>(
                    Convert.FromBase64String(snap.PathsBase64), (int)snap.PathCount);

                bool hasLc34 = false;
                for (int i = 0; i < paths.Length; i++)
                {
                    string nameUpper = (GetTargetFriendlyName(paths[i].targetInfo.adapterId, paths[i].targetInfo.id) ?? "").ToUpperInvariant();
                    if (nameUpper.Contains("C49RG9") || nameUpper.Contains("P2422"))
                    {
                        return false;
                    }
                    if (nameUpper.Contains("LC34G55"))
                    {
                        hasLc34 = true;
                    }
                }
                return hasLc34;
            }
            catch
            {
                return false;
            }
        }

        private static SavedDisplaySnapshot TryRepairF1Snapshot(SavedDisplaySnapshot snap)
        {
            if (snap == null || string.IsNullOrEmpty(snap.PathsBase64) || snap.PathCount == 0)
            {
                return null;
            }

            try
            {
                DISPLAYCONFIG_PATH_INFO[] oldPaths = BytesToStructArray<DISPLAYCONFIG_PATH_INFO>(
                    Convert.FromBase64String(snap.PathsBase64), (int)snap.PathCount);
                DISPLAYCONFIG_MODE_INFO[] oldModes = BytesToStructArray<DISPLAYCONFIG_MODE_INFO>(
                    Convert.FromBase64String(snap.ModesBase64 ?? ""), (int)snap.ModeCount);

                int c49Idx = -1;
                int dellIdx = -1;
                for (int i = 0; i < oldPaths.Length; i++)
                {
                    string nameUpper = (GetTargetFriendlyName(oldPaths[i].targetInfo.adapterId, oldPaths[i].targetInfo.id) ?? "").ToUpperInvariant();
                    if (c49Idx < 0 && nameUpper.Contains("C49RG9"))
                    {
                        c49Idx = i;
                    }
                    else if (dellIdx < 0 && (nameUpper.Contains("P2422") || nameUpper.Contains("DELL")))
                    {
                        dellIdx = i;
                    }
                }

                if (c49Idx < 0)
                {
                    return null;
                }

                List<DISPLAYCONFIG_PATH_INFO> cleanPaths = new List<DISPLAYCONFIG_PATH_INFO>();
                List<DISPLAYCONFIG_MODE_INFO> cleanModes = new List<DISPLAYCONFIG_MODE_INFO>();

                DISPLAYCONFIG_PATH_INFO c49 = oldPaths[c49Idx];
                uint oldC49TgtIdx = c49.targetInfo.modeInfoIdx;
                if (oldC49TgtIdx < (uint)oldModes.Length && oldModes[oldC49TgtIdx].infoType == DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
                {
                    DISPLAYCONFIG_MODE_INFO tgt = oldModes[oldC49TgtIdx];
                    int newTgtIdx = cleanModes.Count;
                    cleanModes.Add(tgt);
                    c49.targetInfo.modeInfoIdx = (uint)newTgtIdx;
                }
                else
                {
                    c49.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                }

                DISPLAYCONFIG_MODE_INFO c49Src = new DISPLAYCONFIG_MODE_INFO();
                c49Src.infoType = DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE;
                c49Src.id = 0u;
                c49Src.adapterId = c49.sourceInfo.adapterId;
                c49Src.sourceMode.width = 5120u;
                c49Src.sourceMode.height = 1440u;
                c49Src.sourceMode.pixelFormat = DISPLAYCONFIG_PIXELFORMAT_32BPP;
                c49Src.sourceMode.position = new POINTL { x = 0, y = 0 };
                int c49SrcModeIdx = cleanModes.Count;
                cleanModes.Add(c49Src);

                c49.flags = DISPLAYCONFIG_PATH_ACTIVE;
                c49.sourceInfo.id = 0u;
                c49.sourceInfo.modeInfoIdx = (uint)c49SrcModeIdx;
                cleanPaths.Add(c49);

                if (dellIdx >= 0)
                {
                    DISPLAYCONFIG_PATH_INFO dell = oldPaths[dellIdx];
                    uint oldDellTgtIdx = dell.targetInfo.modeInfoIdx;
                    if (oldDellTgtIdx < (uint)oldModes.Length && oldModes[oldDellTgtIdx].infoType == DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
                    {
                        DISPLAYCONFIG_MODE_INFO tgt = oldModes[oldDellTgtIdx];
                        int newTgtIdx = cleanModes.Count;
                        cleanModes.Add(tgt);
                        dell.targetInfo.modeInfoIdx = (uint)newTgtIdx;
                    }
                    else
                    {
                        dell.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                    }

                    DISPLAYCONFIG_MODE_INFO dellSrc = new DISPLAYCONFIG_MODE_INFO();
                    dellSrc.infoType = DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE;
                    dellSrc.id = 1u;
                    dellSrc.adapterId = dell.sourceInfo.adapterId;
                    dellSrc.sourceMode.width = 1920u;
                    dellSrc.sourceMode.height = 1080u;
                    dellSrc.sourceMode.pixelFormat = DISPLAYCONFIG_PIXELFORMAT_32BPP;
                    dellSrc.sourceMode.position = new POINTL { x = 1600, y = -1080 };
                    int dellSrcModeIdx = cleanModes.Count;
                    cleanModes.Add(dellSrc);

                    dell.flags = DISPLAYCONFIG_PATH_ACTIVE;
                    dell.sourceInfo.id = 1u;
                    dell.sourceInfo.modeInfoIdx = (uint)dellSrcModeIdx;
                    cleanPaths.Add(dell);
                }

                DISPLAYCONFIG_PATH_INFO[] arrP = cleanPaths.ToArray();
                DISPLAYCONFIG_MODE_INFO[] arrM = cleanModes.ToArray();

                SavedDisplaySnapshot repaired = new SavedDisplaySnapshot();
                repaired.ProfileName = ConfigManager.ProfileF1;
                repaired.PathCount = (uint)arrP.Length;
                repaired.ModeCount = (uint)arrM.Length;
                repaired.PathsBase64 = Convert.ToBase64String(StructArrayToBytes(arrP));
                repaired.ModesBase64 = Convert.ToBase64String(StructArrayToBytes(arrM));
                repaired.CapturedUtc = DateTime.UtcNow.ToString("o");
                return repaired;
            }
            catch
            {
                return null;
            }
        }

        public static bool CaptureCurrentLayoutSnapshot(string profileName, AppConfig config, out string message)
        {
            message = "";
            DISPLAYCONFIG_PATH_INFO[] paths;
            DISPLAYCONFIG_MODE_INFO[] modes;
            int err = QueryDisplayPaths(QDC_ONLY_ACTIVE_PATHS, out paths, out modes);
            if (err != ERROR_SUCCESS || paths.Length == 0)
            {
                message = string.Format("Failed to query active display paths (Win32 error {0}).", err);
                return false;
            }

            SavedDisplaySnapshot snap = new SavedDisplaySnapshot();
            snap.ProfileName = profileName;
            snap.PathCount = (uint)paths.Length;
            snap.ModeCount = (uint)modes.Length;
            snap.PathsBase64 = Convert.ToBase64String(StructArrayToBytes(paths));
            snap.ModesBase64 = Convert.ToBase64String(StructArrayToBytes(modes));
            snap.CapturedUtc = DateTime.UtcNow.ToString("o");

            config.SavedMonitorSnapshots[profileName] = snap;
            ConfigManager.Save(config);
            message = string.Format("Captured {0} paths / {1} modes for '{2}'.", snap.PathCount, snap.ModeCount, profileName);
            return true;
        }

        public static bool ApplyProfile(string profileName, AppConfig config, out string statusMessage)
        {
            statusMessage = "";
            SanitizeSavedSnapshots(config);

            if (config != null && config.SavedMonitorSnapshots != null && config.SavedMonitorSnapshots.ContainsKey(profileName))
            {
                SavedDisplaySnapshot snap = config.SavedMonitorSnapshots[profileName];
                if (snap != null && !string.IsNullOrEmpty(snap.PathsBase64) && snap.PathCount > 0)
                {
                    try
                    {
                        DISPLAYCONFIG_PATH_INFO[] savedPaths = BytesToStructArray<DISPLAYCONFIG_PATH_INFO>(
                            Convert.FromBase64String(snap.PathsBase64), (int)snap.PathCount);
                        DISPLAYCONFIG_MODE_INFO[] savedModes = BytesToStructArray<DISPLAYCONFIG_MODE_INFO>(
                            Convert.FromBase64String(snap.ModesBase64 ?? ""), (int)snap.ModeCount);

                        uint flags = SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES | SDC_SAVE_TO_DATABASE;
                        int err = SetDisplayConfig((uint)savedPaths.Length, savedPaths, (uint)savedModes.Length, savedModes, flags);
                        if (err == ERROR_SUCCESS)
                        {
                            statusMessage = string.Format("Applied saved snapshot for '{0}'.", profileName);
                            return true;
                        }
                    }
                    catch
                    {
                        // Fall through to dynamic CCD topology builder
                    }
                }
            }

            return ApplyDynamicProfile(profileName, config, out statusMessage);
        }

        public static bool BounceStage360Hdmi(AppConfig config, out string statusMessage)
        {
            statusMessage = "";
            DISPLAYCONFIG_PATH_INFO[] activePaths;
            DISPLAYCONFIG_MODE_INFO[] activeModes;
            QueryDisplayPaths(QDC_ONLY_ACTIVE_PATHS, out activePaths, out activeModes);

            DISPLAYCONFIG_PATH_INFO[] allPaths;
            DISPLAYCONFIG_MODE_INFO[] allModes;
            int queryErr = QueryDisplayPaths(QDC_ALL_PATHS, out allPaths, out allModes);
            if (queryErr != ERROR_SUCCESS || allPaths.Length == 0)
            {
                statusMessage = string.Format("QueryDisplayConfig(QDC_ALL_PATHS) failed with error {0}.", queryErr);
                return false;
            }

            DISPLAYCONFIG_PATH_INFO primaryPath;
            if (!FindBestPathForMonitor(allPaths, "LC34G55", 0u, out primaryPath))
            {
                statusMessage = "Switch to Main Screen ONLY mode first to bounce Stage 360 HDMI.";
                return false;
            }

            DISPLAYCONFIG_PATH_INFO stagePath;
            if (!FindBestPathForMonitor(allPaths, "STAGE 360", 1u, out stagePath))
            {
                statusMessage = "Stage 360 HDMI not detected by Windows (press Power on Creative remote if deep asleep).";
                return false;
            }

            uint primaryOrigSrcId;
            DISPLAYCONFIG_MODE_INFO primaryTgtMode;
            bool hasPrimaryTgtMode;
            FindTargetModeAndSource(
                activePaths, activeModes, allPaths, allModes,
                primaryPath.targetInfo.adapterId, primaryPath.targetInfo.id, primaryPath.sourceInfo.id,
                out primaryOrigSrcId, out primaryTgtMode, out hasPrimaryTgtMode);

            DISPLAYCONFIG_MODE_INFO emptyMode = new DISPLAYCONFIG_MODE_INFO();
            DISPLAYCONFIG_PATH_INFO emptyPath = new DISPLAYCONFIG_PATH_INFO();
            DISPLAYCONFIG_PATH_INFO[] pathArr;
            DISPLAYCONFIG_MODE_INFO[] modeArr;
            uint applyFlagsNoDb = SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES;

            // Phase 1: temporarily drop Stage 360 display path to reset HDMI TMDS clock on H1
            BuildTopologyPathsAndModes(
                primaryPath, 0u, 3440u, 1440u, 165u, primaryTgtMode, hasPrimaryTgtMode,
                false, emptyPath, 1u, 0u, 0u, 0u, 0, 0, emptyMode, false,
                true, DISPLAYCONFIG_SCALING_IDENTITY, false,
                out pathArr, out modeArr);
            int dropErr = SetDisplayConfig((uint)pathArr.Length, pathArr, (uint)modeArr.Length, modeArr, applyFlagsNoDb);
            if (dropErr != ERROR_SUCCESS)
            {
                BuildTopologyPathsAndModes(
                    primaryPath, primaryOrigSrcId, 3440u, 1440u, 165u, primaryTgtMode, hasPrimaryTgtMode,
                    false, emptyPath, 1u, 0u, 0u, 0u, 0, 0, emptyMode, false,
                    false, DISPLAYCONFIG_SCALING_IDENTITY, true,
                    out pathArr, out modeArr);
                SetDisplayConfig((uint)pathArr.Length, pathArr, (uint)modeArr.Length, modeArr, applyFlagsNoDb);
            }

            Thread.Sleep(900);

            // Phase 2: re-enable Stage 360 display path to force fresh HDMI + Audio InfoFrame handshake
            bool reOk = ApplyDynamicProfile(ConfigManager.ProfileMain, config, out statusMessage);
            if (!reOk)
            {
                reOk = ApplyProfile(ConfigManager.ProfileMain, config, out statusMessage);
            }
            if (reOk)
            {
                Thread.Sleep(1100);
            }
            return reOk;
        }

        private static bool ApplyDynamicProfile(string profileName, AppConfig config, out string statusMessage)
        {
            statusMessage = "";

            DISPLAYCONFIG_PATH_INFO[] activePaths;
            DISPLAYCONFIG_MODE_INFO[] activeModes;
            QueryDisplayPaths(QDC_ONLY_ACTIVE_PATHS, out activePaths, out activeModes);

            DISPLAYCONFIG_PATH_INFO[] allPaths;
            DISPLAYCONFIG_MODE_INFO[] allModes;
            int queryErr = QueryDisplayPaths(QDC_ALL_PATHS, out allPaths, out allModes);
            if (queryErr != ERROR_SUCCESS || allPaths.Length == 0)
            {
                statusMessage = string.Format("QueryDisplayConfig(QDC_ALL_PATHS) failed with error {0}.", queryErr);
                return false;
            }

            bool isGalactic = string.Equals(profileName, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase);
            bool isF1 = string.Equals(profileName, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase);
            bool isRig = isF1 || isGalactic;

            // Profile targets based on user's monitor layout
            string primaryToken = isRig ? "C49RG9" : "LC34G55";
            uint primaryW = isRig ? 5120u : 3440u;
            uint primaryH = 1440u;
            uint primaryHz = isRig ? 120u : 165u;

            string secondaryToken = isRig ? "P2422" : "STAGE 360";
            uint secondaryW = isRig ? 1920u : 3840u;
            uint secondaryH = isRig ? 1080u : 2160u;
            uint secondaryHz = isRig ? 60u : 30u;
            int secondaryX = isRig ? 1600 : 3440;
            int secondaryY = isRig ? -1080 : -2160;

            DISPLAYCONFIG_PATH_INFO primaryPath;
            bool hasPrimary = FindBestPathForMonitor(allPaths, primaryToken, 0u, out primaryPath);
            if (!hasPrimary && isRig)
            {
                hasPrimary = FindBestPathForMonitor(allPaths, "SAMSUNG", 0u, out primaryPath);
            }

            if (!hasPrimary)
            {
                statusMessage = string.Format("Primary monitor matching '{0}' not detected as connected.", primaryToken);
                return false;
            }

            uint secondarySourceId = primaryPath.sourceInfo.id == 0u ? 1u : 0u;
            DISPLAYCONFIG_PATH_INFO secondaryPath = new DISPLAYCONFIG_PATH_INFO();
            bool hasSecondary = FindBestPathForMonitor(allPaths, secondaryToken, secondarySourceId, out secondaryPath);
            if (!hasSecondary && isRig)
            {
                hasSecondary = FindBestPathForMonitor(allPaths, "DELL", secondarySourceId, out secondaryPath);
            }

            uint primaryOrigSrcId;
            DISPLAYCONFIG_MODE_INFO primaryTgtMode;
            bool hasPrimaryTgtMode;
            FindTargetModeAndSource(
                activePaths, activeModes, allPaths, allModes,
                primaryPath.targetInfo.adapterId, primaryPath.targetInfo.id, primaryPath.sourceInfo.id,
                out primaryOrigSrcId, out primaryTgtMode, out hasPrimaryTgtMode);

            uint secondaryOrigSrcId = primaryOrigSrcId == 0u ? 1u : 0u;
            DISPLAYCONFIG_MODE_INFO secondaryTgtMode = new DISPLAYCONFIG_MODE_INFO();
            bool hasSecondaryTgtMode = false;
            if (hasSecondary)
            {
                FindTargetModeAndSource(
                    activePaths, activeModes, allPaths, allModes,
                    secondaryPath.targetInfo.adapterId, secondaryPath.targetInfo.id, secondaryPath.sourceInfo.id,
                    out secondaryOrigSrcId, out secondaryTgtMode, out hasSecondaryTgtMode);
                if (secondaryOrigSrcId == primaryOrigSrcId)
                {
                    secondaryOrigSrcId = primaryOrigSrcId == 0u ? 1u : 0u;
                }
            }

            DISPLAYCONFIG_PATH_INFO[] pathArr;
            DISPLAYCONFIG_MODE_INFO[] modeArr;

            // Attempt 1: sourceId 0 & 1, exact TARGET + SOURCE modes, IDENTITY scaling, save to database
            BuildTopologyPathsAndModes(
                primaryPath, 0u, primaryW, primaryH, primaryHz, primaryTgtMode, hasPrimaryTgtMode,
                hasSecondary, secondaryPath, 1u, secondaryW, secondaryH, secondaryHz, secondaryX, secondaryY, secondaryTgtMode, hasSecondaryTgtMode,
                true, DISPLAYCONFIG_SCALING_IDENTITY, false,
                out pathArr, out modeArr);
            uint applyFlagsWithDb = SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES | SDC_SAVE_TO_DATABASE;
            uint applyFlagsNoDb = SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES;

            int setErr = SetDisplayConfig((uint)pathArr.Length, pathArr, (uint)modeArr.Length, modeArr, applyFlagsWithDb);

            // Attempt 2: keep active/current source IDs (e.g. 3 and 2), exact TARGET + SOURCE modes
            if (setErr != ERROR_SUCCESS)
            {
                BuildTopologyPathsAndModes(
                    primaryPath, primaryOrigSrcId, primaryW, primaryH, primaryHz, primaryTgtMode, hasPrimaryTgtMode,
                    hasSecondary, secondaryPath, secondaryOrigSrcId, secondaryW, secondaryH, secondaryHz, secondaryX, secondaryY, secondaryTgtMode, hasSecondaryTgtMode,
                    true, DISPLAYCONFIG_SCALING_IDENTITY, false,
                    out pathArr, out modeArr);
                setErr = SetDisplayConfig((uint)pathArr.Length, pathArr, (uint)modeArr.Length, modeArr, applyFlagsNoDb);
            }

            // Attempt 3: invalid target modeIdx + IDENTITY scaling + wildcard refresh rate (0/0)
            if (setErr != ERROR_SUCCESS)
            {
                BuildTopologyPathsAndModes(
                    primaryPath, 0u, primaryW, primaryH, primaryHz, primaryTgtMode, hasPrimaryTgtMode,
                    hasSecondary, secondaryPath, 1u, secondaryW, secondaryH, secondaryHz, secondaryX, secondaryY, secondaryTgtMode, hasSecondaryTgtMode,
                    false, DISPLAYCONFIG_SCALING_IDENTITY, true,
                    out pathArr, out modeArr);
                setErr = SetDisplayConfig((uint)pathArr.Length, pathArr, (uint)modeArr.Length, modeArr, applyFlagsNoDb);
            }

            if (setErr == ERROR_SUCCESS)
            {
                if (config != null)
                {
                    string snapMsg;
                    CaptureCurrentLayoutSnapshot(profileName, config, out snapMsg);
                }
                statusMessage = hasSecondary
                    ? string.Format("Applied '{0}' ({1} + {2}).", profileName, primaryToken, secondaryToken)
                    : string.Format("Applied '{0}' ({1} only; secondary not connected).", profileName, primaryToken);
                return true;
            }

            statusMessage = string.Format("SetDisplayConfig failed with Win32 error {0}.", setErr);
            return false;
        }

        private static void FindTargetModeAndSource(
            DISPLAYCONFIG_PATH_INFO[] activePaths,
            DISPLAYCONFIG_MODE_INFO[] activeModes,
            DISPLAYCONFIG_PATH_INFO[] allPaths,
            DISPLAYCONFIG_MODE_INFO[] allModes,
            LUID adapterId,
            uint targetId,
            uint fallbackSourceId,
            out uint activeSourceId,
            out DISPLAYCONFIG_MODE_INFO tgtMode,
            out bool hasTgtMode)
        {
            activeSourceId = fallbackSourceId;
            tgtMode = new DISPLAYCONFIG_MODE_INFO();
            hasTgtMode = false;

            if (activePaths != null)
            {
                for (int i = 0; i < activePaths.Length; i++)
                {
                    DISPLAYCONFIG_PATH_INFO p = activePaths[i];
                    if (p.targetInfo.id == targetId &&
                        p.targetInfo.adapterId.LowPart == adapterId.LowPart &&
                        p.targetInfo.adapterId.HighPart == adapterId.HighPart)
                    {
                        activeSourceId = p.sourceInfo.id;
                        uint tidx = p.targetInfo.modeInfoIdx;
                        if (activeModes != null && tidx < (uint)activeModes.Length &&
                            activeModes[tidx].infoType == DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
                        {
                            tgtMode = activeModes[tidx];
                            hasTgtMode = true;
                        }
                        return;
                    }
                }
            }

            if (allPaths != null)
            {
                for (int i = 0; i < allPaths.Length; i++)
                {
                    DISPLAYCONFIG_PATH_INFO p = allPaths[i];
                    if (p.targetInfo.id == targetId &&
                        p.targetInfo.adapterId.LowPart == adapterId.LowPart &&
                        p.targetInfo.adapterId.HighPart == adapterId.HighPart)
                    {
                        uint tidx = p.targetInfo.modeInfoIdx;
                        if (allModes != null && tidx < (uint)allModes.Length &&
                            allModes[tidx].infoType == DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
                        {
                            tgtMode = allModes[tidx];
                            hasTgtMode = true;
                            return;
                        }
                    }
                }
            }
        }

        private static void BuildTopologyPathsAndModes(
            DISPLAYCONFIG_PATH_INFO pPath,
            uint pSrcId,
            uint pW,
            uint pH,
            uint pHz,
            DISPLAYCONFIG_MODE_INFO pTgtMode,
            bool hasPTgtMode,
            bool hasSec,
            DISPLAYCONFIG_PATH_INFO sPath,
            uint sSrcId,
            uint sW,
            uint sH,
            uint sHz,
            int sX,
            int sY,
            DISPLAYCONFIG_MODE_INFO sTgtMode,
            bool hasSTgtMode,
            bool includeTargetModes,
            uint scaling,
            bool wildcardHz,
            out DISPLAYCONFIG_PATH_INFO[] outPaths,
            out DISPLAYCONFIG_MODE_INFO[] outModes)
        {
            List<DISPLAYCONFIG_PATH_INFO> newPaths = new List<DISPLAYCONFIG_PATH_INFO>();
            List<DISPLAYCONFIG_MODE_INFO> newModes = new List<DISPLAYCONFIG_MODE_INFO>();

            if (includeTargetModes && hasPTgtMode)
            {
                int pTgtIdx = newModes.Count;
                newModes.Add(pTgtMode);
                pPath.targetInfo.modeInfoIdx = (uint)pTgtIdx;
            }
            else
            {
                pPath.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            }

            DISPLAYCONFIG_MODE_INFO primarySourceMode = new DISPLAYCONFIG_MODE_INFO();
            primarySourceMode.infoType = DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE;
            primarySourceMode.id = pSrcId;
            primarySourceMode.adapterId = pPath.sourceInfo.adapterId;
            primarySourceMode.sourceMode.width = pW;
            primarySourceMode.sourceMode.height = pH;
            primarySourceMode.sourceMode.pixelFormat = DISPLAYCONFIG_PIXELFORMAT_32BPP;
            primarySourceMode.sourceMode.position = new POINTL { x = 0, y = 0 };
            int pSrcModeIdx = newModes.Count;
            newModes.Add(primarySourceMode);

            pPath.flags = DISPLAYCONFIG_PATH_ACTIVE;
            pPath.sourceInfo.id = pSrcId;
            pPath.sourceInfo.modeInfoIdx = (uint)pSrcModeIdx;
            pPath.targetInfo.rotation = DISPLAYCONFIG_ROTATION_IDENTITY;
            pPath.targetInfo.scaling = scaling;
            pPath.targetInfo.scanLineOrdering = DISPLAYCONFIG_SCANLINE_ORDERING_PROGRESSIVE;
            pPath.targetInfo.refreshRate = wildcardHz
                ? new DISPLAYCONFIG_RATIONAL { Numerator = 0u, Denominator = 0u }
                : new DISPLAYCONFIG_RATIONAL { Numerator = pHz * 1000u, Denominator = 1000u };
            newPaths.Add(pPath);

            if (hasSec)
            {
                if (includeTargetModes && hasSTgtMode)
                {
                    int sTgtIdx = newModes.Count;
                    newModes.Add(sTgtMode);
                    sPath.targetInfo.modeInfoIdx = (uint)sTgtIdx;
                }
                else
                {
                    sPath.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
                }

                DISPLAYCONFIG_MODE_INFO secondarySourceMode = new DISPLAYCONFIG_MODE_INFO();
                secondarySourceMode.infoType = DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE;
                secondarySourceMode.id = sSrcId;
                secondarySourceMode.adapterId = sPath.sourceInfo.adapterId;
                secondarySourceMode.sourceMode.width = sW;
                secondarySourceMode.sourceMode.height = sH;
                secondarySourceMode.sourceMode.pixelFormat = DISPLAYCONFIG_PIXELFORMAT_32BPP;
                secondarySourceMode.sourceMode.position = new POINTL { x = sX, y = sY };
                int sSrcModeIdx = newModes.Count;
                newModes.Add(secondarySourceMode);

                sPath.flags = DISPLAYCONFIG_PATH_ACTIVE;
                sPath.sourceInfo.id = sSrcId;
                sPath.sourceInfo.modeInfoIdx = (uint)sSrcModeIdx;
                sPath.targetInfo.rotation = DISPLAYCONFIG_ROTATION_IDENTITY;
                sPath.targetInfo.scaling = scaling;
                sPath.targetInfo.scanLineOrdering = DISPLAYCONFIG_SCANLINE_ORDERING_PROGRESSIVE;
                sPath.targetInfo.refreshRate = wildcardHz
                    ? new DISPLAYCONFIG_RATIONAL { Numerator = 0u, Denominator = 0u }
                    : new DISPLAYCONFIG_RATIONAL { Numerator = sHz * 1000u, Denominator = 1000u };
                newPaths.Add(sPath);
            }

            outPaths = newPaths.ToArray();
            outModes = newModes.ToArray();
        }

        private static bool FindBestPathForMonitor(
            DISPLAYCONFIG_PATH_INFO[] allPaths,
            string friendlyToken,
            uint preferredSourceId,
            out DISPLAYCONFIG_PATH_INFO bestPath)
        {
            bestPath = new DISPLAYCONFIG_PATH_INFO();
            bool foundAny = false;
            string tokenUpper = friendlyToken.ToUpperInvariant();

            for (int i = 0; i < allPaths.Length; i++)
            {
                DISPLAYCONFIG_PATH_INFO p = allPaths[i];
                if (!p.targetInfo.targetAvailable)
                {
                    continue;
                }

                string name = GetTargetFriendlyName(p.targetInfo.adapterId, p.targetInfo.id);
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                if (name.ToUpperInvariant().Contains(tokenUpper))
                {
                    if (!foundAny)
                    {
                        bestPath = p;
                        foundAny = true;
                    }
                    if (p.sourceInfo.id == preferredSourceId)
                    {
                        bestPath = p;
                        return true;
                    }
                }
            }

            return foundAny;
        }

        private static int QueryDisplayPaths(
            uint flags,
            out DISPLAYCONFIG_PATH_INFO[] paths,
            out DISPLAYCONFIG_MODE_INFO[] modes)
        {
            paths = new DISPLAYCONFIG_PATH_INFO[0];
            modes = new DISPLAYCONFIG_MODE_INFO[0];

            uint pathCount;
            uint modeCount;
            int err = GetDisplayConfigBufferSizes(flags, out pathCount, out modeCount);
            if (err != ERROR_SUCCESS)
            {
                return err;
            }

            if (pathCount == 0)
            {
                return ERROR_SUCCESS;
            }

            paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            modes = new DISPLAYCONFIG_MODE_INFO[modeCount > 0 ? modeCount : 1];

            err = QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
            if (err != ERROR_SUCCESS)
            {
                paths = new DISPLAYCONFIG_PATH_INFO[0];
                modes = new DISPLAYCONFIG_MODE_INFO[0];
                return err;
            }

            if (pathCount < paths.Length)
            {
                Array.Resize(ref paths, (int)pathCount);
            }
            if (modeCount < modes.Length)
            {
                Array.Resize(ref modes, (int)modeCount);
            }

            return ERROR_SUCCESS;
        }

        private static MonitorTargetInfo BuildMonitorInfo(
            DISPLAYCONFIG_PATH_INFO path,
            DISPLAYCONFIG_MODE_INFO[] modes,
            bool isActive)
        {
            MonitorTargetInfo info = new MonitorTargetInfo();
            info.AdapterLowPart = path.targetInfo.adapterId.LowPart;
            info.AdapterHighPart = path.targetInfo.adapterId.HighPart;
            info.TargetId = path.targetInfo.id;
            info.SourceId = path.sourceInfo.id;
            info.IsActive = isActive && ((path.flags & DISPLAYCONFIG_PATH_ACTIVE) != 0);
            info.TargetAvailable = path.targetInfo.targetAvailable;
            info.FriendlyName = GetTargetFriendlyName(path.targetInfo.adapterId, path.targetInfo.id);
            info.DevicePath = GetTargetDevicePath(path.targetInfo.adapterId, path.targetInfo.id);
            info.GdiDeviceName = GetSourceGdiName(path.sourceInfo.adapterId, path.sourceInfo.id);

            if (path.targetInfo.refreshRate.Denominator > 0)
            {
                info.RefreshRateHz = Math.Round(
                    (double)path.targetInfo.refreshRate.Numerator / (double)path.targetInfo.refreshRate.Denominator, 1);
            }

            if (info.IsActive && modes != null && path.sourceInfo.modeInfoIdx < (uint)modes.Length)
            {
                DISPLAYCONFIG_MODE_INFO sm = modes[path.sourceInfo.modeInfoIdx];
                if (sm.infoType == DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
                {
                    info.Width = sm.sourceMode.width;
                    info.Height = sm.sourceMode.height;
                    info.PosX = sm.sourceMode.position.x;
                    info.PosY = sm.sourceMode.position.y;
                    info.IsPrimary = info.PosX == 0 && info.PosY == 0;
                }
            }

            return info;
        }

        private static string GetTargetFriendlyName(LUID adapterId, uint targetId)
        {
            DISPLAYCONFIG_TARGET_DEVICE_NAME targetName = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
            targetName.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
            targetName.header.size = Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_DEVICE_NAME));
            targetName.header.adapterId = adapterId;
            targetName.header.id = targetId;

            if (DisplayConfigGetDeviceInfo(ref targetName) == ERROR_SUCCESS)
            {
                return (targetName.monitorFriendlyDeviceName ?? "").Trim();
            }
            return "";
        }

        private static string GetTargetDevicePath(LUID adapterId, uint targetId)
        {
            DISPLAYCONFIG_TARGET_DEVICE_NAME targetName = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
            targetName.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
            targetName.header.size = Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_DEVICE_NAME));
            targetName.header.adapterId = adapterId;
            targetName.header.id = targetId;

            if (DisplayConfigGetDeviceInfo(ref targetName) == ERROR_SUCCESS)
            {
                return (targetName.monitorDevicePath ?? "").Trim();
            }
            return "";
        }

        private static string GetSourceGdiName(LUID adapterId, uint sourceId)
        {
            DISPLAYCONFIG_SOURCE_DEVICE_NAME sourceName = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
            sourceName.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
            sourceName.header.size = Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME));
            sourceName.header.adapterId = adapterId;
            sourceName.header.id = sourceId;

            if (DisplayConfigGetDeviceInfo(ref sourceName) == ERROR_SUCCESS)
            {
                return (sourceName.viewGdiDeviceName ?? "").Trim();
            }
            return "";
        }

        private static string MakeTargetKey(LUID adapterId, uint targetId)
        {
            return string.Format("{0}:{1}:{2}", adapterId.HighPart, adapterId.LowPart, targetId);
        }

        private static byte[] StructArrayToBytes<T>(T[] arr) where T : struct
        {
            if (arr == null || arr.Length == 0)
            {
                return new byte[0];
            }

            int itemSize = Marshal.SizeOf(typeof(T));
            byte[] bytes = new byte[itemSize * arr.Length];
            IntPtr ptr = Marshal.AllocHGlobal(itemSize);
            try
            {
                for (int i = 0; i < arr.Length; i++)
                {
                    Marshal.StructureToPtr(arr[i], ptr, false);
                    Marshal.Copy(ptr, bytes, i * itemSize, itemSize);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
            return bytes;
        }

        private static T[] BytesToStructArray<T>(byte[] bytes, int count) where T : struct
        {
            if (bytes == null || bytes.Length == 0 || count <= 0)
            {
                return new T[0];
            }

            int itemSize = Marshal.SizeOf(typeof(T));
            if (bytes.Length < itemSize * count)
            {
                count = bytes.Length / itemSize;
            }

            T[] result = new T[count];
            IntPtr ptr = Marshal.AllocHGlobal(itemSize);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    Marshal.Copy(bytes, i * itemSize, ptr, itemSize);
                    result[i] = (T)Marshal.PtrToStructure(ptr, typeof(T));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
            return result;
        }
    }
}
