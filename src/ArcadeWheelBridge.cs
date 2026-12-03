using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace GamingRigController
{
    public class ArcadeBridgeSnapshot
    {
        public bool Running { get; set; }
        public bool ViGEmConnected { get; set; }
        public bool FanatecFound { get; set; }
        public string FanatecName { get; set; }
        public bool ShakerFound { get; set; }
        public string ShakerName { get; set; }
        public int SteerOut { get; set; }
        public int ThrottleOut { get; set; }
        public int BrakeOut { get; set; }
        public short ThumbRxOut { get; set; }
        public short ThumbRyOut { get; set; }
        public byte LargeMotor { get; set; }
        public byte SmallMotor { get; set; }
        public uint RawButtons { get; set; }
        public ushort MappedXButtons { get; set; }
        public uint RawPov { get; set; }
        public string StatusText { get; set; }

        public ArcadeBridgeSnapshot()
        {
            FanatecName = "";
            ShakerName = "";
            StatusText = "Stopped";
        }
    }

    public static class ArcadeWheelBridge
    {
        private static readonly Guid GuidVigemBus = new Guid("96E42B22-F5E9-42F8-B043-ED0F932F014F");

        private const uint IOCTL_VIGEM_CHECK_VERSION = 0x002AA00C;
        private const uint IOCTL_VIGEM_PLUGIN_TARGET = 0x002AA004;
        private const uint IOCTL_VIGEM_UNPLUG_TARGET = 0x002AA008;
        private const uint IOCTL_VIGEM_WAIT_DEVICE_READY = 0x002AA010;
        private const uint IOCTL_XUSB_SUBMIT_REPORT = 0x002AA808;
        private const uint IOCTL_XUSB_REQUEST_NOTIFICATION = 0x002AE804;

        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
        private const uint ERROR_IO_PENDING = 997;

        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIGCF_DEVICEINTERFACE = 0x00000010;
        private const int HIDP_STATUS_SUCCESS = 0x00110000;
        private const ushort HID_USAGE_PAGE_GENERIC = 0x01;
        private const ushort HID_USAGE_PAGE_BUTTON = 0x09;
        private const ushort HID_USAGE_GENERIC_X = 0x30;
        private const ushort HID_USAGE_GENERIC_Y = 0x31;
        private const ushort HID_USAGE_GENERIC_Z = 0x32;
        private const ushort HID_USAGE_GENERIC_RX = 0x33;
        private const ushort HID_USAGE_GENERIC_RY = 0x34;
        private const ushort HID_USAGE_GENERIC_RZ = 0x35;
        private const ushort HID_USAGE_GENERIC_SLIDER = 0x36;
        private const ushort HID_USAGE_GENERIC_DIAL = 0x37;
        private const ushort HID_USAGE_GENERIC_HAT = 0x39;

        private const ushort XUSB_GAMEPAD_DPAD_UP = 0x0001;
        private const ushort XUSB_GAMEPAD_DPAD_DOWN = 0x0002;
        private const ushort XUSB_GAMEPAD_DPAD_LEFT = 0x0004;
        private const ushort XUSB_GAMEPAD_DPAD_RIGHT = 0x0008;
        private const ushort XUSB_GAMEPAD_START = 0x0010;
        private const ushort XUSB_GAMEPAD_BACK = 0x0020;
        private const ushort XUSB_GAMEPAD_LEFT_THUMB = 0x0040;
        private const ushort XUSB_GAMEPAD_RIGHT_THUMB = 0x0080;
        private const ushort XUSB_GAMEPAD_LEFT_SHOULDER = 0x0100;
        private const ushort XUSB_GAMEPAD_RIGHT_SHOULDER = 0x0200;
        private const ushort XUSB_GAMEPAD_GUIDE = 0x0400;
        private const ushort XUSB_GAMEPAD_A = 0x1000;
        private const ushort XUSB_GAMEPAD_B = 0x2000;
        private const ushort XUSB_GAMEPAD_X = 0x4000;
        private const ushort XUSB_GAMEPAD_Y = 0x8000;

        private const uint WHDR_DONE = 0x00000001;
        private const uint MMSYSERR_NOERROR = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVICE_INTERFACE_DATA
        {
            public uint cbSize;
            public Guid InterfaceClassGuid;
            public uint Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OVERLAPPED_BLOCK
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public uint Offset;
            public uint OffsetHigh;
            public IntPtr hEvent;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct VIGEM_CHECK_VERSION_REQ
        {
            public uint Size;
            public uint Version;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct VIGEM_PLUGIN_TARGET_REQ
        {
            public uint Size;
            public uint SerialNo;
            public uint TargetType;
            public ushort VendorId;
            public ushort ProductId;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct VIGEM_UNPLUG_TARGET_REQ
        {
            public uint Size;
            public uint SerialNo;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct VIGEM_WAIT_DEVICE_READY_REQ
        {
            public uint Size;
            public uint SerialNo;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct XUSB_SUBMIT_REPORT_REQ
        {
            public uint Size;
            public uint SerialNo;
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct XUSB_REQUEST_NOTIFICATION_MSG
        {
            public uint Size;
            public uint SerialNo;
            public byte LargeMotor;
            public byte SmallMotor;
            public byte LedNumber;
            public byte Reserved;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
        private struct JOYCAPSW
        {
            public ushort wMid;
            public ushort wPid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint wXmin;
            public uint wXmax;
            public uint wYmin;
            public uint wYmax;
            public uint wZmin;
            public uint wZmax;
            public uint wNumButtons;
            public uint wPeriodMin;
            public uint wPeriodMax;
            public uint wRmin;
            public uint wRmax;
            public uint wUmin;
            public uint wUmax;
            public uint wVmin;
            public uint wVmax;
            public uint wCaps;
            public uint wMaxAxes;
            public uint wNumAxes;
            public uint wMaxButtons;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szRegKey;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szOEMVxD;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOYINFOEX
        {
            public uint dwSize;
            public uint dwFlags;
            public uint dwXpos;
            public uint dwYpos;
            public uint dwZpos;
            public uint dwRpos;
            public uint dwUpos;
            public uint dwVpos;
            public uint dwButtons;
            public uint dwButtonNumber;
            public uint dwPOV;
            public uint dwReserved1;
            public uint dwReserved2;
        }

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

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDD_ATTRIBUTES
        {
            public uint Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Explicit, Size = 72)]
        private struct HIDP_VALUE_CAPS
        {
            [FieldOffset(0)] public ushort UsagePage;
            [FieldOffset(2)] public byte ReportID;
            [FieldOffset(3)] public byte IsAlias;
            [FieldOffset(4)] public ushort BitField;
            [FieldOffset(6)] public ushort LinkCollection;
            [FieldOffset(8)] public ushort LinkUsage;
            [FieldOffset(10)] public ushort LinkUsagePage;
            [FieldOffset(12)] public byte IsRange;
            [FieldOffset(16)] public byte HasNull;
            [FieldOffset(18)] public ushort BitSize;
            [FieldOffset(20)] public ushort ReportCount;
            [FieldOffset(40)] public int LogicalMin;
            [FieldOffset(44)] public int LogicalMax;
            [FieldOffset(48)] public int PhysicalMin;
            [FieldOffset(52)] public int PhysicalMax;
            [FieldOffset(56)] public ushort UsageMin;
            [FieldOffset(58)] public ushort UsageMax;
        }

        [DllImport("hid.dll")]
        private static extern void HidD_GetHidGuid(out Guid hidGuid);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetAttributes(IntPtr HidDeviceObject, ref HIDD_ATTRIBUTES Attributes);

        [DllImport("hid.dll", CharSet = CharSet.Unicode)]
        private static extern bool HidD_GetProductString(IntPtr HidDeviceObject, IntPtr Buffer, uint BufferLength);

        [DllImport("hid.dll")]
        private static extern bool HidD_GetPreparsedData(IntPtr HidDeviceObject, out IntPtr PreparsedData);

        [DllImport("hid.dll")]
        private static extern bool HidD_FreePreparsedData(IntPtr PreparsedData);

        [DllImport("hid.dll")]
        private static extern int HidP_GetCaps(IntPtr PreparsedData, out HIDP_CAPS Capabilities);

        [DllImport("hid.dll")]
        private static extern int HidP_GetValueCaps(
            int ReportType,
            [Out] HIDP_VALUE_CAPS[] ValueCaps,
            ref ushort ValueCapsLength,
            IntPtr PreparsedData);

        [DllImport("hid.dll")]
        private static extern int HidP_GetUsageValue(
            int ReportType,
            ushort UsagePage,
            ushort LinkCollection,
            ushort Usage,
            out uint UsageValue,
            IntPtr PreparsedData,
            byte[] Report,
            uint ReportLength);

        [DllImport("hid.dll")]
        private static extern int HidP_GetUsages(
            int ReportType,
            ushort UsagePage,
            ushort LinkCollection,
            [Out] ushort[] UsageList,
            ref uint UsageLength,
            IntPtr PreparsedData,
            byte[] Report,
            uint ReportLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(
            IntPtr hFile,
            IntPtr lpBuffer,
            uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead,
            IntPtr lpOverlapped);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid ClassGuid, IntPtr Enumerator, IntPtr hwndParent, uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInterfaces(
            IntPtr DeviceInfoSet,
            IntPtr DeviceInfoData,
            ref Guid InterfaceClassGuid,
            uint MemberIndex,
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(
            IntPtr DeviceInfoSet,
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData,
            IntPtr DeviceInterfaceDetailData,
            uint DeviceInterfaceDetailDataSize,
            out uint RequiredSize,
            IntPtr DeviceInfoData);

        [DllImport("setupapi.dll")]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(
            IntPtr hDevice,
            uint dwIoControlCode,
            IntPtr lpInBuffer,
            uint nInBufferSize,
            IntPtr lpOutBuffer,
            uint nOutBufferSize,
            out uint lpBytesReturned,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetOverlappedResult(
            IntPtr hFile,
            IntPtr lpOverlapped,
            out uint lpNumberOfBytesTransferred,
            bool bWait);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CancelIoEx(IntPtr hFile, IntPtr lpOverlapped);

        [DllImport("winmm.dll")]
        private static extern uint joyGetNumDevs();

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern uint joyGetDevCapsW(uint uJoyID, out JOYCAPSW pjc, uint cbjc);

        [DllImport("winmm.dll")]
        private static extern uint joyGetPosEx(uint uJoyID, ref JOYINFOEX pji);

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

        private static readonly object SyncLock = new object();
        private static volatile bool _running;
        private static volatile bool _stopRequested;
        private static AppConfig _cfg;
        private static ManualResetEvent _stopEvent;
        private static IntPtr _vigemHandle = IntPtr.Zero;
        private static Thread _inputThread;
        private static Thread _rumbleThread;
        private static Thread _audioThread;

        private static volatile bool _vigemConnected;
        private static volatile bool _fanatecFound;
        private static volatile string _fanatecName = "";
        private static volatile bool _shakerFound;
        private static volatile string _shakerName = "";
        private static volatile string _statusText = "Stopped";

        private static volatile int _steerOut;
        private static volatile int _throttleOut;
        private static volatile int _brakeOut;
        private static volatile short _thumbRxOut;
        private static volatile short _thumbRyOut;
        private static volatile byte _largeMotor;
        private static volatile byte _smallMotor;
        private static volatile uint _rawButtons;
        private static volatile ushort _mappedButtons;
        private static volatile uint _rawPov = 0xFFFFFFFF;
        private static long _testRumbleEndTicks;
        private static int _recalibrateSeq;

        public static bool IsRunning
        {
            get { return _running; }
        }

        public static string StatusText
        {
            get { return _statusText; }
        }

        public static ArcadeBridgeSnapshot GetSnapshot()
        {
            ArcadeBridgeSnapshot snap = new ArcadeBridgeSnapshot();
            snap.Running = _running;
            snap.ViGEmConnected = _vigemConnected;
            snap.FanatecFound = _fanatecFound;
            snap.FanatecName = _fanatecName ?? "";
            snap.ShakerFound = _shakerFound;
            snap.ShakerName = _shakerName ?? "";
            snap.SteerOut = _steerOut;
            snap.ThrottleOut = _throttleOut;
            snap.BrakeOut = _brakeOut;
            snap.ThumbRxOut = _thumbRxOut;
            snap.ThumbRyOut = _thumbRyOut;
            snap.LargeMotor = _largeMotor;
            snap.SmallMotor = _smallMotor;
            snap.RawButtons = _rawButtons;
            snap.MappedXButtons = _mappedButtons;
            snap.RawPov = _rawPov;
            snap.StatusText = _statusText ?? "Stopped";
            return snap;
        }

        public static bool IsViGEmBusInstalled()
        {
            return !string.IsNullOrEmpty(FindViGEmDevicePath());
        }

        public static int FindBassShakerWaveOutIndex(AppConfig cfg)
        {
            string pattern = cfg != null && !string.IsNullOrEmpty(cfg.BassShakerPattern)
                ? cfg.BassShakerPattern
                : "USB2.0|USB 2.0|USB Audio";

            uint count = waveOutGetNumDevs();
            int capsSize = Marshal.SizeOf(typeof(WAVEOUTCAPSW));
            for (uint i = 0; i < count; i++)
            {
                WAVEOUTCAPSW caps;
                if (waveOutGetDevCapsW((IntPtr)i, out caps, (uint)capsSize) == MMSYSERR_NOERROR)
                {
                    string name = caps.szPname ?? "";
                    if (AudioManager.MatchesAnyToken(name, pattern) ||
                        name.IndexOf("USB2.0", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("SHAKER", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return (int)i;
                    }
                }
            }
            return -1;
        }

        public static bool Start(AppConfig cfg, out string message)
        {
            lock (SyncLock)
            {
                if (_running)
                {
                    _cfg = cfg;
                    message = "Galactic Wheel + Shaker Bridge already active.";
                    return true;
                }

                _cfg = cfg;
                string vigemPath = FindViGEmDevicePath();
                if (string.IsNullOrEmpty(vigemPath))
                {
                    _statusText = "ViGEmBus driver not found.";
                    message = _statusText;
                    return false;
                }

                IntPtr h = CreateFile(
                    vigemPath,
                    GENERIC_READ | GENERIC_WRITE,
                    FILE_SHARE_READ | FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_ATTRIBUTE_NORMAL | FILE_FLAG_OVERLAPPED,
                    IntPtr.Zero);
                if (h == IntPtr.Zero || h == new IntPtr(-1))
                {
                    int err = Marshal.GetLastWin32Error();
                    _statusText = "Failed to open ViGEmBus (Win32 error " + err + ").";
                    message = _statusText;
                    return false;
                }

                VIGEM_CHECK_VERSION_REQ verReq = new VIGEM_CHECK_VERSION_REQ
                {
                    Size = (uint)Marshal.SizeOf(typeof(VIGEM_CHECK_VERSION_REQ)),
                    Version = 1u
                };
                if (!SendIoctlStruct(h, IOCTL_VIGEM_CHECK_VERSION, verReq))
                {
                    int err = Marshal.GetLastWin32Error();
                    CloseHandle(h);
                    _statusText = "ViGEmBus version check failed (error " + err + ").";
                    message = _statusText;
                    return false;
                }

                VIGEM_PLUGIN_TARGET_REQ plugReq = new VIGEM_PLUGIN_TARGET_REQ
                {
                    Size = (uint)Marshal.SizeOf(typeof(VIGEM_PLUGIN_TARGET_REQ)),
                    SerialNo = 1u,
                    TargetType = 0u, // Xbox 360 Wired
                    VendorId = 0x045E,
                    ProductId = 0x028E
                };
                if (!SendIoctlStruct(h, IOCTL_VIGEM_PLUGIN_TARGET, plugReq))
                {
                    int err = Marshal.GetLastWin32Error();
                    CloseHandle(h);
                    _statusText = "Failed to plug virtual Xbox 360 pad (error " + err + ").";
                    message = _statusText;
                    return false;
                }

                VIGEM_WAIT_DEVICE_READY_REQ waitReq = new VIGEM_WAIT_DEVICE_READY_REQ
                {
                    Size = (uint)Marshal.SizeOf(typeof(VIGEM_WAIT_DEVICE_READY_REQ)),
                    SerialNo = 1u
                };
                SendIoctlStruct(h, IOCTL_VIGEM_WAIT_DEVICE_READY, waitReq);

                _vigemHandle = h;
                _vigemConnected = true;
                _stopRequested = false;
                _running = true;
                _largeMotor = 0;
                _smallMotor = 0;
                _steerOut = 0;
                _throttleOut = 0;
                _brakeOut = 0;
                _thumbRxOut = 0;
                _thumbRyOut = 0;
                _stopEvent = new ManualResetEvent(false);

                string hwName;
                bool hidPresent = IsFanatecHidHardwarePresent(out hwName);
                string joyName;
                int joyIdx = FindPreferredWheelSlot(out joyName);
                _fanatecFound = hidPresent || joyIdx >= 0;
                _fanatecName = !string.IsNullOrEmpty(hwName)
                    ? hwName
                    : (joyIdx >= 0 ? joyName : "Waiting for wheel...");

                int shakerIdx = FindBassShakerWaveOutIndex(cfg);
                _shakerFound = shakerIdx >= 0;
                _shakerName = shakerIdx >= 0 ? GetWaveOutName((uint)shakerIdx) : "Not detected";

                _statusText = _fanatecFound
                    ? string.Format("Active: {0} -> Xbox 360 + Shaker", _fanatecName)
                    : "Active: Virtual Xbox 360 ready (connect Fanatec)";

                _inputThread = new Thread(InputLoop);
                _inputThread.IsBackground = true;
                _inputThread.Start();

                _rumbleThread = new Thread(RumbleListenerLoop);
                _rumbleThread.IsBackground = true;
                _rumbleThread.Start();

                _audioThread = new Thread(ShakerAudioLoop);
                _audioThread.IsBackground = true;
                _audioThread.Start();

                message = _statusText;
                return true;
            }
        }

        public static void Stop()
        {
            Thread tIn = null;
            Thread tRum = null;
            Thread tAud = null;
            IntPtr h = IntPtr.Zero;
            ManualResetEvent ev = null;

            lock (SyncLock)
            {
                if (!_running && _vigemHandle == IntPtr.Zero)
                {
                    return;
                }

                _stopRequested = true;
                _running = false;
                tIn = _inputThread;
                tRum = _rumbleThread;
                tAud = _audioThread;
                h = _vigemHandle;
                ev = _stopEvent;
                _inputThread = null;
                _rumbleThread = null;
                _audioThread = null;
                _vigemHandle = IntPtr.Zero;
                _stopEvent = null;
            }

            if (ev != null)
            {
                try { ev.Set(); } catch { }
            }

            if (h != IntPtr.Zero)
            {
                try
                {
                    VIGEM_UNPLUG_TARGET_REQ unplug = new VIGEM_UNPLUG_TARGET_REQ
                    {
                        Size = (uint)Marshal.SizeOf(typeof(VIGEM_UNPLUG_TARGET_REQ)),
                        SerialNo = 1u
                    };
                    SendIoctlStruct(h, IOCTL_VIGEM_UNPLUG_TARGET, unplug);
                }
                catch { }
                try { CancelIoEx(h, IntPtr.Zero); } catch { }
            }

            if (tIn != null) { try { tIn.Join(600); } catch { } }
            if (tRum != null) { try { tRum.Join(600); } catch { } }
            if (tAud != null) { try { tAud.Join(800); } catch { } }

            if (h != IntPtr.Zero)
            {
                try { CloseHandle(h); } catch { }
            }
            if (ev != null)
            {
                try { ev.Close(); } catch { }
            }

            _vigemConnected = false;
            _largeMotor = 0;
            _smallMotor = 0;
            _steerOut = 0;
            _throttleOut = 0;
            _brakeOut = 0;
            _thumbRxOut = 0;
            _thumbRyOut = 0;
            _statusText = "Stopped";
        }

        public static void TriggerTestRumble(int durationMs)
        {
            long ticks = DateTime.UtcNow.AddMilliseconds(Math.Max(200, durationMs)).Ticks;
            Interlocked.Exchange(ref _testRumbleEndTicks, ticks);
        }

        public static void RecalibratePedals()
        {
            Interlocked.Increment(ref _recalibrateSeq);
        }

        private sealed class PedalTracker
        {
            public bool Initialized;
            public uint RestValue;
            public bool Moved;
            public uint LastRaw;

            public void Reset()
            {
                Initialized = false;
                RestValue = 0;
                Moved = false;
                LastRaw = 0;
            }

            public void Feed(uint rawVal)
            {
                LastRaw = rawVal;
                if (!Initialized)
                {
                    RestValue = rawVal;
                    Initialized = true;
                    Moved = false;
                    return;
                }
                long diff = Math.Abs((long)rawVal - (long)RestValue);
                if (diff > 1800)
                {
                    Moved = true;
                }
            }

            public byte ComputeNormalized(bool invertOverride)
            {
                if (!Initialized || !Moved)
                {
                    return 0;
                }

                double frac;
                if (RestValue >= 48000u)
                {
                    // Pedal rests near 65535 and travels toward 0 when pressed
                    frac = ((double)RestValue - (double)LastRaw) / Math.Max(1000.0, (double)RestValue);
                }
                else if (RestValue <= 17500u)
                {
                    // Pedal rests near 0 and travels toward 65535 when pressed
                    frac = ((double)LastRaw - (double)RestValue) / Math.Max(1000.0, 65535.0 - (double)RestValue);
                }
                else
                {
                    // Center-resting axis (e.g. combined pedals near 32767)
                    frac = invertOverride
                        ? ((double)RestValue - (double)LastRaw) / Math.Max(1000.0, (double)RestValue)
                        : ((double)LastRaw - (double)RestValue) / Math.Max(1000.0, 65535.0 - (double)RestValue);
                }

                if (frac < 0.02) return 0;
                if (frac > 1.0) frac = 1.0;
                return (byte)Math.Round(frac * 255.0);
            }
        }

        private sealed class HidAxisSpec
        {
            public ushort Usage;
            public ushort LinkCollection;
            public byte ReportId;
            public ushort BitSize;
            public int LogicalMin;
            public long Span;
        }

        private sealed class FanatecHidReader : IDisposable
        {
            private readonly string _displayName;
            private IntPtr _handle;
            private IntPtr _preparsed;
            private int _reportLen;
            private IntPtr _readBuf;
            private IntPtr _ovPtr;
            private ManualResetEvent _readEvent;
            private byte[] _managedBuf;
            private bool _pending;
            private bool _faulted;

            private readonly List<HidAxisSpec> _axes = new List<HidAxisSpec>();
            private ushort _buttonLinkCollection;
            private int _buttonCapCount;

            public bool HasUsefulData;
            public bool HasX;
            public uint XVal;
            public bool HasY;
            public uint YVal;
            public bool HasZ;
            public uint ZVal;
            public bool HasRx;
            public uint RxVal;
            public bool HasRy;
            public uint RyVal;
            public bool HasRz;
            public uint RzVal;
            public bool HasSlider;
            public uint SliderVal;
            public bool HasHat;
            public uint HatPov;
            public uint ButtonsMask;
            public DateTime LastReportUtc;

            public string DisplayName { get { return _displayName; } }
            public bool IsFaulted { get { return _faulted; } }
            public bool HasAxes { get { return _axes.Count > 0; } }

            private FanatecHidReader(string name, IntPtr h, IntPtr ppd, int reportLen, List<HidAxisSpec> axes, ushort btnLinkCol, int btnCaps)
            {
                _displayName = name;
                _handle = h;
                _preparsed = ppd;
                _reportLen = reportLen;
                _axes = axes;
                _buttonLinkCollection = btnLinkCol;
                _buttonCapCount = btnCaps;

                _readBuf = Marshal.AllocHGlobal(Math.Max(64, reportLen));
                _ovPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(OVERLAPPED_BLOCK)));
                _readEvent = new ManualResetEvent(false);
                _managedBuf = new byte[reportLen];
                LastReportUtc = DateTime.MinValue;
                QueueRead();
            }

            public static FanatecHidReader TryOpen(string devicePath)
            {
                IntPtr h = CreateFile(
                    devicePath,
                    GENERIC_READ,
                    FILE_SHARE_READ | FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_OVERLAPPED,
                    IntPtr.Zero);
                if (h == IntPtr.Zero || h == new IntPtr(-1))
                {
                    return null;
                }

                IntPtr ppd = IntPtr.Zero;
                try
                {
                    HIDD_ATTRIBUTES attr = new HIDD_ATTRIBUTES();
                    attr.Size = (uint)Marshal.SizeOf(typeof(HIDD_ATTRIBUTES));
                    HidD_GetAttributes(h, ref attr);

                    string prod = ReadProductString(h);
                    string label = !string.IsNullOrEmpty(prod)
                        ? prod
                        : string.Format("Fanatec Wheelbase ({0:X4}:{1:X4})", attr.VendorID, attr.ProductID);

                    if (!HidD_GetPreparsedData(h, out ppd) || ppd == IntPtr.Zero)
                    {
                        CloseHandle(h);
                        return null;
                    }

                    HIDP_CAPS caps;
                    if (HidP_GetCaps(ppd, out caps) != HIDP_STATUS_SUCCESS || caps.InputReportByteLength == 0)
                    {
                        HidD_FreePreparsedData(ppd);
                        CloseHandle(h);
                        return null;
                    }

                    if (caps.NumberInputValueCaps == 0 && caps.NumberInputButtonCaps == 0)
                    {
                        HidD_FreePreparsedData(ppd);
                        CloseHandle(h);
                        return null;
                    }

                    List<HidAxisSpec> axes = new List<HidAxisSpec>();
                    if (caps.NumberInputValueCaps > 0)
                    {
                        ushort vcLen = caps.NumberInputValueCaps;
                        HIDP_VALUE_CAPS[] vcs = new HIDP_VALUE_CAPS[vcLen];
                        if (HidP_GetValueCaps(0, vcs, ref vcLen, ppd) == HIDP_STATUS_SUCCESS)
                        {
                            for (int i = 0; i < vcLen; i++)
                            {
                                HIDP_VALUE_CAPS vc = vcs[i];
                                if (vc.UsagePage != HID_USAGE_PAGE_GENERIC || vc.IsRange != 0)
                                {
                                    continue;
                                }
                                ushort u = vc.UsageMin;
                                if (u != HID_USAGE_GENERIC_X && u != HID_USAGE_GENERIC_Y && u != HID_USAGE_GENERIC_Z &&
                                    u != HID_USAGE_GENERIC_RX && u != HID_USAGE_GENERIC_RY && u != HID_USAGE_GENERIC_RZ &&
                                    u != HID_USAGE_GENERIC_SLIDER && u != HID_USAGE_GENERIC_DIAL && u != HID_USAGE_GENERIC_HAT)
                                {
                                    continue;
                                }

                                int lmin = vc.LogicalMin;
                                int lmax = vc.LogicalMax;
                                long span;
                                if (u == HID_USAGE_GENERIC_HAT)
                                {
                                    span = Math.Max(1L, (long)lmax - (long)lmin);
                                }
                                else if (lmax > lmin)
                                {
                                    span = (long)lmax - (long)lmin;
                                }
                                else
                                {
                                    lmin = 0;
                                    span = (vc.BitSize > 0 && vc.BitSize <= 31) ? ((1L << vc.BitSize) - 1L) : 65535L;
                                }

                                HidAxisSpec spec = new HidAxisSpec();
                                spec.Usage = u;
                                spec.LinkCollection = vc.LinkCollection;
                                spec.ReportId = vc.ReportID;
                                spec.BitSize = vc.BitSize;
                                spec.LogicalMin = lmin;
                                spec.Span = Math.Max(1L, span);
                                axes.Add(spec);
                            }
                        }
                    }

                    return new FanatecHidReader(label, h, ppd, caps.InputReportByteLength, axes, 0, caps.NumberInputButtonCaps);
                }
                catch
                {
                    if (ppd != IntPtr.Zero) { try { HidD_FreePreparsedData(ppd); } catch { } }
                    CloseHandle(h);
                    return null;
                }
            }

            private static string ReadProductString(IntPtr h)
            {
                IntPtr buf = Marshal.AllocHGlobal(256);
                try
                {
                    if (HidD_GetProductString(h, buf, 256))
                    {
                        return (Marshal.PtrToStringUni(buf) ?? "").Trim();
                    }
                }
                catch
                {
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
                return "";
            }

            private void QueueRead()
            {
                if (_handle == IntPtr.Zero || _faulted || _pending)
                {
                    return;
                }
                _readEvent.Reset();
                OVERLAPPED_BLOCK ov = new OVERLAPPED_BLOCK();
                ov.hEvent = _readEvent.SafeWaitHandle.DangerousGetHandle();
                Marshal.StructureToPtr(ov, _ovPtr, false);

                uint bytesRead;
                bool ok = ReadFile(_handle, _readBuf, (uint)_reportLen, out bytesRead, _ovPtr);
                if (ok)
                {
                    if (bytesRead > 0)
                    {
                        ProcessReport((int)Math.Min(bytesRead, (uint)_reportLen));
                    }
                    QueueRead();
                    return;
                }

                int err = Marshal.GetLastWin32Error();
                if (err == ERROR_IO_PENDING)
                {
                    _pending = true;
                }
                else
                {
                    _faulted = true;
                }
            }

            public void DrainPending()
            {
                if (_handle == IntPtr.Zero || _faulted)
                {
                    return;
                }

                for (int iter = 0; iter < 12; iter++)
                {
                    if (!_pending)
                    {
                        QueueRead();
                        if (!_pending) break;
                    }

                    uint bytesRead;
                    if (!GetOverlappedResult(_handle, _ovPtr, out bytesRead, false))
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err != 996 && err != ERROR_IO_PENDING) // 996 = ERROR_IO_INCOMPLETE
                        {
                            _faulted = true;
                        }
                        break;
                    }

                    _pending = false;
                    if (bytesRead > 0)
                    {
                        ProcessReport((int)Math.Min(bytesRead, (uint)_reportLen));
                    }
                    QueueRead();
                }
            }

            private void ProcessReport(int len)
            {
                if (len <= 0) return;
                Marshal.Copy(_readBuf, _managedBuf, 0, len);
                byte rid = _managedBuf[0];
                HasUsefulData = true;
                LastReportUtc = DateTime.UtcNow;

                for (int i = 0; i < _axes.Count; i++)
                {
                    HidAxisSpec ax = _axes[i];
                    if (ax.ReportId != 0 && ax.ReportId != rid)
                    {
                        continue;
                    }

                    uint raw;
                    int st = HidP_GetUsageValue(0, HID_USAGE_PAGE_GENERIC, ax.LinkCollection, ax.Usage, out raw, _preparsed, _managedBuf, (uint)len);
                    if (st != HIDP_STATUS_SUCCESS)
                    {
                        continue;
                    }

                    if (ax.Usage == HID_USAGE_GENERIC_HAT)
                    {
                        int hatMin = ax.LogicalMin;
                        int stepCount = (int)ax.Span + 1;
                        int idx = (int)raw - hatMin;
                        if (idx >= 0 && idx < 8 && stepCount >= 4 && stepCount <= 8)
                        {
                            HasHat = true;
                            HatPov = (uint)(idx * (stepCount == 4 ? 9000 : 4500));
                        }
                        else
                        {
                            HasHat = true;
                            HatPov = 0xFFFFFFFF;
                        }
                        continue;
                    }

                    long signedVal = raw;
                    if (ax.LogicalMin < 0 && ax.BitSize > 0 && ax.BitSize < 32)
                    {
                        uint signBit = 1u << (ax.BitSize - 1);
                        if ((raw & signBit) != 0)
                        {
                            signedVal = (long)raw - (1L << ax.BitSize);
                        }
                    }

                    double norm = (double)(signedVal - ax.LogicalMin) / (double)ax.Span;
                    if (norm < 0.0) norm = 0.0;
                    if (norm > 1.0) norm = 1.0;
                    uint val65k = (uint)Math.Round(norm * 65535.0);

                    if (ax.Usage == HID_USAGE_GENERIC_X) { HasX = true; XVal = val65k; }
                    else if (ax.Usage == HID_USAGE_GENERIC_Y) { HasY = true; YVal = val65k; }
                    else if (ax.Usage == HID_USAGE_GENERIC_Z) { HasZ = true; ZVal = val65k; }
                    else if (ax.Usage == HID_USAGE_GENERIC_RX) { HasRx = true; RxVal = val65k; }
                    else if (ax.Usage == HID_USAGE_GENERIC_RY) { HasRy = true; RyVal = val65k; }
                    else if (ax.Usage == HID_USAGE_GENERIC_RZ) { HasRz = true; RzVal = val65k; }
                    else if (ax.Usage == HID_USAGE_GENERIC_SLIDER || ax.Usage == HID_USAGE_GENERIC_DIAL) { HasSlider = true; SliderVal = val65k; }
                }

                if (_buttonCapCount > 0)
                {
                    ushort[] usages = new ushort[64];
                    uint uLen = (uint)usages.Length;
                    int bst = HidP_GetUsages(0, HID_USAGE_PAGE_BUTTON, _buttonLinkCollection, usages, ref uLen, _preparsed, _managedBuf, (uint)len);
                    if (bst == HIDP_STATUS_SUCCESS)
                    {
                        uint mask = 0;
                        for (int b = 0; b < uLen; b++)
                        {
                            int btnIndex = usages[b] - 1;
                            if (btnIndex >= 0 && btnIndex < 32)
                            {
                                mask |= (1u << btnIndex);
                            }
                        }
                        ButtonsMask = mask;
                    }
                }
            }

            public void Dispose()
            {
                if (_handle != IntPtr.Zero)
                {
                    try { CancelIoEx(_handle, IntPtr.Zero); } catch { }
                    try { CloseHandle(_handle); } catch { }
                    _handle = IntPtr.Zero;
                }
                if (_preparsed != IntPtr.Zero)
                {
                    try { HidD_FreePreparsedData(_preparsed); } catch { }
                    _preparsed = IntPtr.Zero;
                }
                if (_readEvent != null)
                {
                    try { _readEvent.Close(); } catch { }
                    _readEvent = null;
                }
                if (_readBuf != IntPtr.Zero)
                {
                    try { Marshal.FreeHGlobal(_readBuf); } catch { }
                    _readBuf = IntPtr.Zero;
                }
                if (_ovPtr != IntPtr.Zero)
                {
                    try { Marshal.FreeHGlobal(_ovPtr); } catch { }
                    _ovPtr = IntPtr.Zero;
                }
            }
        }

        private static bool IsFanatecHidHardwarePresent(out string friendlyName)
        {
            friendlyName = "";
            List<string> paths = EnumerateFanatecHidPaths();
            if (paths.Count == 0)
            {
                return false;
            }
            for (int i = 0; i < paths.Count; i++)
            {
                IntPtr h = CreateFile(paths[i], 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                if (h != IntPtr.Zero && h != new IntPtr(-1))
                {
                    try
                    {
                        IntPtr pBuf = Marshal.AllocHGlobal(256);
                        try
                        {
                            if (HidD_GetProductString(h, pBuf, 256))
                            {
                                string s = (Marshal.PtrToStringUni(pBuf) ?? "").Trim();
                                if (!string.IsNullOrEmpty(s))
                                {
                                    friendlyName = s;
                                    return true;
                                }
                            }
                        }
                        finally { Marshal.FreeHGlobal(pBuf); }

                        HIDD_ATTRIBUTES attr = new HIDD_ATTRIBUTES();
                        attr.Size = (uint)Marshal.SizeOf(typeof(HIDD_ATTRIBUTES));
                        if (HidD_GetAttributes(h, ref attr) && attr.VendorID == 0x0EB7)
                        {
                            friendlyName = string.Format("Fanatec Wheelbase (0EB7:{0:X4})", attr.ProductID);
                            return true;
                        }
                    }
                    finally { CloseHandle(h); }
                }
            }
            friendlyName = "Fanatec Wheelbase (VID_0EB7)";
            return true;
        }

        private static List<string> EnumerateFanatecHidPaths()
        {
            List<string> paths = new List<string>();
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);
            IntPtr hSet = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (hSet == IntPtr.Zero || hSet == new IntPtr(-1))
            {
                return paths;
            }

            try
            {
                uint idx = 0;
                while (true)
                {
                    SP_DEVICE_INTERFACE_DATA ifData = new SP_DEVICE_INTERFACE_DATA();
                    ifData.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                    if (!SetupDiEnumDeviceInterfaces(hSet, IntPtr.Zero, ref hidGuid, idx, ref ifData))
                    {
                        break;
                    }
                    idx++;

                    uint req = 0;
                    SetupDiGetDeviceInterfaceDetail(hSet, ref ifData, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req == 0) continue;

                    IntPtr buf = Marshal.AllocHGlobal((int)req);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (SetupDiGetDeviceInterfaceDetail(hSet, ref ifData, buf, req, out req, IntPtr.Zero))
                        {
                            string path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4)) ?? "";
                            if (path.IndexOf("vid_0eb7", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                paths.Add(path);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buf);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(hSet);
            }
            return paths;
        }

        private static void InputLoop()
        {
            List<FanatecHidReader> hidReaders = new List<FanatecHidReader>();
            int scanTick = 0;
            int lastRecalSeq = _recalibrateSeq;
            int capsSize = Marshal.SizeOf(typeof(JOYCAPSW));
            int joyInfoSize = Marshal.SizeOf(typeof(JOYINFOEX));

            PedalTracker throtZ = new PedalTracker();
            PedalTracker throtY = new PedalTracker();
            PedalTracker brakeRz = new PedalTracker();
            PedalTracker brakeU = new PedalTracker();

            try
            {
                while (!_stopRequested)
                {
                    IntPtr h = _vigemHandle;
                    if (h == IntPtr.Zero)
                    {
                        break;
                    }

                    int curRecal = _recalibrateSeq;
                    if (curRecal != lastRecalSeq)
                    {
                        lastRecalSeq = curRecal;
                        throtZ.Reset();
                        throtY.Reset();
                        brakeRz.Reset();
                        brakeU.Reset();
                    }

                    bool hasFault = false;
                    for (int r = 0; r < hidReaders.Count; r++)
                    {
                        if (hidReaders[r].IsFaulted)
                        {
                            hasFault = true;
                            break;
                        }
                    }

                    bool needHidScan = (scanTick == 0) || hasFault || (hidReaders.Count == 0 && (scanTick % 125 == 0));
                    if (needHidScan)
                    {
                        if (hasFault)
                        {
                            for (int r = hidReaders.Count - 1; r >= 0; r--)
                            {
                                if (hidReaders[r].IsFaulted)
                                {
                                    hidReaders[r].Dispose();
                                    hidReaders.RemoveAt(r);
                                }
                            }
                        }

                        if (hidReaders.Count == 0)
                        {
                            List<string> paths = EnumerateFanatecHidPaths();
                            for (int p = 0; p < paths.Count; p++)
                            {
                                FanatecHidReader rd = FanatecHidReader.TryOpen(paths[p]);
                                if (rd != null)
                                {
                                    hidReaders.Add(rd);
                                }
                            }
                        }
                    }
                    scanTick++;

                    AppConfig cfg = _cfg ?? new AppConfig();
                    uint steerRaw = 32767u;
                    bool hasSteer = false;
                    bool hasHidData = false;
                    uint mergedBtns = 0;
                    uint mergedPov = 0xFFFFFFFF;
                    string detectedName = "";
                    short thumbRx = 0;
                    short thumbRy = 0;

                    // 1) Drain native HID reports from all open Fanatec interfaces (col01/col02/col03)
                    for (int r = 0; r < hidReaders.Count; r++)
                    {
                        FanatecHidReader rd = hidReaders[r];
                        rd.DrainPending();
                        if (string.IsNullOrEmpty(detectedName)) detectedName = rd.DisplayName;
                        if (rd.HasUsefulData)
                        {
                            hasHidData = true;
                            if (rd.HasAxes && rd.HasX)
                            {
                                steerRaw = rd.XVal;
                                hasSteer = true;
                            }
                            if (rd.HasZ) throtZ.Feed(rd.ZVal);
                            if (rd.HasY) throtY.Feed(rd.YVal);
                            if (rd.HasRz) brakeRz.Feed(rd.RzVal);
                            // Route Left Mini-Joystick (Rx, Ry) to Xbox Right Thumbstick (Camera / Look Around)
                            if (rd.HasRx) thumbRx = MapThumbAxis(rd.RxVal, false);
                            if (rd.HasRy) thumbRy = MapThumbAxis(rd.RyVal, true);
                            mergedBtns |= rd.ButtonsMask;
                            if (rd.HasHat && rd.HatPov != 0xFFFFFFFF) mergedPov = rd.HatPov;
                        }
                    }

                    // 2) Fallback: poll active non-Xbox360 winmm slots when no native HID reader is open
                    bool hasWinmmData = false;
                    if (hidReaders.Count == 0)
                    {
                        uint winmmCount = joyGetNumDevs();
                        for (uint slot = 0; slot < winmmCount && slot < 16; slot++)
                        {
                            JOYCAPSW caps;
                            bool hasCaps = joyGetDevCapsW(slot, out caps, (uint)capsSize) == 0;
                            if (hasCaps && caps.wMid == 0x045E && caps.wPid == 0x028E)
                            {
                                continue;
                            }

                            JOYINFOEX info = new JOYINFOEX();
                            info.dwSize = (uint)joyInfoSize;
                            info.dwFlags = 0x000000FF;
                            if (joyGetPosEx(slot, ref info) != 0)
                            {
                                continue;
                            }

                            hasWinmmData = true;
                            if (string.IsNullOrEmpty(detectedName))
                            {
                                string pName = hasCaps ? (caps.szPname ?? "").Trim() : "";
                                detectedName = string.IsNullOrEmpty(pName) ? ("Wheel Slot #" + slot) : pName;
                            }

                            if (!hasSteer)
                            {
                                steerRaw = info.dwXpos;
                                hasSteer = true;
                            }
                            if (!hasHidData)
                            {
                                throtZ.Feed(info.dwZpos);
                                throtY.Feed(info.dwYpos);
                                brakeRz.Feed(info.dwRpos);
                                brakeU.Feed(info.dwUpos);
                                mergedBtns |= info.dwButtons;
                                if (info.dwPOV != 0xFFFFFFFF && info.dwPOV <= 36000)
                                {
                                    mergedPov = info.dwPOV;
                                }
                            }
                        }
                    }

                    if (hidReaders.Count > 0 || hasWinmmData)
                    {
                        string hwName;
                        if (string.IsNullOrEmpty(detectedName) && IsFanatecHidHardwarePresent(out hwName))
                        {
                            detectedName = hwName;
                        }
                        _fanatecFound = true;
                        _fanatecName = !string.IsNullOrEmpty(detectedName) ? detectedName : "Fanatec Wheelbase";
                    }
                    else
                    {
                        string hwName;
                        if (IsFanatecHidHardwarePresent(out hwName))
                        {
                            _fanatecFound = true;
                            _fanatecName = hwName + " (polling HID...)";
                        }
                        else
                        {
                            _fanatecFound = false;
                            _fanatecName = "No wheel detected";
                        }
                    }

                    short steer = hasSteer
                        ? MapSteering(steerRaw, cfg.ArcadeSteeringSensitivity, cfg.ArcadeAntiDeadzonePercent)
                        : (short)0;

                    byte tZ = throtZ.ComputeNormalized(cfg.ArcadeInvertPedals);
                    byte tY = throtY.ComputeNormalized(cfg.ArcadeInvertPedals);
                    byte trigR = Math.Max(tZ, tY);

                    byte bRz = brakeRz.ComputeNormalized(cfg.ArcadeInvertPedals);
                    byte bU = brakeU.ComputeNormalized(cfg.ArcadeInvertPedals);
                    byte trigL = Math.Max(bRz, bU);

                    bool rtOverride, ltOverride;
                    ushort xButtons = MapButtonsAndPov(mergedBtns, mergedPov, cfg, out rtOverride, out ltOverride);
                    if (rtOverride) trigR = 255;
                    if (ltOverride) trigL = 255;

                    _steerOut = steer;
                    _throttleOut = trigR;
                    _brakeOut = trigL;
                    _thumbRxOut = thumbRx;
                    _thumbRyOut = thumbRy;
                    _rawButtons = mergedBtns;
                    _mappedButtons = xButtons;
                    _rawPov = mergedPov;

                    XUSB_SUBMIT_REPORT_REQ rep = new XUSB_SUBMIT_REPORT_REQ
                    {
                        Size = (uint)Marshal.SizeOf(typeof(XUSB_SUBMIT_REPORT_REQ)),
                        SerialNo = 1u,
                        wButtons = xButtons,
                        bLeftTrigger = trigL,
                        bRightTrigger = trigR,
                        sThumbLX = steer,
                        sThumbLY = 0,
                        sThumbRX = thumbRx,
                        sThumbRY = thumbRy
                    };

                    SendIoctlStruct(h, IOCTL_XUSB_SUBMIT_REPORT, rep);
                    Thread.Sleep(8);
                }
            }
            finally
            {
                for (int r = 0; r < hidReaders.Count; r++)
                {
                    hidReaders[r].Dispose();
                }
            }
        }

        private static short MapSteering(uint rawX, double sensitivity, int antiDeadzonePct)
        {
            double norm = ((double)rawX - 32767.5) / 32767.5;
            if (Math.Abs(norm) < 0.008)
            {
                return 0;
            }

            double sens = sensitivity > 0.2 ? sensitivity : 2.4;
            double scaled = norm * sens;
            double sign = scaled < 0 ? -1.0 : 1.0;
            double mag = Math.Min(1.0, Math.Abs(scaled));

            double adz = Math.Max(0, Math.Min(35, antiDeadzonePct)) / 100.0;
            if (adz > 0.0 && mag > 0.001)
            {
                mag = adz + (1.0 - adz) * mag;
            }

            int val = (int)Math.Round(sign * mag * 32767.0);
            if (val > 32767) val = 32767;
            if (val < -32767) val = -32767;
            return (short)val;
        }

        private static short MapThumbAxis(uint val65k, bool invert, int deadzone = 3500)
        {
            int rawOffset = (int)val65k - 32768;
            if (invert) rawOffset = -rawOffset;

            int absVal = Math.Abs(rawOffset);
            if (absVal <= deadzone) return 0;

            double scaled = (double)(absVal - deadzone) / (32768.0 - deadzone);
            if (scaled > 1.0) scaled = 1.0;
            int sign = rawOffset > 0 ? 1 : -1;
            int result = (int)Math.Round(sign * scaled * 32767.0);
            if (result < -32768) result = -32768;
            if (result > 32767) result = 32767;
            return (short)result;
        }

        public static ushort ParseXboxButton(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            string n = name.Trim().ToUpperInvariant();
            switch (n)
            {
                case "A": return XUSB_GAMEPAD_A;
                case "B": return XUSB_GAMEPAD_B;
                case "X": return XUSB_GAMEPAD_X;
                case "Y": return XUSB_GAMEPAD_Y;
                case "LB":
                case "LEFT_SHOULDER": return XUSB_GAMEPAD_LEFT_SHOULDER;
                case "RB":
                case "RIGHT_SHOULDER": return XUSB_GAMEPAD_RIGHT_SHOULDER;
                case "START": return XUSB_GAMEPAD_START;
                case "BACK": return XUSB_GAMEPAD_BACK;
                case "LS":
                case "LEFT_THUMB": return XUSB_GAMEPAD_LEFT_THUMB;
                case "RS":
                case "RIGHT_THUMB": return XUSB_GAMEPAD_RIGHT_THUMB;
                case "DPAD_UP":
                case "DPADUP": return XUSB_GAMEPAD_DPAD_UP;
                case "DPAD_DOWN":
                case "DPADDOWN": return XUSB_GAMEPAD_DPAD_DOWN;
                case "DPAD_LEFT":
                case "DPADLEFT": return XUSB_GAMEPAD_DPAD_LEFT;
                case "DPAD_RIGHT":
                case "DPADRIGHT": return XUSB_GAMEPAD_DPAD_RIGHT;
                case "GUIDE": return XUSB_GAMEPAD_GUIDE;
                default: return 0;
            }
        }

        private static ushort MapButtonsAndPov(uint rawBtns, uint pov, AppConfig cfg, out bool rtOverride, out bool ltOverride)
        {
            ushort xb = 0;
            rtOverride = false;
            ltOverride = false;

            if (pov != 0xFFFFFFFF && pov <= 36000)
            {
                uint deg = pov / 100;
                if (deg >= 315 || deg <= 45) xb |= XUSB_GAMEPAD_DPAD_UP;
                if (deg >= 45 && deg <= 135) xb |= XUSB_GAMEPAD_DPAD_RIGHT;
                if (deg >= 135 && deg <= 225) xb |= XUSB_GAMEPAD_DPAD_DOWN;
                if (deg >= 225 && deg <= 315) xb |= XUSB_GAMEPAD_DPAD_LEFT;
            }

            Dictionary<string, string> map = cfg != null ? cfg.ArcadeButtonMap : null;
            bool hasCustomMap = map != null && map.Count > 0;

            for (int b = 0; b < 32; b++)
            {
                if ((rawBtns & (1u << b)) == 0) continue;

                int btnNum = b + 1;
                string target = null;
                if (hasCustomMap && map.TryGetValue(btnNum.ToString(), out target))
                {
                    if (string.IsNullOrEmpty(target) || string.Equals(target, "None", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (string.Equals(target, "RT", StringComparison.OrdinalIgnoreCase))
                    {
                        rtOverride = true;
                        continue;
                    }
                    if (string.Equals(target, "LT", StringComparison.OrdinalIgnoreCase))
                    {
                        ltOverride = true;
                        continue;
                    }

                    ushort btnMask = ParseXboxButton(target);
                    if (btnMask != 0)
                    {
                        xb |= btnMask;
                        continue;
                    }
                }

                // Default fallback if button is not mapped or custom map is empty
                switch (b)
                {
                    case 0: xb |= XUSB_GAMEPAD_A; break;
                    case 1: xb |= XUSB_GAMEPAD_B; break;
                    case 2: xb |= XUSB_GAMEPAD_X; break;
                    case 3: xb |= XUSB_GAMEPAD_Y; break;
                    case 4: xb |= XUSB_GAMEPAD_RIGHT_SHOULDER; break;
                    case 5: xb |= XUSB_GAMEPAD_LEFT_SHOULDER; break;
                    case 6: xb |= XUSB_GAMEPAD_BACK; break;
                    case 7: xb |= XUSB_GAMEPAD_START; break;
                    case 8: xb |= XUSB_GAMEPAD_LEFT_THUMB; break;
                    case 9: xb |= XUSB_GAMEPAD_RIGHT_THUMB; break;
                    case 10: xb |= XUSB_GAMEPAD_A; break;
                    case 11: xb |= XUSB_GAMEPAD_B; break;
                }
            }

            return xb;
        }

        private static void RumbleListenerLoop()
        {
            int size = Marshal.SizeOf(typeof(XUSB_REQUEST_NOTIFICATION_MSG));
            IntPtr inPtr = Marshal.AllocHGlobal(size);
            IntPtr outPtr = Marshal.AllocHGlobal(size);
            IntPtr ovPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(OVERLAPPED_BLOCK)));
            ManualResetEvent ioEvent = new ManualResetEvent(false);

            try
            {
                while (!_stopRequested)
                {
                    IntPtr h = _vigemHandle;
                    ManualResetEvent stopEv = _stopEvent;
                    if (h == IntPtr.Zero || stopEv == null)
                    {
                        break;
                    }

                    XUSB_REQUEST_NOTIFICATION_MSG req = new XUSB_REQUEST_NOTIFICATION_MSG
                    {
                        Size = (uint)size,
                        SerialNo = 1u
                    };
                    Marshal.StructureToPtr(req, inPtr, false);

                    ioEvent.Reset();
                    OVERLAPPED_BLOCK ov = new OVERLAPPED_BLOCK();
                    ov.hEvent = ioEvent.SafeWaitHandle.DangerousGetHandle();
                    Marshal.StructureToPtr(ov, ovPtr, false);

                    uint bytesRet;
                    bool ok = DeviceIoControl(
                        h,
                        IOCTL_XUSB_REQUEST_NOTIFICATION,
                        inPtr,
                        (uint)size,
                        outPtr,
                        (uint)size,
                        out bytesRet,
                        ovPtr);

                    if (!ok)
                    {
                        int lastErr = Marshal.GetLastWin32Error();
                        if (lastErr == ERROR_IO_PENDING)
                        {
                            int waitIdx = WaitHandle.WaitAny(new WaitHandle[] { ioEvent, stopEv });
                            if (waitIdx != 0)
                            {
                                CancelIoEx(h, ovPtr);
                                WaitHandle.WaitAny(new WaitHandle[] { ioEvent }, 150);
                                break;
                            }
                            ok = GetOverlappedResult(h, ovPtr, out bytesRet, false);
                        }
                        else
                        {
                            Thread.Sleep(50);
                            continue;
                        }
                    }

                    if (ok && bytesRet >= size)
                    {
                        XUSB_REQUEST_NOTIFICATION_MSG msg =
                            (XUSB_REQUEST_NOTIFICATION_MSG)Marshal.PtrToStructure(outPtr, typeof(XUSB_REQUEST_NOTIFICATION_MSG));
                        _largeMotor = msg.LargeMotor;
                        _smallMotor = msg.SmallMotor;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                try { ioEvent.Close(); } catch { }
                Marshal.FreeHGlobal(inPtr);
                Marshal.FreeHGlobal(outPtr);
                Marshal.FreeHGlobal(ovPtr);
            }
        }

        private static void ShakerAudioLoop()
        {
            const int sampleRate = 44100;
            const int framesPerBuf = 1764; // 40 ms @ 44.1 kHz
            const int channels = 2;
            const int bytesPerBuf = framesPerBuf * channels * 2;
            const int numBufs = 4;

            AppConfig cfg = _cfg ?? new AppConfig();
            int devIdx = FindBassShakerWaveOutIndex(cfg);
            if (devIdx < 0)
            {
                _shakerFound = false;
                _shakerName = "Bass Shaker audio device not found";
                return;
            }

            WAVEFORMATEX fmt = new WAVEFORMATEX
            {
                wFormatTag = 1,
                nChannels = channels,
                nSamplesPerSec = sampleRate,
                wBitsPerSample = 16,
                nBlockAlign = channels * 2,
                nAvgBytesPerSec = sampleRate * channels * 2,
                cbSize = 0
            };

            IntPtr hWave = IntPtr.Zero;
            if (waveOutOpen(out hWave, (uint)devIdx, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != MMSYSERR_NOERROR ||
                hWave == IntPtr.Zero)
            {
                _shakerFound = false;
                _shakerName = "Unable to open Bass Shaker audio";
                return;
            }

            _shakerFound = true;
            _shakerName = GetWaveOutName((uint)devIdx);

            int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
            IntPtr[] hdrPtrs = new IntPtr[numBufs];
            IntPtr[] pcmPtrs = new IntPtr[numBufs];
            short[] sampleBuf = new short[framesPerBuf * channels];
            byte[] byteBuf = new byte[bytesPerBuf];

            double phaseLow = 0.0;
            double phaseHigh = 0.0;
            double phaseEngine = 0.0;

            try
            {
                for (int i = 0; i < numBufs; i++)
                {
                    pcmPtrs[i] = Marshal.AllocHGlobal(bytesPerBuf);
                    WAVEHDR hStruct = new WAVEHDR();
                    hStruct.lpData = pcmPtrs[i];
                    hStruct.dwBufferLength = (uint)bytesPerBuf;
                    hdrPtrs[i] = Marshal.AllocHGlobal(hdrSize);
                    Marshal.StructureToPtr(hStruct, hdrPtrs[i], false);
                    waveOutPrepareHeader(hWave, hdrPtrs[i], (uint)hdrSize);

                    // Queue initial silent frames and mark DONE check smoothly via waveOutWrite
                    Marshal.Copy(byteBuf, 0, pcmPtrs[i], bytesPerBuf);
                    waveOutWrite(hWave, hdrPtrs[i], (uint)hdrSize);
                }

                while (!_stopRequested)
                {
                    bool wroteAny = false;
                    for (int i = 0; i < numBufs; i++)
                    {
                        if (_stopRequested) break;
                        WAVEHDR hState = (WAVEHDR)Marshal.PtrToStructure(hdrPtrs[i], typeof(WAVEHDR));
                        if ((hState.dwFlags & WHDR_DONE) == 0)
                        {
                            continue;
                        }

                        AppConfig curCfg = _cfg ?? new AppConfig();
                        double gain = Math.Max(0, Math.Min(100, curCfg.ArcadeShakerGainPercent)) / 100.0;

                        byte lm = _largeMotor;
                        byte sm = _smallMotor;
                        long testUntil = Interlocked.Read(ref _testRumbleEndTicks);
                        if (DateTime.UtcNow.Ticks < testUntil)
                        {
                            if (lm < 220) lm = 220;
                            if (sm < 160) sm = 160;
                        }

                        double lowAmp = (lm / 255.0) * 0.65;
                        double highAmp = (sm / 255.0) * 0.35;

                        double throttleAmp = 0.0;
                        double throttleFreq = 34.0;
                        if (curCfg.ArcadeShakerThrottleHum && _throttleOut > 8)
                        {
                            double tFrac = _throttleOut / 255.0;
                            throttleAmp = tFrac * 0.22;
                            throttleFreq = 34.0 + tFrac * 22.0;
                        }

                        double incLow = (2.0 * Math.PI * 38.0) / sampleRate;
                        double incHigh = (2.0 * Math.PI * 68.0) / sampleRate;
                        double incEng = (2.0 * Math.PI * throttleFreq) / sampleRate;

                        for (int s = 0; s < framesPerBuf; s++)
                        {
                            double mixed = 0.0;
                            if (lowAmp > 0.001) mixed += lowAmp * Math.Sin(phaseLow);
                            if (highAmp > 0.001) mixed += highAmp * Math.Sin(phaseHigh);
                            if (throttleAmp > 0.001) mixed += throttleAmp * Math.Sin(phaseEngine);

                            phaseLow += incLow;
                            phaseHigh += incHigh;
                            phaseEngine += incEng;

                            double v = mixed * gain * 32000.0;
                            if (v > 32767.0) v = 32767.0;
                            else if (v < -32767.0) v = -32767.0;
                            short pcmVal = (short)v;
                            sampleBuf[s * 2] = pcmVal;
                            sampleBuf[s * 2 + 1] = pcmVal;
                        }

                        if (phaseLow > 1000.0) phaseLow %= (2.0 * Math.PI);
                        if (phaseHigh > 1000.0) phaseHigh %= (2.0 * Math.PI);
                        if (phaseEngine > 1000.0) phaseEngine %= (2.0 * Math.PI);

                        Buffer.BlockCopy(sampleBuf, 0, byteBuf, 0, bytesPerBuf);
                        Marshal.Copy(byteBuf, 0, pcmPtrs[i], bytesPerBuf);
                        waveOutWrite(hWave, hdrPtrs[i], (uint)hdrSize);
                        wroteAny = true;
                    }

                    if (!wroteAny)
                    {
                        Thread.Sleep(15);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                try { waveOutReset(hWave); } catch { }
                for (int i = 0; i < numBufs; i++)
                {
                    if (hdrPtrs[i] != IntPtr.Zero)
                    {
                        try { waveOutUnprepareHeader(hWave, hdrPtrs[i], (uint)hdrSize); } catch { }
                        Marshal.FreeHGlobal(hdrPtrs[i]);
                    }
                    if (pcmPtrs[i] != IntPtr.Zero)
                    {
                        Marshal.FreeHGlobal(pcmPtrs[i]);
                    }
                }
                try { waveOutClose(hWave); } catch { }
            }
        }

        private static string GetWaveOutName(uint devId)
        {
            WAVEOUTCAPSW caps;
            if (waveOutGetDevCapsW((IntPtr)devId, out caps, (uint)Marshal.SizeOf(typeof(WAVEOUTCAPSW))) == MMSYSERR_NOERROR)
            {
                return (caps.szPname ?? "").Trim();
            }
            return "Audio Device " + devId;
        }

        private static int FindPreferredWheelSlot(out string deviceName)
        {
            deviceName = "";
            uint count = joyGetNumDevs();
            int capsSize = Marshal.SizeOf(typeof(JOYCAPSW));
            int infoSize = Marshal.SizeOf(typeof(JOYINFOEX));
            int fallbackIdx = -1;
            string fallbackName = "";

            for (uint i = 0; i < count && i < 16; i++)
            {
                JOYCAPSW caps;
                if (joyGetDevCapsW(i, out caps, (uint)capsSize) != 0)
                {
                    continue;
                }

                JOYINFOEX info = new JOYINFOEX();
                info.dwSize = (uint)infoSize;
                info.dwFlags = 0x000000FF;
                if (joyGetPosEx(i, ref info) != 0)
                {
                    continue;
                }

                string pname = (caps.szPname ?? "").Trim();
                // Skip Xbox 360 virtual controllers (0x045E / 0x028E) so we never self-loop
                if (caps.wMid == 0x045E && caps.wPid == 0x028E)
                {
                    continue;
                }

                if (caps.wMid == 0x0EB7 || pname.IndexOf("FANATEC", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    deviceName = string.IsNullOrEmpty(pname) ? "Fanatec Wheel" : pname;
                    return (int)i;
                }

                if (fallbackIdx < 0 && caps.wNumAxes >= 2)
                {
                    fallbackIdx = (int)i;
                    fallbackName = string.IsNullOrEmpty(pname) ? ("Controller #" + i) : pname;
                }
            }

            if (fallbackIdx >= 0)
            {
                deviceName = fallbackName;
                return fallbackIdx;
            }
            return -1;
        }

        private static string FindViGEmDevicePath()
        {
            Guid g = GuidVigemBus;
            IntPtr hSet = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (hSet == IntPtr.Zero || hSet == new IntPtr(-1))
            {
                return "";
            }

            try
            {
                SP_DEVICE_INTERFACE_DATA ifData = new SP_DEVICE_INTERFACE_DATA();
                ifData.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                if (!SetupDiEnumDeviceInterfaces(hSet, IntPtr.Zero, ref g, 0, ref ifData))
                {
                    return "";
                }

                uint req = 0;
                SetupDiGetDeviceInterfaceDetail(hSet, ref ifData, IntPtr.Zero, 0, out req, IntPtr.Zero);
                if (req == 0)
                {
                    return "";
                }

                IntPtr buf = Marshal.AllocHGlobal((int)req);
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(hSet, ref ifData, buf, req, out req, IntPtr.Zero))
                    {
                        return Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4)) ?? "";
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(hSet);
            }

            return "";
        }

        private static bool SendIoctlStruct<T>(IntPtr handle, uint ioctlCode, T structure) where T : struct
        {
            int size = Marshal.SizeOf(typeof(T));
            IntPtr buf = Marshal.AllocHGlobal(size);
            IntPtr ovPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(OVERLAPPED_BLOCK)));
            ManualResetEvent ev = new ManualResetEvent(false);

            try
            {
                Marshal.StructureToPtr(structure, buf, false);
                OVERLAPPED_BLOCK ov = new OVERLAPPED_BLOCK();
                ov.hEvent = ev.SafeWaitHandle.DangerousGetHandle();
                Marshal.StructureToPtr(ov, ovPtr, false);

                uint bytesRet;
                bool ok = DeviceIoControl(handle, ioctlCode, buf, (uint)size, IntPtr.Zero, 0, out bytesRet, ovPtr);
                if (!ok)
                {
                    if (Marshal.GetLastWin32Error() == ERROR_IO_PENDING)
                    {
                        if (!ev.WaitOne(2000))
                        {
                            CancelIoEx(handle, ovPtr);
                            ev.WaitOne(200);
                            return false;
                        }
                        return GetOverlappedResult(handle, ovPtr, out bytesRet, false);
                    }
                    return false;
                }
                return true;
            }
            finally
            {
                try { ev.Close(); } catch { }
                Marshal.FreeHGlobal(buf);
                Marshal.FreeHGlobal(ovPtr);
            }
        }
    }
}
