using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace DialPadStudio
{
    public enum ActionType
    {
        None = 0,
        KeyCombo = 1,
        MasterVolumeUp = 2,
        MasterVolumeDown = 3,
        MasterVolumeMute = 4,
        AppVolumeUp = 5,
        AppVolumeDown = 6,
        AppVolumeMute = 7,
        MouseWheelUp = 8,
        MouseWheelDown = 9,
        MediaPlayPause = 10,
        MediaNext = 11,
        MediaPrev = 12,
        LaunchApp = 13,
        SwitchProfile = 14,
        NextProfile = 15
    }

    public class TriggerSpec
    {
        public int VirtualKey { get; set; }
        public bool Ctrl { get; set; }
        public bool Shift { get; set; }
        public bool Alt { get; set; }

        public TriggerSpec() { }

        public TriggerSpec(Keys key, bool ctrl = false, bool shift = false, bool alt = false)
        {
            VirtualKey = (int)key;
            Ctrl = ctrl;
            Shift = shift;
            Alt = alt;
        }

        public bool Matches(int vk, bool ctrl, bool shift, bool alt)
        {
            if (VirtualKey <= 0) return false;
            return VirtualKey == vk && Ctrl == ctrl && Shift == shift && Alt == alt;
        }

        public string ToDisplayString()
        {
            if (VirtualKey <= 0) return "Unassigned";
            var parts = new List<string>();
            if (Ctrl) parts.Add("Ctrl");
            if (Shift) parts.Add("Shift");
            if (Alt) parts.Add("Alt");
            parts.Add(((Keys)VirtualKey).ToString());
            return string.Join("+", parts.ToArray());
        }

        public TriggerSpec Clone()
        {
            return new TriggerSpec
            {
                VirtualKey = VirtualKey,
                Ctrl = Ctrl,
                Shift = Shift,
                Alt = Alt
            };
        }
    }

    public class ActionSpec
    {
        public ActionType Type { get; set; }
        /// <summary>
        /// For KeyCombo: e.g. "Ctrl+Tab", "Ctrl+Z", "F5".
        /// For AppVolume*: process name without .exe (e.g. "Discord", "Spotify") or "*Active*" for foreground app.
        /// For LaunchApp: file path or URL.
        /// For SwitchProfile: profile name.
        /// </summary>
        public string Target { get; set; }
        /// <summary>
        /// Optional numeric parameter (e.g. volume step % or scroll notches). Default 0 uses sensible default.
        /// </summary>
        public int StepValue { get; set; }
        public string Arguments { get; set; }

        public ActionSpec()
        {
            Type = ActionType.None;
            Target = "";
            StepValue = 0;
            Arguments = "";
        }

        public ActionSpec Clone()
        {
            return new ActionSpec
            {
                Type = Type,
                Target = Target ?? "",
                StepValue = StepValue,
                Arguments = Arguments ?? ""
            };
        }

        public string ToSummaryString()
        {
            switch (Type)
            {
                case ActionType.None: return "—";
                case ActionType.KeyCombo: return string.IsNullOrWhiteSpace(Target) ? "Key Combo" : Target;
                case ActionType.MasterVolumeUp: return "Master Vol +" + (StepValue > 0 ? StepValue + "%" : "2%");
                case ActionType.MasterVolumeDown: return "Master Vol -" + (StepValue > 0 ? StepValue + "%" : "2%");
                case ActionType.MasterVolumeMute: return "Master Mute";
                case ActionType.AppVolumeUp: return (string.IsNullOrWhiteSpace(Target) ? "Active App" : Target) + " Vol +";
                case ActionType.AppVolumeDown: return (string.IsNullOrWhiteSpace(Target) ? "Active App" : Target) + " Vol -";
                case ActionType.AppVolumeMute: return (string.IsNullOrWhiteSpace(Target) ? "Active App" : Target) + " Mute";
                case ActionType.MouseWheelUp: return string.IsNullOrWhiteSpace(Target) ? "Wheel Up" : Target + "+Wheel Up";
                case ActionType.MouseWheelDown: return string.IsNullOrWhiteSpace(Target) ? "Wheel Down" : Target + "+Wheel Down";
                case ActionType.MediaPlayPause: return "Play / Pause";
                case ActionType.MediaNext: return "Next Track";
                case ActionType.MediaPrev: return "Prev Track";
                case ActionType.LaunchApp: return "Run: " + System.IO.Path.GetFileName(Target ?? "");
                case ActionType.SwitchProfile: return "Profile: " + (Target ?? "");
                case ActionType.NextProfile: return "Next Profile";
                default: return Type.ToString();
            }
        }
    }

    public class SlotBinding
    {
        public TriggerSpec Trigger { get; set; }
        public ActionSpec Action { get; set; }

        public SlotBinding()
        {
            Trigger = new TriggerSpec();
            Action = new ActionSpec();
        }

        public SlotBinding Clone()
        {
            return new SlotBinding
            {
                Trigger = Trigger != null ? Trigger.Clone() : new TriggerSpec(),
                Action = Action != null ? Action.Clone() : new ActionSpec()
            };
        }
    }

    public class KeyControl
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public SlotBinding Binding { get; set; }

        public KeyControl()
        {
            Binding = new SlotBinding();
        }

        public KeyControl Clone()
        {
            return new KeyControl
            {
                Id = Id,
                Label = Label,
                Binding = Binding != null ? Binding.Clone() : new SlotBinding()
            };
        }
    }

    public class DialControl
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public SlotBinding TurnLeft { get; set; }
        public SlotBinding Press { get; set; }
        public SlotBinding TurnRight { get; set; }

        public DialControl()
        {
            TurnLeft = new SlotBinding();
            Press = new SlotBinding();
            TurnRight = new SlotBinding();
        }

        public DialControl Clone()
        {
            return new DialControl
            {
                Id = Id,
                Label = Label,
                TurnLeft = TurnLeft != null ? TurnLeft.Clone() : new SlotBinding(),
                Press = Press != null ? Press.Clone() : new SlotBinding(),
                TurnRight = TurnRight != null ? TurnRight.Clone() : new SlotBinding()
            };
        }
    }

    public class PadProfile
    {
        public string Name { get; set; }
        /// <summary>
        /// Comma-separated process names (without .exe) for auto-switching, e.g. "chrome, msedge"
        /// </summary>
        public string MatchProcesses { get; set; }
        public List<KeyControl> Keys { get; set; }
        public List<DialControl> Dials { get; set; }

        public PadProfile()
        {
            Name = "Default";
            MatchProcesses = "";
            Keys = new List<KeyControl>();
            Dials = new List<DialControl>();
        }

        public PadProfile Clone(string newName)
        {
            var copy = new PadProfile
            {
                Name = newName,
                MatchProcesses = MatchProcesses ?? "",
                Keys = new List<KeyControl>(),
                Dials = new List<DialControl>()
            };
            foreach (var k in Keys) copy.Keys.Add(k.Clone());
            foreach (var d in Dials) copy.Dials.Add(d.Clone());
            return copy;
        }
    }

    public class AppConfig
    {
        public bool Enabled { get; set; }
        public bool AutoSwitchProfiles { get; set; }
        public string ActiveProfileName { get; set; }
        public List<PadProfile> Profiles { get; set; }

        public AppConfig()
        {
            Enabled = true;
            AutoSwitchProfiles = true;
            ActiveProfileName = "Default";
            Profiles = new List<PadProfile>();
        }
    }
}
