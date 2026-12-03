using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GamingRigController
{
    public class AudioEndpointInfo
    {
        public string Id { get; set; }
        public string FriendlyName { get; set; }
        public bool IsDefault { get; set; }
        public bool IsDefaultComm { get; set; }
        public bool IsBassShaker { get; set; }
        public bool IsMuted { get; set; }
        public int Channels { get; set; }
        public int SampleRate { get; set; }
        public string FormatTag { get; set; }

        public AudioEndpointInfo()
        {
            Id = "";
            FriendlyName = "";
            FormatTag = "";
        }
    }

    public static class AudioManager
    {
        private const int ERender = 0;
        private const int ECapture = 1;
        private const uint DEVICE_STATE_ACTIVE = 0x00000001;
        private const uint CLSCTX_ALL = 0x17;
        private const int STGM_READ = 0;

        private const int ERoleConsole = 0;
        private const int ERoleMultimedia = 1;
        private const int ERoleCommunications = 2;

        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid CLSID_PolicyConfigClient = new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private static readonly Guid FMTID_AudioEngine = new Guid("F19F064D-082C-4E27-BC73-6882A1BB8E4C");
        private static readonly Guid FMTID_SpatialOptions = new Guid("A45429A4-AA63-4480-B7F8-3F2552DAEE93");
        private static readonly Guid FMTID_SpatialActiveConfig = new Guid("908DBA32-EDFF-4C28-8E45-C918561F6748");
        private static readonly Guid FMTID_SpatialBlobConfig = new Guid("FD8A7B27-0B18-4025-AB1C-BDD6B32E1604");
        private static readonly Guid FMTID_SpatialEncoderGuid = new Guid("8A845654-D6C3-4CD7-B4EB-243D4BD99032");
        private static readonly Guid GUID_DolbyAtmosHomeTheater = new Guid("A289735D-FA3E-4E35-9D7D-B6F896ACB2E7");
        private static readonly Guid KSDATAFORMAT_SUBTYPE_PCM = new Guid("00000001-0000-0010-8000-00AA00389B71");
        private static readonly Guid KSDATAFORMAT_SUBTYPE_IEEE_FLOAT = new Guid("00000003-0000-0010-8000-00AA00389B71");
        private static readonly Guid KSDATAFORMAT_SUBTYPE_IEC61937_DOLBY_MLP = new Guid("0000000C-0CEA-0010-8000-00AA00389B71");

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPVARIANT
        {
            public ushort vt;
            public ushort wReserved1;
            public ushort wReserved2;
            public ushort wReserved3;
            public IntPtr p;
            public IntPtr p2;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        private const uint CALLBACK_NULL = 0x00000000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WAVEOUTCAPSW
        {
            public ushort wMid;
            public ushort wPid;
            public uint vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint dwFormats;
            public ushort wChannels;
            public ushort wReserved1;
            public uint dwSupport;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")]
        private static extern uint waveOutGetNumDevs();

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern uint waveOutGetDevCapsW(IntPtr uDeviceID, out WAVEOUTCAPSW pwoc, uint cbwoc);

        [DllImport("winmm.dll")]
        private static extern uint waveOutOpen(
            out IntPtr phwo,
            uint uDeviceID,
            ref WAVEFORMATEX pwfx,
            IntPtr dwCallback,
            IntPtr dwInstance,
            uint fdwOpen);

        [DllImport("winmm.dll")]
        private static extern uint waveOutPrepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern uint waveOutWrite(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern uint waveOutUnprepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern uint waveOutReset(IntPtr hwo);

        [DllImport("winmm.dll")]
        private static extern uint waveOutClose(IntPtr hwo);

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig]
            int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);
            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
            [PreserveSig]
            int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
            [PreserveSig]
            int RegisterEndpointNotificationCallback(IntPtr pClient);
            [PreserveSig]
            int UnregisterEndpointNotificationCallback(IntPtr pClient);
        }

        [ComImport]
        [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            [PreserveSig]
            int GetCount(out uint pcDevices);
            [PreserveSig]
            int Item(uint nDevice, out IMMDevice ppDevice);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            [PreserveSig]
            int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
            [PreserveSig]
            int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
            [PreserveSig]
            int GetState(out uint pdwState);
        }

        [ComImport]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig]
            int GetCount(out uint cProps);
            [PreserveSig]
            int GetAt(uint iProp, out PROPERTYKEY pkey);
            [PreserveSig]
            int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
            [PreserveSig]
            int SetValue(ref PROPERTYKEY key, ref PROPVARIANT propvar);
            [PreserveSig]
            int Commit();
        }

        [ComImport]
        [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr ppFormat);
            [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, IntPtr ppFormat);
            [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);
            [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pEndpointFormat, IntPtr MixFormat);
            [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
            [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pmftPeriod);
            [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pMode);
            [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr mode);
            [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, ref PROPERTYKEY key, out PROPVARIANT pv);
            [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, ref PROPERTYKEY key, ref PROPVARIANT pv);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int role);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bVisible);
        }

        [ComImport]
        [Guid("6BE54BE8-A068-4875-A49D-0C2966473611")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig10
        {
            [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr ppFormat);
            [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, IntPtr ppFormat);
            [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);
            [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pEndpointFormat, IntPtr MixFormat);
            [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
            [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pmftPeriod);
            [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pMode);
            [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr mode);
            [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, ref PROPERTYKEY key, out PROPVARIANT pv);
            [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, ref PROPERTYKEY key, ref PROPVARIANT pv);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int role);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bVisible);
        }

        [ComImport]
        [Guid("568B9108-44BF-40B4-9006-86AFE5B5A620")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfigVista
        {
            [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr ppFormat);
            [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, IntPtr ppFormat);
            [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pEndpointFormat, IntPtr MixFormat);
            [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
            [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pmftPeriod);
            [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pMode);
            [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr mode);
            [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, ref PROPERTYKEY key, out PROPVARIANT pv);
            [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, ref PROPERTYKEY key, ref PROPVARIANT pv);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int role);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bVisible);
        }

        [ComImport]
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr pNotify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr pNotify);
            [PreserveSig] int GetChannelCount(out uint pnChannelCount);
            [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);
            [PreserveSig] int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            [PreserveSig] int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        public static List<AudioEndpointInfo> GetPlaybackDevices(AppConfig config)
        {
            return EnumerateEndpoints(ERender, config);
        }

        public static List<AudioEndpointInfo> GetRecordingDevices()
        {
            return EnumerateEndpoints(ECapture, null);
        }

        private static List<AudioEndpointInfo> EnumerateEndpoints(int dataFlow, AppConfig config)
        {
            List<AudioEndpointInfo> devices = new List<AudioEndpointInfo>();
            string shakerPattern = config != null ? config.BassShakerPattern : "USB2.0|USB 2.0|USB Audio";

            IMMDeviceEnumerator enumerator = null;
            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                if (enumType == null)
                {
                    return devices;
                }
                enumerator = Activator.CreateInstance(enumType) as IMMDeviceEnumerator;
                if (enumerator == null)
                {
                    return devices;
                }

                string defaultId = GetDefaultDeviceId(enumerator, dataFlow, ERoleMultimedia);
                string defaultCommId = GetDefaultDeviceId(enumerator, dataFlow, ERoleCommunications);

                IMMDeviceCollection collection;
                if (enumerator.EnumAudioEndpoints(dataFlow, DEVICE_STATE_ACTIVE, out collection) != 0 || collection == null)
                {
                    return devices;
                }

                uint count;
                if (collection.GetCount(out count) != 0)
                {
                    return devices;
                }

                for (uint i = 0; i < count; i++)
                {
                    IMMDevice dev;
                    if (collection.Item(i, out dev) != 0 || dev == null)
                    {
                        continue;
                    }

                    try
                    {
                        string id;
                        if (dev.GetId(out id) != 0 || string.IsNullOrEmpty(id))
                        {
                            continue;
                        }

                        string name = GetDeviceFriendlyName(dev);
                        AudioEndpointInfo info = new AudioEndpointInfo();
                        info.Id = id;
                        info.FriendlyName = name;
                        info.IsDefault = string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase);
                        info.IsDefaultComm = string.Equals(id, defaultCommId, StringComparison.OrdinalIgnoreCase);
                        info.IsBassShaker = (dataFlow == ERender) && MatchesAnyToken(name, shakerPattern);
                        info.IsMuted = GetEndpointMute(dev);
                        devices.Add(info);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(dev);
                    }
                }

                Marshal.ReleaseComObject(collection);
            }
            catch
            {
                // Return whatever endpoints were found
            }
            finally
            {
                if (enumerator != null)
                {
                    try { Marshal.ReleaseComObject(enumerator); } catch { }
                }
            }

            return devices;
        }

        public static bool SetDefaultPlaybackDevice(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return false;
            }

            object clientObj = null;
            try
            {
                Type policyType = Type.GetTypeFromCLSID(CLSID_PolicyConfigClient);
                if (policyType == null)
                {
                    return false;
                }
                clientObj = Activator.CreateInstance(policyType);
                if (clientObj == null)
                {
                    return false;
                }

                IPolicyConfig p7 = clientObj as IPolicyConfig;
                if (p7 != null)
                {
                    int hr0 = p7.SetDefaultEndpoint(deviceId, ERoleConsole);
                    int hr1 = p7.SetDefaultEndpoint(deviceId, ERoleMultimedia);
                    int hr2 = p7.SetDefaultEndpoint(deviceId, ERoleCommunications);
                    return hr0 == 0 || hr1 == 0 || hr2 == 0;
                }

                IPolicyConfig10 p10 = clientObj as IPolicyConfig10;
                if (p10 != null)
                {
                    int hr0 = p10.SetDefaultEndpoint(deviceId, ERoleConsole);
                    int hr1 = p10.SetDefaultEndpoint(deviceId, ERoleMultimedia);
                    int hr2 = p10.SetDefaultEndpoint(deviceId, ERoleCommunications);
                    return hr0 == 0 || hr1 == 0 || hr2 == 0;
                }

                IPolicyConfigVista pv = clientObj as IPolicyConfigVista;
                if (pv != null)
                {
                    int hr0 = pv.SetDefaultEndpoint(deviceId, ERoleConsole);
                    int hr1 = pv.SetDefaultEndpoint(deviceId, ERoleMultimedia);
                    int hr2 = pv.SetDefaultEndpoint(deviceId, ERoleCommunications);
                    return hr0 == 0 || hr1 == 0 || hr2 == 0;
                }
            }
            catch
            {
                return false;
            }
            finally
            {
                if (clientObj != null)
                {
                    try { Marshal.ReleaseComObject(clientObj); } catch { }
                }
            }

            return false;
        }

        public static bool SwitchAudioForProfile(string profileName, AppConfig config, out string matchedDeviceName)
        {
            matchedDeviceName = "";
            if (config == null)
            {
                return false;
            }

            bool isRig = string.Equals(profileName, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(profileName, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase);
            string pattern = isRig ? config.F1AudioPattern : config.MainAudioPattern;

            List<AudioEndpointInfo> devices = GetPlaybackDevices(config);
            for (int i = 0; i < devices.Count; i++)
            {
                AudioEndpointInfo d = devices[i];
                if (d.IsBassShaker)
                {
                    // Never allow Windows default playback to hijack the SimHub bass shaker DAC
                    continue;
                }
                if (MatchesAnyToken(d.FriendlyName, pattern))
                {
                    bool ok = SetDefaultPlaybackDevice(d.Id);
                    matchedDeviceName = d.FriendlyName;
                    return ok;
                }
            }

            return false;
        }

        public static bool QuickToggleAudio(AppConfig config, out string newDeviceName)
        {
            newDeviceName = "";
            if (config == null)
            {
                return false;
            }

            List<AudioEndpointInfo> devices = GetPlaybackDevices(config);
            AudioEndpointInfo mainDev = FindMatchingNonShaker(devices, config.MainAudioPattern);
            AudioEndpointInfo f1Dev = FindMatchingNonShaker(devices, config.F1AudioPattern);

            AudioEndpointInfo currentDefault = null;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].IsDefault)
                {
                    currentDefault = devices[i];
                    break;
                }
            }

            AudioEndpointInfo target = null;
            if (currentDefault != null && mainDev != null && string.Equals(currentDefault.Id, mainDev.Id, StringComparison.OrdinalIgnoreCase))
            {
                target = f1Dev;
            }
            else if (currentDefault != null && f1Dev != null && string.Equals(currentDefault.Id, f1Dev.Id, StringComparison.OrdinalIgnoreCase))
            {
                target = mainDev;
            }
            else
            {
                target = mainDev != null ? mainDev : f1Dev;
            }

            if (target == null)
            {
                return false;
            }

            newDeviceName = target.FriendlyName;
            return SetDefaultPlaybackDevice(target.Id);
        }

        public static bool WakeStage360Audio(AppConfig config, out string statusMessage)
        {
            statusMessage = "";
            string matchedName;
            if (!SwitchAudioForProfile(ConfigManager.ProfileMain, config, out matchedName))
            {
                statusMessage = "Stage 360 audio endpoint not active after HDMI bounce.";
                return false;
            }

            string mainPattern = config != null ? config.MainAudioPattern : "Stage 360";
            List<AudioEndpointInfo> devices = GetPlaybackDevices(config);
            AudioEndpointInfo stage = FindMatchingNonShaker(devices, mainPattern);
            if (stage != null && stage.IsMuted)
            {
                SetEndpointMute(stage.Id, false);
            }

            string toneDetail;
            if (PlayStage360WakeTone(config, out toneDetail))
            {
                statusMessage = "Bounced Stage 360 HDMI H1 & sent wake audio pulse to " + matchedName + ".";
                return true;
            }

            statusMessage = "Stage 360 H1 reset complete (default -> " + matchedName + "; " + toneDetail + ").";
            return true;
        }

        private static bool PlayStage360WakeTone(AppConfig config, out string detail)
        {
            detail = "";
            string mainPattern = config != null ? config.MainAudioPattern : "Stage 360";
            string shakerPattern = config != null ? config.BassShakerPattern : "USB2.0|USB 2.0|USB Audio";

            uint targetIdx = uint.MaxValue;
            uint count = waveOutGetNumDevs();
            uint structSize = (uint)Marshal.SizeOf(typeof(WAVEOUTCAPSW));
            for (uint i = 0; i < count; i++)
            {
                WAVEOUTCAPSW caps;
                if (waveOutGetDevCapsW((IntPtr)i, out caps, structSize) == 0 && !string.IsNullOrEmpty(caps.szPname))
                {
                    if (!MatchesAnyToken(caps.szPname, shakerPattern) && MatchesAnyToken(caps.szPname, mainPattern))
                    {
                        targetIdx = i;
                        break;
                    }
                }
            }

            if (targetIdx == uint.MaxValue)
            {
                detail = "waveOut device not listed yet";
                return false;
            }

            IntPtr hwo = IntPtr.Zero;
            IntPtr hdrPtr = IntPtr.Zero;
            GCHandle pcmPin = new GCHandle();
            bool prepared = false;

            try
            {
                const int sampleRate = 48000;
                const int totalSamples = 31200; // 650 ms
                byte[] pcm = new byte[totalSamples * 4];
                int fadeSamples = 1440; // 30 ms smooth envelope

                for (int n = 0; n < totalSamples; n++)
                {
                    double env = 1.0;
                    if (n < fadeSamples)
                    {
                        env = n / (double)fadeSamples;
                    }
                    else if (n > totalSamples - fadeSamples)
                    {
                        env = (totalSamples - n) / (double)fadeSamples;
                    }

                    double t = n / (double)sampleRate;
                    double chimeFreq = t < 0.30 ? 440.0 : 659.25;
                    double sig = (0.45 * Math.Sin(2.0 * Math.PI * 50.0 * t)) +
                                 (0.35 * Math.Sin(2.0 * Math.PI * chimeFreq * t));
                    short sample = (short)(Math.Max(-1.0, Math.Min(1.0, sig * env)) * 12000.0);

                    int offset = n * 4;
                    pcm[offset] = (byte)(sample & 0xFF);
                    pcm[offset + 1] = (byte)((sample >> 8) & 0xFF);
                    pcm[offset + 2] = (byte)(sample & 0xFF);
                    pcm[offset + 3] = (byte)((sample >> 8) & 0xFF);
                }

                WAVEFORMATEX wfx = new WAVEFORMATEX();
                wfx.wFormatTag = 1; // PCM
                wfx.nChannels = 2;
                wfx.nSamplesPerSec = sampleRate;
                wfx.wBitsPerSample = 16;
                wfx.nBlockAlign = 4;
                wfx.nAvgBytesPerSec = sampleRate * 4;
                wfx.cbSize = 0;

                if (waveOutOpen(out hwo, targetIdx, ref wfx, IntPtr.Zero, IntPtr.Zero, CALLBACK_NULL) != 0 || hwo == IntPtr.Zero)
                {
                    detail = "waveOutOpen failed";
                    return false;
                }

                pcmPin = GCHandle.Alloc(pcm, GCHandleType.Pinned);
                WAVEHDR hdr = new WAVEHDR();
                hdr.lpData = pcmPin.AddrOfPinnedObject();
                hdr.dwBufferLength = (uint)pcm.Length;

                int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                hdrPtr = Marshal.AllocHGlobal(hdrSize);
                Marshal.StructureToPtr(hdr, hdrPtr, false);

                if (waveOutPrepareHeader(hwo, hdrPtr, (uint)hdrSize) != 0)
                {
                    detail = "waveOutPrepareHeader failed";
                    return false;
                }
                prepared = true;

                if (waveOutWrite(hwo, hdrPtr, (uint)hdrSize) != 0)
                {
                    detail = "waveOutWrite failed";
                    return false;
                }

                Thread.Sleep(720);
                waveOutReset(hwo);
                detail = "wake tone played";
                return true;
            }
            catch (Exception ex)
            {
                detail = ex.Message;
                return false;
            }
            finally
            {
                if (prepared && hwo != IntPtr.Zero && hdrPtr != IntPtr.Zero)
                {
                    try { waveOutUnprepareHeader(hwo, hdrPtr, (uint)Marshal.SizeOf(typeof(WAVEHDR))); } catch { }
                }
                if (hwo != IntPtr.Zero)
                {
                    try { waveOutClose(hwo); } catch { }
                }
                if (hdrPtr != IntPtr.Zero)
                {
                    try { Marshal.FreeHGlobal(hdrPtr); } catch { }
                }
                if (pcmPin.IsAllocated)
                {
                    try { pcmPin.Free(); } catch { }
                }
            }
        }

        public static AudioEndpointInfo FindMatchingNonShaker(List<AudioEndpointInfo> devices, string pattern)
        {
            if (devices == null)
            {
                return null;
            }
            for (int i = 0; i < devices.Count; i++)
            {
                if (!devices[i].IsBassShaker && MatchesAnyToken(devices[i].FriendlyName, pattern))
                {
                    return devices[i];
                }
            }
            return null;
        }

        public static AudioEndpointInfo FindBassShakerEndpoint(List<AudioEndpointInfo> devices)
        {
            if (devices == null)
            {
                return null;
            }
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].IsBassShaker)
                {
                    return devices[i];
                }
            }
            return null;
        }

        public static bool MatchesAnyToken(string name, string pipePattern)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(pipePattern))
            {
                return false;
            }

            string upperName = name.ToUpperInvariant();
            string[] tokens = pipePattern.Split('|');
            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i].Trim();
                if (!string.IsNullOrEmpty(tok) && upperName.Contains(tok.ToUpperInvariant()))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool SetEndpointMute(string deviceId, bool mute)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return false;
            }

            IMMDeviceEnumerator enumerator = null;
            IMMDevice dev = null;
            object volObj = null;
            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                if (enumType == null) return false;
                enumerator = Activator.CreateInstance(enumType) as IMMDeviceEnumerator;
                if (enumerator == null) return false;

                if (enumerator.GetDevice(deviceId, out dev) != 0 || dev == null)
                {
                    return false;
                }

                Guid iid = IID_IAudioEndpointVolume;
                if (dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out volObj) != 0 || volObj == null)
                {
                    return false;
                }

                IAudioEndpointVolume vol = volObj as IAudioEndpointVolume;
                if (vol == null) return false;

                Guid ctx = Guid.Empty;
                return vol.SetMute(mute, ref ctx) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (volObj != null) { try { Marshal.ReleaseComObject(volObj); } catch { } }
                if (dev != null) { try { Marshal.ReleaseComObject(dev); } catch { } }
                if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
            }
        }

        public static float GetMasterVolume()
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice dev = null;
            object volObj = null;
            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                if (enumType == null) return 1.0f;
                enumerator = Activator.CreateInstance(enumType) as IMMDeviceEnumerator;
                if (enumerator == null) return 1.0f;

                if (enumerator.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null)
                {
                    return 1.0f;
                }

                Guid iid = IID_IAudioEndpointVolume;
                if (dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out volObj) != 0 || volObj == null)
                {
                    return 1.0f;
                }

                IAudioEndpointVolume vol = volObj as IAudioEndpointVolume;
                if (vol == null) return 1.0f;

                float level;
                if (vol.GetMasterVolumeLevelScalar(out level) == 0)
                {
                    return level;
                }
            }
            catch
            {
            }
            finally
            {
                if (volObj != null) { try { Marshal.ReleaseComObject(volObj); } catch { } }
                if (dev != null) { try { Marshal.ReleaseComObject(dev); } catch { } }
                if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
            }
            return 1.0f;
        }

        public static bool SetMasterVolume(float level)
        {
            if (level < 0.0f) level = 0.0f;
            if (level > 1.0f) level = 1.0f;
            IMMDeviceEnumerator enumerator = null;
            IMMDevice dev = null;
            object volObj = null;
            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                if (enumType == null) return false;
                enumerator = Activator.CreateInstance(enumType) as IMMDeviceEnumerator;
                if (enumerator == null) return false;

                if (enumerator.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null)
                {
                    return false;
                }

                Guid iid = IID_IAudioEndpointVolume;
                if (dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out volObj) != 0 || volObj == null)
                {
                    return false;
                }

                IAudioEndpointVolume vol = volObj as IAudioEndpointVolume;
                if (vol == null) return false;

                Guid ctx = Guid.Empty;
                return vol.SetMasterVolumeLevelScalar(level, ref ctx) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (volObj != null) { try { Marshal.ReleaseComObject(volObj); } catch { } }
                if (dev != null) { try { Marshal.ReleaseComObject(dev); } catch { } }
                if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
            }
        }

        public static bool SetDefaultMicByPattern(string pattern, out string matchedName)
        {
            matchedName = "";
            List<AudioEndpointInfo> mics = GetRecordingDevices();
            for (int i = 0; i < mics.Count; i++)
            {
                if (MatchesAnyToken(mics[i].FriendlyName, pattern))
                {
                    matchedName = mics[i].FriendlyName;
                    return SetDefaultPlaybackDevice(mics[i].Id);
                }
            }
            return false;
        }

        public static bool ToggleWebcamMic(AppConfig config, out bool isNowOn, out string statusText)
        {
            isNowOn = false;
            statusText = "";
            string camPattern = config != null ? config.WebcamMicPattern : "UGREEN|Camera";
            string defPattern = config != null ? config.DefaultMicPattern : "TONOR|TC30|TC-30";

            List<AudioEndpointInfo> mics = GetRecordingDevices();
            AudioEndpointInfo cam = FindFirstMatching(mics, camPattern);
            if (cam == null)
            {
                statusText = "UGREEN Webcam Mic not detected.";
                return false;
            }

            bool targetMute = !cam.IsMuted;
            if (!SetEndpointMute(cam.Id, targetMute))
            {
                statusText = "Failed to toggle " + cam.FriendlyName;
                return false;
            }

            isNowOn = !targetMute;
            if (targetMute)
            {
                // Keep Tonor TC30 as default mic when turning webcam mic off
                AudioEndpointInfo defMic = FindFirstMatching(mics, defPattern);
                if (defMic != null && !defMic.IsDefault)
                {
                    SetDefaultPlaybackDevice(defMic.Id);
                }
                statusText = "Webcam Mic OFF (Muted) - Default: Tonor TC30.";
            }
            else
            {
                statusText = "Webcam Mic ON (Live).";
            }
            return true;
        }

        public static bool ToggleDefaultMicMute(AppConfig config, out bool isNowMuted, out string statusText)
        {
            isNowMuted = false;
            statusText = "";
            string defPattern = config != null ? config.DefaultMicPattern : "TONOR|TC30|TC-30";

            List<AudioEndpointInfo> mics = GetRecordingDevices();
            AudioEndpointInfo mic = FindFirstMatching(mics, defPattern);
            if (mic == null)
            {
                for (int i = 0; i < mics.Count; i++)
                {
                    if (mics[i].IsDefault)
                    {
                        mic = mics[i];
                        break;
                    }
                }
            }

            if (mic == null)
            {
                statusText = "Default mic not detected.";
                return false;
            }

            if (!mic.IsDefault)
            {
                SetDefaultPlaybackDevice(mic.Id);
            }

            bool targetMute = !mic.IsMuted;
            if (!SetEndpointMute(mic.Id, targetMute))
            {
                statusText = "Failed to mute/unmute " + mic.FriendlyName;
                return false;
            }

            isNowMuted = targetMute;
            statusText = string.Format("{0}: {1}", mic.FriendlyName, targetMute ? "MUTED" : "LIVE");
            return true;
        }

        public static AudioEndpointInfo FindFirstMatching(List<AudioEndpointInfo> devices, string pattern)
        {
            if (devices == null) return null;
            for (int i = 0; i < devices.Count; i++)
            {
                if (MatchesAnyToken(devices[i].FriendlyName, pattern))
                {
                    return devices[i];
                }
            }
            return null;
        }

        public static bool InspectStage360Format(AppConfig config, out string formatSummary, out bool isAtmosOrMultiChannel)
        {
            formatSummary = "Not connected";
            isAtmosOrMultiChannel = false;

            string mainPattern = config != null ? config.MainAudioPattern : "Stage 360";
            List<AudioEndpointInfo> playback = GetPlaybackDevices(config);
            AudioEndpointInfo stage = FindMatchingNonShaker(playback, mainPattern);
            if (stage == null)
            {
                return false;
            }

            Dictionary<string, string> props = ReadEndpointPropertiesSnapshot(stage.Id);
            string devFmtKey = MakePropKeyString(0, FMTID_AudioEngine, 0);
            int ch = 2;
            int hz = 48000;
            int bits = 16;
            string fmtTag = "PCM";
            bool spatialDetected = false;

            if (props.ContainsKey(devFmtKey))
            {
                byte[] fmtBytes = DecodeBlobEntry(props[devFmtKey]);
                ParseDeviceFormatBlob(fmtBytes, out ch, out hz, out bits, out fmtTag, out spatialDetected);
            }

            // Check FxProperties spatial keys (store 1)
            foreach (KeyValuePair<string, string> kv in props)
            {
                if (kv.Key.StartsWith("1:", StringComparison.Ordinal))
                {
                    string val = kv.Value ?? "";
                    if (val.StartsWith("72:", StringComparison.Ordinal) && !val.Contains("00000000-0000-0000-0000-000000000000"))
                    {
                        // Spatial encoder CLSID present in FxProperties
                        if (kv.Key.IndexOf("D04E05A6", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            (kv.Key.EndsWith(":17") || kv.Key.EndsWith(":22") || kv.Key.EndsWith(":23")))
                        {
                            spatialDetected = true;
                        }
                        if (kv.Key.IndexOf("5C4D21E2", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            spatialDetected = true;
                        }
                    }
                }
            }

            Guid homeTheaterGuid = ResolveHomeTheaterAtmosGuid(props);
            Guid activeSpatialGuid;
            bool hasActiveSpatial = TryGetActiveSpatialEncoderGuid(props, out activeSpatialGuid);
            bool isHomeTheaterAtmos = hasActiveSpatial && activeSpatialGuid == homeTheaterGuid;
            bool isStereoOff = !hasActiveSpatial && !spatialDetected && ch <= 2;

            isAtmosOrMultiChannel = isHomeTheaterAtmos;
            if (isHomeTheaterAtmos)
            {
                formatSummary = string.Format("{0}ch {1}Hz {2}-bit (Dolby Atmos for Home Theater)", ch, hz, bits);
            }
            else if (hasActiveSpatial)
            {
                string spatialName = GetSpatialOptionName(props, activeSpatialGuid);
                string label = !string.IsNullOrEmpty(spatialName) ? spatialName : fmtTag;
                formatSummary = string.Format("{0}ch {1}Hz {2}-bit ({3})", ch, hz, bits, label);
            }
            else
            {
                formatSummary = string.Format("{0}ch {1}Hz {2}-bit ({3})", ch, hz, bits, fmtTag);
            }

            if (config != null)
            {
                if (isHomeTheaterAtmos)
                {
                    // Only save/refresh the Atmos snapshot when Dolby Atmos for Home Theater is genuinely active
                    config.Stage360AtmosProperties = props;
                    config.Stage360AtmosActive = true;
                }
                else
                {
                    if (isStereoOff)
                    {
                        config.Stage360StereoProperties = props;
                    }
                    config.Stage360AtmosActive = false;
                }
            }

            return true;
        }

        public static bool ToggleStage360Atmos(AppConfig config, out bool atmosNowOn, out string message)
        {
            atmosNowOn = false;
            message = "";
            if (config == null)
            {
                return false;
            }

            List<AudioEndpointInfo> playback = GetPlaybackDevices(config);
            AudioEndpointInfo stage = FindMatchingNonShaker(playback, config.MainAudioPattern);
            if (stage == null)
            {
                message = "Stage 360 audio device not detected.";
                return false;
            }
            if (!stage.IsDefault)
            {
                message = "Dolby Atmos is only supported on Stage 360 (SoundBlaster is not compatible). Select Stage 360 first.";
                return false;
            }

            string fmtSummary;
            bool currentlyAtmos;
            InspectStage360Format(config, out fmtSummary, out currentlyAtmos);

            if (!IsHomeTheaterAtmosSnapshot(config.Stage360AtmosProperties))
            {
                ConfigManager.Save(config);
                HardwareAndProcessManager.LaunchShellTarget("mmsys.cpl");
                message = "Stage 360 'Dolby Atmos for Home Theater' not saved yet: enable 'Dolby Atmos for home theater' in Sound Properties once to auto-save.";
                atmosNowOn = currentlyAtmos;
                return false;
            }

            bool targetAtmos = !currentlyAtmos;
            Dictionary<string, string> targetSnap = targetAtmos ? config.Stage360AtmosProperties : config.Stage360StereoProperties;
            Dictionary<string, string> otherSnap = targetAtmos ? config.Stage360StereoProperties : config.Stage360AtmosProperties;

            if (targetSnap == null || targetSnap.Count == 0)
            {
                HardwareAndProcessManager.LaunchShellTarget("mmsys.cpl");
                message = "Stage 360 Stereo not saved yet: set Spatial sound to 'Off' in Sound Properties once to auto-save.";
                atmosNowOn = currentlyAtmos;
                return false;
            }

            bool applied = ApplyPropertySnapshot(stage.Id, targetSnap, otherSnap);
            InspectStage360Format(config, out fmtSummary, out atmosNowOn);
            ConfigManager.Save(config);

            if (applied && atmosNowOn == targetAtmos)
            {
                message = string.Format("Stage 360 {0} ({1}).", atmosNowOn ? "Dolby Atmos for Home Theater ON" : "Stereo", fmtSummary);
                return true;
            }

            if (targetAtmos)
            {
                message = "Could not activate 'Dolby Atmos for Home Theater' automatically; opening Sound Properties.";
            }
            else
            {
                message = "Could not switch Stage 360 to Stereo automatically; opening Sound Properties.";
            }
            HardwareAndProcessManager.LaunchShellTarget("mmsys.cpl");
            return false;
        }

        public static bool IsHomeTheaterAtmosSnapshot(Dictionary<string, string> props)
        {
            if (props == null || props.Count == 0)
            {
                return false;
            }
            Guid homeTheaterGuid = ResolveHomeTheaterAtmosGuid(props);
            Guid activeGuid;
            if (!TryGetActiveSpatialEncoderGuid(props, out activeGuid))
            {
                return false;
            }
            return homeTheaterGuid != Guid.Empty && activeGuid == homeTheaterGuid;
        }

        private static Guid ResolveHomeTheaterAtmosGuid(Dictionary<string, string> props)
        {
            if (props != null)
            {
                string prefix = "0:" + FMTID_SpatialOptions.ToString("D").ToUpperInvariant() + ":";
                foreach (KeyValuePair<string, string> kv in props)
                {
                    if (kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string optName;
                        Guid optGuid;
                        if (TryParseSpatialOptionBlob(DecodeBlobEntry(kv.Value), out optName, out optGuid))
                        {
                            if (optName.IndexOf("Dolby Atmos for Home Theater", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                optGuid != Guid.Empty)
                            {
                                return optGuid;
                            }
                        }
                    }
                }
            }
            return GUID_DolbyAtmosHomeTheater;
        }

        private static string GetSpatialOptionName(Dictionary<string, string> props, Guid encoderGuid)
        {
            if (encoderGuid == Guid.Empty)
            {
                return "";
            }
            if (props != null)
            {
                string prefix = "0:" + FMTID_SpatialOptions.ToString("D").ToUpperInvariant() + ":";
                foreach (KeyValuePair<string, string> kv in props)
                {
                    if (kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string optName;
                        Guid optGuid;
                        if (TryParseSpatialOptionBlob(DecodeBlobEntry(kv.Value), out optName, out optGuid) &&
                            optGuid == encoderGuid)
                        {
                            return optName;
                        }
                    }
                }
            }
            if (encoderGuid == GUID_DolbyAtmosHomeTheater)
            {
                return "Dolby Atmos for Home Theater";
            }
            return "";
        }

        private static bool TryParseSpatialOptionBlob(byte[] bytes, out string displayName, out Guid encoderGuid)
        {
            displayName = "";
            encoderGuid = Guid.Empty;
            if (bytes == null || bytes.Length < 784)
            {
                return false;
            }
            try
            {
                displayName = Encoding.Unicode.GetString(bytes, 0, 512).TrimEnd('\0');
                byte[] gb = new byte[16];
                Array.Copy(bytes, 768, gb, 0, 16);
                encoderGuid = new Guid(gb);
                return !string.IsNullOrEmpty(displayName) && encoderGuid != Guid.Empty;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryGetActiveSpatialEncoderGuid(Dictionary<string, string> props, out Guid encoderGuid)
        {
            encoderGuid = Guid.Empty;
            if (props == null)
            {
                return false;
            }

            string activeCfgKey = MakePropKeyString(0, FMTID_SpatialActiveConfig, 2);
            if (props.ContainsKey(activeCfgKey))
            {
                byte[] bytes = DecodeBlobEntry(props[activeCfgKey]);
                if (bytes != null && bytes.Length >= 32)
                {
                    uint enabled = BitConverter.ToUInt32(bytes, 4);
                    if (enabled == 0)
                    {
                        return false;
                    }
                    byte[] gb = new byte[16];
                    Array.Copy(bytes, 16, gb, 0, 16);
                    Guid g = new Guid(gb);
                    if (g != Guid.Empty)
                    {
                        encoderGuid = g;
                        return true;
                    }
                }
            }

            string encGuidKey = MakePropKeyString(0, FMTID_SpatialEncoderGuid, 2);
            if (props.ContainsKey(encGuidKey))
            {
                byte[] bytes = DecodeBlobEntry(props[encGuidKey]);
                if (bytes != null && bytes.Length >= 24)
                {
                    byte[] gb = new byte[16];
                    Array.Copy(bytes, 8, gb, 0, 16);
                    Guid g = new Guid(gb);
                    if (g != Guid.Empty)
                    {
                        encoderGuid = g;
                        return true;
                    }
                }
            }

            string blobCfgKey = MakePropKeyString(0, FMTID_SpatialBlobConfig, 2);
            if (props.ContainsKey(blobCfgKey))
            {
                byte[] bytes = DecodeBlobEntry(props[blobCfgKey]);
                if (bytes != null && bytes.Length >= 20)
                {
                    byte[] gb = new byte[16];
                    Array.Copy(bytes, 4, gb, 0, 16);
                    Guid g = new Guid(gb);
                    if (g != Guid.Empty)
                    {
                        encoderGuid = g;
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsEndpointIdentityOrCatalogKey(string propKey)
        {
            if (string.IsNullOrEmpty(propKey)) return true;
            return propKey.IndexOf("A45429A4-AA63-4480-B7F8-3F2552DAEE93", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("9C119480-DDC2-4954-A150-5BD240D454AD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("B3F8FA53-0004-438E-9003-51A46E139BFC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("A45C254E-DF1C-4EFD-8020-67D146A850E0", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("9637B4B9-11EE-4C35-B43C-7B2452C993CC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("24DBB0FC-9311-4B3D-9CF0-18FF155639D4", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("9F61A8F3-B687-44E4-9033-F3919327806C", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("840B8171-B0AD-410F-8581-CCCC0382CFEF", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("233164C8-1B2C-4C7D-BC68-B671687A2567", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   propKey.IndexOf("A2A3FFF4-353F-407C-9D86-1F9DC7D5A606", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Dictionary<string, string> ReadEndpointPropertiesSnapshot(string deviceId)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            IMMDeviceEnumerator enumerator = null;
            IMMDevice dev = null;
            IPropertyStore store = null;

            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                if (enumType != null)
                {
                    enumerator = Activator.CreateInstance(enumType) as IMMDeviceEnumerator;
                }
                if (enumerator != null && enumerator.GetDevice(deviceId, out dev) == 0 && dev != null)
                {
                    if (dev.OpenPropertyStore(STGM_READ, out store) == 0 && store != null)
                    {
                        uint count;
                        if (store.GetCount(out count) == 0)
                        {
                            for (uint i = 0; i < count; i++)
                            {
                                PROPERTYKEY key;
                                if (store.GetAt(i, out key) == 0)
                                {
                                    PROPVARIANT pv = new PROPVARIANT();
                                    try
                                    {
                                        if (store.GetValue(ref key, out pv) == 0)
                                        {
                                            string encoded = EncodePropVariant(ref pv);
                                            if (!string.IsNullOrEmpty(encoded))
                                            {
                                                map[MakePropKeyString(0, key.fmtid, key.pid)] = encoded;
                                            }
                                        }
                                    }
                                    finally
                                    {
                                        try { PropVariantClear(ref pv); } catch { }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (store != null) { try { Marshal.ReleaseComObject(store); } catch { } }
                if (dev != null) { try { Marshal.ReleaseComObject(dev); } catch { } }
                if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
            }

            // Probe Spatial Audio / FX properties in store 1 via IPolicyConfig
            object clientObj = null;
            try
            {
                Type policyType = Type.GetTypeFromCLSID(CLSID_PolicyConfigClient);
                if (policyType != null)
                {
                    clientObj = Activator.CreateInstance(policyType);
                    IPolicyConfig p7 = clientObj as IPolicyConfig;
                    if (p7 != null)
                    {
                        Guid fxGuid = new Guid("D04E05A6-594B-4FB6-A80D-01AF5EED7D1D");
                        for (uint pid = 13; pid <= 26; pid++)
                        {
                            ProbePolicyProp(p7, deviceId, 1, fxGuid, pid, map);
                        }
                        Guid spGuid = new Guid("5C4D21E2-0F28-401D-8B6B-36EA3DBDFB76");
                        for (uint pid = 0; pid <= 6; pid++)
                        {
                            ProbePolicyProp(p7, deviceId, 1, spGuid, pid, map);
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (clientObj != null) { try { Marshal.ReleaseComObject(clientObj); } catch { } }
            }

            return map;
        }

        private static void ProbePolicyProp(IPolicyConfig p7, string deviceId, int storeId, Guid fmtid, uint pid, Dictionary<string, string> map)
        {
            PROPERTYKEY key = new PROPERTYKEY { fmtid = fmtid, pid = pid };
            PROPVARIANT pv = new PROPVARIANT();
            try
            {
                if (p7.GetPropertyValue(deviceId, storeId, ref key, out pv) == 0)
                {
                    string encoded = EncodePropVariant(ref pv);
                    if (!string.IsNullOrEmpty(encoded))
                    {
                        map[MakePropKeyString(storeId, fmtid, pid)] = encoded;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                try { PropVariantClear(ref pv); } catch { }
            }
        }

        private static bool ApplyPropertySnapshot(string deviceId, Dictionary<string, string> targetSnap, Dictionary<string, string> otherSnap)
        {
            object clientObj = null;
            bool anySuccess = false;
            try
            {
                Type policyType = Type.GetTypeFromCLSID(CLSID_PolicyConfigClient);
                if (policyType == null) return false;
                clientObj = Activator.CreateInstance(policyType);
                IPolicyConfig p7 = clientObj as IPolicyConfig;
                if (p7 == null) return false;

                string devFmtKey = MakePropKeyString(0, FMTID_AudioEngine, 0);

                foreach (KeyValuePair<string, string> kv in targetSnap)
                {
                    if (IsEndpointIdentityOrCatalogKey(kv.Key))
                    {
                        continue;
                    }
                    string otherVal = null;
                    if (otherSnap != null && otherSnap.ContainsKey(kv.Key))
                    {
                        otherVal = otherSnap[kv.Key];
                    }
                    if (string.Equals(kv.Value, otherVal, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int storeId;
                    Guid fmtid;
                    uint pid;
                    if (!TryParsePropKeyString(kv.Key, out storeId, out fmtid, out pid))
                    {
                        continue;
                    }

                    if (string.Equals(kv.Key, devFmtKey, StringComparison.OrdinalIgnoreCase))
                    {
                        byte[] fmtBytes = DecodeBlobEntry(kv.Value);
                        if (fmtBytes != null && fmtBytes.Length >= 16)
                        {
                            IntPtr ptr = Marshal.AllocCoTaskMem(fmtBytes.Length);
                            try
                            {
                                Marshal.Copy(fmtBytes, 0, ptr, fmtBytes.Length);
                                if (p7.SetDeviceFormat(deviceId, ptr, IntPtr.Zero) == 0)
                                {
                                    anySuccess = true;
                                }
                            }
                            finally
                            {
                                Marshal.FreeCoTaskMem(ptr);
                            }
                        }
                    }

                    if (SetEncodedProperty(p7, deviceId, storeId, fmtid, pid, kv.Value))
                    {
                        anySuccess = true;
                    }
                }

                if (otherSnap != null)
                {
                    foreach (KeyValuePair<string, string> kv in otherSnap)
                    {
                        if (IsEndpointIdentityOrCatalogKey(kv.Key) || targetSnap.ContainsKey(kv.Key))
                        {
                            continue;
                        }
                        int storeId;
                        Guid fmtid;
                        uint pid;
                        if (TryParsePropKeyString(kv.Key, out storeId, out fmtid, out pid))
                        {
                            PROPERTYKEY clearKey = new PROPERTYKEY { fmtid = fmtid, pid = pid };
                            PROPVARIANT emptyPv = new PROPVARIANT();
                            emptyPv.vt = 0;
                            if (p7.SetPropertyValue(deviceId, storeId, ref clearKey, ref emptyPv) == 0)
                            {
                                anySuccess = true;
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (clientObj != null) { try { Marshal.ReleaseComObject(clientObj); } catch { } }
            }
            return anySuccess;
        }

        private static bool SetEncodedProperty(IPolicyConfig p7, string deviceId, int storeId, Guid fmtid, uint pid, string encoded)
        {
            if (string.IsNullOrEmpty(encoded)) return false;
            int colon = encoded.IndexOf(':');
            if (colon <= 0) return false;

            ushort vt;
            if (!ushort.TryParse(encoded.Substring(0, colon), out vt)) return false;
            string valStr = encoded.Substring(colon + 1);

            PROPERTYKEY key = new PROPERTYKEY { fmtid = fmtid, pid = pid };
            PROPVARIANT pv = new PROPVARIANT();
            pv.vt = vt;
            IntPtr allocPtr = IntPtr.Zero;

            try
            {
                if (vt == 65) // VT_BLOB
                {
                    byte[] bytes = Convert.FromBase64String(valStr);
                    allocPtr = Marshal.AllocCoTaskMem(bytes.Length);
                    Marshal.Copy(bytes, 0, allocPtr, bytes.Length);
                    pv.p = new IntPtr(bytes.Length);
                    pv.p2 = allocPtr;
                }
                else if (vt == 31) // VT_LPWSTR
                {
                    allocPtr = Marshal.StringToCoTaskMemUni(valStr);
                    pv.p = allocPtr;
                }
                else if (vt == 19) // VT_UI4
                {
                    uint u;
                    if (!uint.TryParse(valStr, out u)) return false;
                    pv.p = new IntPtr((long)u);
                }
                else if (vt == 3) // VT_I4
                {
                    int iv;
                    if (!int.TryParse(valStr, out iv)) return false;
                    pv.p = new IntPtr(iv);
                }
                else if (vt == 11) // VT_BOOL
                {
                    pv.p = new IntPtr(valStr == "1" ? -1 : 0);
                }
                else if (vt == 72) // VT_CLSID
                {
                    Guid g = new Guid(valStr);
                    byte[] gb = g.ToByteArray();
                    allocPtr = Marshal.AllocCoTaskMem(16);
                    Marshal.Copy(gb, 0, allocPtr, 16);
                    pv.p = allocPtr;
                }
                else
                {
                    return false;
                }

                return p7.SetPropertyValue(deviceId, storeId, ref key, ref pv) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (allocPtr != IntPtr.Zero)
                {
                    Marshal.FreeCoTaskMem(allocPtr);
                }
            }
        }

        private static string EncodePropVariant(ref PROPVARIANT pv)
        {
            try
            {
                if (pv.vt == 65 && pv.p2 != IntPtr.Zero) // VT_BLOB
                {
                    int len = (int)(pv.p.ToInt64() & 0xFFFFFFFFL);
                    if (len > 0 && len < 65536)
                    {
                        byte[] bytes = new byte[len];
                        Marshal.Copy(pv.p2, bytes, 0, len);
                        return "65:" + Convert.ToBase64String(bytes);
                    }
                }
                else if (pv.vt == 31 && pv.p != IntPtr.Zero) // VT_LPWSTR
                {
                    return "31:" + (Marshal.PtrToStringUni(pv.p) ?? "");
                }
                else if (pv.vt == 19) // VT_UI4
                {
                    return "19:" + ((uint)(pv.p.ToInt64() & 0xFFFFFFFFL)).ToString();
                }
                else if (pv.vt == 3) // VT_I4
                {
                    return "3:" + ((int)(pv.p.ToInt64() & 0xFFFFFFFFL)).ToString();
                }
                else if (pv.vt == 11) // VT_BOOL
                {
                    return "11:" + (((ushort)(pv.p.ToInt64() & 0xFFFFL)) != 0 ? "1" : "0");
                }
                else if (pv.vt == 72 && pv.p != IntPtr.Zero) // VT_CLSID
                {
                    byte[] gb = new byte[16];
                    Marshal.Copy(pv.p, gb, 0, 16);
                    return "72:" + new Guid(gb).ToString("B");
                }
            }
            catch
            {
            }
            return "";
        }

        private static byte[] DecodeBlobEntry(string encoded)
        {
            if (string.IsNullOrEmpty(encoded) || !encoded.StartsWith("65:", StringComparison.Ordinal))
            {
                return null;
            }
            try
            {
                return Convert.FromBase64String(encoded.Substring(3));
            }
            catch
            {
                return null;
            }
        }

        private static void ParseDeviceFormatBlob(byte[] bytes, out int channels, out int sampleRate, out int bits, out string formatTag, out bool isSpatial)
        {
            channels = 2;
            sampleRate = 48000;
            bits = 16;
            formatTag = "PCM";
            isSpatial = false;

            if (bytes == null || bytes.Length < 16)
            {
                return;
            }

            ushort tag = BitConverter.ToUInt16(bytes, 0);
            channels = BitConverter.ToUInt16(bytes, 2);
            sampleRate = (int)BitConverter.ToUInt32(bytes, 4);
            bits = BitConverter.ToUInt16(bytes, 14);

            if (tag == 1)
            {
                formatTag = "PCM";
            }
            else if (tag == 3)
            {
                formatTag = "Float";
            }
            else if (tag == 0xFFFE && bytes.Length >= 40)
            {
                byte[] gb = new byte[16];
                Array.Copy(bytes, 24, gb, 0, 16);
                Guid sub = new Guid(gb);
                if (sub == KSDATAFORMAT_SUBTYPE_PCM)
                {
                    formatTag = "PCM";
                }
                else if (sub == KSDATAFORMAT_SUBTYPE_IEEE_FLOAT)
                {
                    formatTag = "Float";
                }
                else if (sub == KSDATAFORMAT_SUBTYPE_IEC61937_DOLBY_MLP)
                {
                    formatTag = "Dolby MAT/Atmos";
                    isSpatial = true;
                }
                else
                {
                    formatTag = "Spatial/Encoded";
                    isSpatial = true;
                }
            }
            else
            {
                formatTag = string.Format("0x{0:X}", tag);
                isSpatial = true;
            }
        }

        private static string MakePropKeyString(int storeId, Guid fmtid, uint pid)
        {
            return string.Format("{0}:{1}:{2}", storeId, fmtid.ToString("D").ToUpperInvariant(), pid);
        }

        private static bool TryParsePropKeyString(string keyStr, out int storeId, out Guid fmtid, out uint pid)
        {
            storeId = 0;
            fmtid = Guid.Empty;
            pid = 0;
            if (string.IsNullOrEmpty(keyStr)) return false;
            string[] parts = keyStr.Split(':');
            if (parts.Length != 3) return false;
            if (!int.TryParse(parts[0], out storeId)) return false;
            try
            {
                fmtid = new Guid(parts[1]);
            }
            catch
            {
                return false;
            }
            return uint.TryParse(parts[2], out pid);
        }

        private static bool GetEndpointMute(IMMDevice dev)
        {
            object volObj = null;
            try
            {
                Guid iid = IID_IAudioEndpointVolume;
                if (dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out volObj) == 0 && volObj != null)
                {
                    IAudioEndpointVolume vol = volObj as IAudioEndpointVolume;
                    if (vol != null)
                    {
                        bool muted;
                        if (vol.GetMute(out muted) == 0)
                        {
                            return muted;
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (volObj != null)
                {
                    try { Marshal.ReleaseComObject(volObj); } catch { }
                }
            }
            return false;
        }

        private static string GetDefaultDeviceId(IMMDeviceEnumerator enumerator, int dataFlow, int role)
        {
            IMMDevice dev = null;
            try
            {
                if (enumerator.GetDefaultAudioEndpoint(dataFlow, role, out dev) == 0 && dev != null)
                {
                    string id;
                    if (dev.GetId(out id) == 0)
                    {
                        return id ?? "";
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (dev != null)
                {
                    try { Marshal.ReleaseComObject(dev); } catch { }
                }
            }
            return "";
        }

        private static string GetDeviceFriendlyName(IMMDevice dev)
        {
            IPropertyStore store = null;
            PROPVARIANT pv = new PROPVARIANT();
            try
            {
                if (dev.OpenPropertyStore(STGM_READ, out store) != 0 || store == null)
                {
                    return "";
                }

                PROPERTYKEY pkey = new PROPERTYKEY();
                pkey.fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0");
                pkey.pid = 14;

                if (store.GetValue(ref pkey, out pv) == 0 && pv.vt == 31 && pv.p != IntPtr.Zero)
                {
                    return Marshal.PtrToStringUni(pv.p) ?? "";
                }
            }
            catch
            {
            }
            finally
            {
                try { PropVariantClear(ref pv); } catch { }
                if (store != null)
                {
                    try { Marshal.ReleaseComObject(store); } catch { }
                }
            }
            return "";
        }
    }
}
