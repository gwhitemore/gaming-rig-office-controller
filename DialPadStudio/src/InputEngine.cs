using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DialPadStudio
{
    public class InputEngine : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int LLKHF_INJECTED = 0x10;

        private const int INPUT_MOUSE = 0;
        private const int INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        private LowLevelKeyboardProc _proc;
        private IntPtr _hookId = IntPtr.Zero;

        public Func<TriggerSpec, ActionSpec> ResolveTrigger { get; set; }
        public Action<TriggerSpec> OnLearnCaptured { get; set; }
        public Action<string> OnActionExecuted { get; set; }
        public Action<string> OnSwitchProfile { get; set; }
        public Action OnNextProfile { get; set; }

        public bool IsEnabled { get; set; }
        public bool IsLearning { get; set; }

        public InputEngine()
        {
            IsEnabled = true;
            _proc = HookCallback;
        }

        public void Start()
        {
            if (_hookId != IntPtr.Zero) return;
            using (var curProcess = Process.GetCurrentProcess())
            using (var curModule = curProcess.MainModule)
            {
                _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        public void Stop()
        {
            if (_hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private static bool IsModifierVk(int vk)
        {
            return vk == 0x10 || vk == 0x11 || vk == 0x12 || // Shift, Ctrl, Alt
                   vk == 0xA0 || vk == 0xA1 ||               // LShift, RShift
                   vk == 0xA2 || vk == 0xA3 ||               // LCtrl, RCtrl
                   vk == 0xA4 || vk == 0xA5 ||               // LAlt, RAlt
                   vk == 0x5B || vk == 0x5C;                 // LWin, RWin
        }

        private static bool IsKeyDown(int vk)
        {
            return (GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
            {
                var info = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                if ((info.flags & LLKHF_INJECTED) != 0)
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                int vk = (int)info.vkCode;
                if (IsModifierVk(vk))
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                bool ctrl = IsKeyDown(0x11);
                bool shift = IsKeyDown(0x10);
                bool alt = IsKeyDown(0x12);

                if (IsLearning)
                {
                    IsLearning = false;
                    var captured = new TriggerSpec((Keys)vk, ctrl, shift, alt);
                    var cb = OnLearnCaptured;
                    if (cb != null)
                    {
                        ThreadPool.QueueUserWorkItem(_ => cb(captured));
                    }
                    return (IntPtr)1;
                }

                if (IsEnabled && ResolveTrigger != null)
                {
                    var probe = new TriggerSpec((Keys)vk, ctrl, shift, alt);
                    var action = ResolveTrigger(probe);
                    if (action != null && action.Type != ActionType.None)
                    {
                        var actionCopy = action.Clone();
                        ThreadPool.QueueUserWorkItem(_ => ExecuteAction(actionCopy, shift, ctrl, alt));
                        return (IntPtr)1;
                    }
                }
            }

            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        public void ExecuteAction(ActionSpec action, bool releaseShift = false, bool releaseCtrl = false, bool releaseAlt = false)
        {
            if (action == null || action.Type == ActionType.None) return;

            try
            {
                int step = action.StepValue > 0 ? action.StepValue : 2;
                switch (action.Type)
                {
                    case ActionType.MasterVolumeUp:
                        CoreAudioHelper.AdjustMasterVolume(step);
                        break;
                    case ActionType.MasterVolumeDown:
                        CoreAudioHelper.AdjustMasterVolume(-step);
                        break;
                    case ActionType.MasterVolumeMute:
                        CoreAudioHelper.ToggleMasterMute();
                        break;
                    case ActionType.AppVolumeUp:
                        CoreAudioHelper.AdjustAppVolume(action.Target, step, false);
                        break;
                    case ActionType.AppVolumeDown:
                        CoreAudioHelper.AdjustAppVolume(action.Target, -step, false);
                        break;
                    case ActionType.AppVolumeMute:
                        CoreAudioHelper.AdjustAppVolume(action.Target, 0, true);
                        break;
                    case ActionType.MediaPlayPause:
                        SendSingleVk((ushort)Keys.MediaPlayPause);
                        break;
                    case ActionType.MediaNext:
                        SendSingleVk((ushort)Keys.MediaNextTrack);
                        break;
                    case ActionType.MediaPrev:
                        SendSingleVk((ushort)Keys.MediaPreviousTrack);
                        break;
                    case ActionType.MouseWheelUp:
                        SendWheel(120 * (action.StepValue > 0 ? action.StepValue : 1), action.Target, releaseShift, releaseCtrl, releaseAlt);
                        break;
                    case ActionType.MouseWheelDown:
                        SendWheel(-120 * (action.StepValue > 0 ? action.StepValue : 1), action.Target, releaseShift, releaseCtrl, releaseAlt);
                        break;
                    case ActionType.KeyCombo:
                        SendKeyCombo(action.Target, releaseShift, releaseCtrl, releaseAlt);
                        break;
                    case ActionType.LaunchApp:
                        if (!string.IsNullOrWhiteSpace(action.Target))
                        {
                            var psi = new ProcessStartInfo
                            {
                                FileName = action.Target.Trim(),
                                Arguments = action.Arguments ?? "",
                                UseShellExecute = true
                            };
                            Process.Start(psi);
                        }
                        break;
                    case ActionType.SwitchProfile:
                        if (OnSwitchProfile != null && !string.IsNullOrWhiteSpace(action.Target))
                            OnSwitchProfile(action.Target.Trim());
                        break;
                    case ActionType.NextProfile:
                        if (OnNextProfile != null)
                            OnNextProfile();
                        break;
                }

                if (OnActionExecuted != null)
                    OnActionExecuted(action.ToSummaryString());
            }
            catch { }
        }

        private void ReleaseHeldModifiers(List<INPUT> inputs, bool shift, bool ctrl, bool alt)
        {
            if (shift)
            {
                inputs.Add(KeyInput((ushort)Keys.LShiftKey, true));
                inputs.Add(KeyInput((ushort)Keys.RShiftKey, true));
            }
            if (ctrl)
            {
                inputs.Add(KeyInput((ushort)Keys.LControlKey, true));
                inputs.Add(KeyInput((ushort)Keys.RControlKey, true));
            }
            if (alt)
            {
                inputs.Add(KeyInput((ushort)Keys.LMenu, true));
                inputs.Add(KeyInput((ushort)Keys.RMenu, true));
            }
        }

        private void SendSingleVk(ushort vk)
        {
            var inputs = new[]
            {
                KeyInput(vk, false),
                KeyInput(vk, true)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private void SendWheel(int delta, string modifier, bool releaseShift, bool releaseCtrl, bool releaseAlt)
        {
            var inputs = new List<INPUT>();
            ReleaseHeldModifiers(inputs, releaseShift, releaseCtrl, releaseAlt);

            bool useCtrl = string.Equals(modifier, "Ctrl", StringComparison.OrdinalIgnoreCase);
            bool useShift = string.Equals(modifier, "Shift", StringComparison.OrdinalIgnoreCase);
            bool useAlt = string.Equals(modifier, "Alt", StringComparison.OrdinalIgnoreCase);

            if (useCtrl) inputs.Add(KeyInput((ushort)Keys.LControlKey, false));
            if (useShift) inputs.Add(KeyInput((ushort)Keys.LShiftKey, false));
            if (useAlt) inputs.Add(KeyInput((ushort)Keys.LMenu, false));

            inputs.Add(WheelInput(delta));

            if (useAlt) inputs.Add(KeyInput((ushort)Keys.LMenu, true));
            if (useShift) inputs.Add(KeyInput((ushort)Keys.LShiftKey, true));
            if (useCtrl) inputs.Add(KeyInput((ushort)Keys.LControlKey, true));

            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        private void SendKeyCombo(string combo, bool releaseShift, bool releaseCtrl, bool releaseAlt)
        {
            if (string.IsNullOrWhiteSpace(combo)) return;

            var parts = combo.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            var mods = new List<ushort>();
            var keys = new List<ushort>();

            foreach (var raw in parts)
            {
                string tok = raw.Trim();
                if (tok.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || tok.Equals("Control", StringComparison.OrdinalIgnoreCase))
                    mods.Add((ushort)Keys.LControlKey);
                else if (tok.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                    mods.Add((ushort)Keys.LShiftKey);
                else if (tok.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                    mods.Add((ushort)Keys.LMenu);
                else if (tok.Equals("Win", StringComparison.OrdinalIgnoreCase) || tok.Equals("LWin", StringComparison.OrdinalIgnoreCase))
                    mods.Add((ushort)Keys.LWin);
                else
                {
                    ushort vk = ParseKeyToken(tok);
                    if (vk != 0) keys.Add(vk);
                }
            }

            if (mods.Count == 0 && keys.Count == 0) return;

            var inputs = new List<INPUT>();
            ReleaseHeldModifiers(inputs, releaseShift, releaseCtrl, releaseAlt);

            foreach (var m in mods) inputs.Add(KeyInput(m, false));
            foreach (var k in keys) inputs.Add(KeyInput(k, false));
            for (int i = keys.Count - 1; i >= 0; i--) inputs.Add(KeyInput(keys[i], true));
            for (int i = mods.Count - 1; i >= 0; i--) inputs.Add(KeyInput(mods[i], true));

            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        private static ushort ParseKeyToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return 0;
            switch (token.Trim().ToLowerInvariant())
            {
                case "esc":
                case "escape": return (ushort)Keys.Escape;
                case "enter":
                case "return": return (ushort)Keys.Return;
                case "space": return (ushort)Keys.Space;
                case "tab": return (ushort)Keys.Tab;
                case "backspace":
                case "back": return (ushort)Keys.Back;
                case "del":
                case "delete": return (ushort)Keys.Delete;
                case "ins":
                case "insert": return (ushort)Keys.Insert;
                case "home": return (ushort)Keys.Home;
                case "end": return (ushort)Keys.End;
                case "pgup":
                case "pageup": return (ushort)Keys.PageUp;
                case "pgdn":
                case "pagedown": return (ushort)Keys.PageDown;
                case "left": return (ushort)Keys.Left;
                case "right": return (ushort)Keys.Right;
                case "up": return (ushort)Keys.Up;
                case "down": return (ushort)Keys.Down;
                case "printscreen":
                case "prtsc": return (ushort)Keys.PrintScreen;
                case "minus":
                case "-": return (ushort)Keys.OemMinus;
                case "plus":
                case "=": return (ushort)Keys.Oemplus;
                case "[": return (ushort)Keys.OemOpenBrackets;
                case "]": return (ushort)Keys.OemCloseBrackets;
                case ",": return (ushort)Keys.Oemcomma;
                case ".": return (ushort)Keys.OemPeriod;
                case "/": return (ushort)Keys.OemQuestion;
            }

            if (token.Length == 1)
            {
                char c = char.ToUpperInvariant(token[0]);
                if (c >= 'A' && c <= 'Z') return (ushort)c;
                if (c >= '0' && c <= '9') return (ushort)c;
            }

            Keys parsed;
            if (Enum.TryParse(token, true, out parsed))
                return (ushort)parsed;

            return 0;
        }

        private static INPUT KeyInput(ushort vk, bool keyUp)
        {
            uint flags = keyUp ? KEYEVENTF_KEYUP : 0;
            if (IsExtendedKey(vk)) flags |= KEYEVENTF_EXTENDEDKEY;
            return new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = vk,
                        wScan = 0,
                        dwFlags = flags,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }

        private static bool IsExtendedKey(ushort vk)
        {
            return vk == (ushort)Keys.Left || vk == (ushort)Keys.Right ||
                   vk == (ushort)Keys.Up || vk == (ushort)Keys.Down ||
                   vk == (ushort)Keys.Insert || vk == (ushort)Keys.Delete ||
                   vk == (ushort)Keys.Home || vk == (ushort)Keys.End ||
                   vk == (ushort)Keys.PageUp || vk == (ushort)Keys.PageDown ||
                   vk == (ushort)Keys.LWin || vk == (ushort)Keys.RWin ||
                   vk == (ushort)Keys.MediaNextTrack || vk == (ushort)Keys.MediaPreviousTrack ||
                   vk == (ushort)Keys.MediaPlayPause || vk == (ushort)Keys.MediaStop ||
                   vk == (ushort)Keys.VolumeUp || vk == (ushort)Keys.VolumeDown || vk == (ushort)Keys.VolumeMute;
        }

        private static INPUT WheelInput(int delta)
        {
            return new INPUT
            {
                type = INPUT_MOUSE,
                U = new InputUnion
                {
                    mi = new MOUSEINPUT
                    {
                        dx = 0,
                        dy = 0,
                        mouseData = unchecked((uint)delta),
                        dwFlags = MOUSEEVENTF_WHEEL,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }

        #region Win32 Interop

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public int type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        #endregion
    }
}
