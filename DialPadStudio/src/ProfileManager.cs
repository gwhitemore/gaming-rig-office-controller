using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DialPadStudio
{
    public class ProfileManager
    {
        private readonly string _configPath;
        private readonly JavaScriptSerializer _json;

        public AppConfig Config { get; private set; }

        public ProfileManager(string baseDir)
        {
            _configPath = Path.Combine(baseDir, "profiles.json");
            _json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            Load();
        }

        public void Load()
        {
            if (File.Exists(_configPath))
            {
                try
                {
                    string raw = File.ReadAllText(_configPath);
                    var loaded = _json.Deserialize<AppConfig>(raw);
                    if (loaded != null && loaded.Profiles != null && loaded.Profiles.Count > 0)
                    {
                        Config = loaded;
                        EnsureProfileIntegrity();
                        return;
                    }
                }
                catch { }
            }

            Config = CreateDefaultConfig();
            Save();
        }

        public void Save()
        {
            try
            {
                string raw = _json.Serialize(Config);
                File.WriteAllText(_configPath, FormatJson(raw));
            }
            catch { }
        }

        public PadProfile GetActiveProfile()
        {
            if (Config.Profiles == null || Config.Profiles.Count == 0)
            {
                Config = CreateDefaultConfig();
            }
            foreach (var p in Config.Profiles)
            {
                if (string.Equals(p.Name, Config.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            Config.ActiveProfileName = Config.Profiles[0].Name;
            return Config.Profiles[0];
        }

        public bool SetActiveProfile(string name)
        {
            foreach (var p in Config.Profiles)
            {
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.Equals(Config.ActiveProfileName, p.Name, StringComparison.Ordinal))
                    {
                        Config.ActiveProfileName = p.Name;
                        return true;
                    }
                    return false;
                }
            }
            return false;
        }

        public string CycleNextProfile()
        {
            if (Config.Profiles.Count == 0) return "Default";
            int idx = 0;
            for (int i = 0; i < Config.Profiles.Count; i++)
            {
                if (string.Equals(Config.Profiles[i].Name, Config.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
                {
                    idx = (i + 1) % Config.Profiles.Count;
                    break;
                }
            }
            Config.ActiveProfileName = Config.Profiles[idx].Name;
            return Config.ActiveProfileName;
        }

        public PadProfile FindMatchingProfileForProcess(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return null;
            foreach (var p in Config.Profiles)
            {
                if (string.IsNullOrWhiteSpace(p.MatchProcesses)) continue;
                var tokens = p.MatchProcesses.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var t in tokens)
                {
                    string clean = t.Trim();
                    if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        clean = clean.Substring(0, clean.Length - 4);
                    if (string.Equals(clean, processName, StringComparison.OrdinalIgnoreCase))
                        return p;
                }
            }
            return null;
        }

        public ActionSpec ResolveTrigger(TriggerSpec probe)
        {
            var profile = GetActiveProfile();
            foreach (var k in profile.Keys)
            {
                if (k.Binding != null && k.Binding.Trigger != null &&
                    k.Binding.Trigger.Matches(probe.VirtualKey, probe.Ctrl, probe.Shift, probe.Alt))
                {
                    return k.Binding.Action;
                }
            }
            foreach (var d in profile.Dials)
            {
                if (d.TurnLeft != null && d.TurnLeft.Trigger != null &&
                    d.TurnLeft.Trigger.Matches(probe.VirtualKey, probe.Ctrl, probe.Shift, probe.Alt))
                    return d.TurnLeft.Action;
                if (d.Press != null && d.Press.Trigger != null &&
                    d.Press.Trigger.Matches(probe.VirtualKey, probe.Ctrl, probe.Shift, probe.Alt))
                    return d.Press.Action;
                if (d.TurnRight != null && d.TurnRight.Trigger != null &&
                    d.TurnRight.Trigger.Matches(probe.VirtualKey, probe.Ctrl, probe.Shift, probe.Alt))
                    return d.TurnRight.Action;
            }
            return null;
        }

        private void EnsureProfileIntegrity()
        {
            foreach (var p in Config.Profiles)
            {
                if (p.Keys == null) p.Keys = new List<KeyControl>();
                if (p.Dials == null) p.Dials = new List<DialControl>();
                while (p.Keys.Count < 12)
                {
                    int n = p.Keys.Count + 1;
                    p.Keys.Add(new KeyControl
                    {
                        Id = "K" + n,
                        Label = "Key " + n,
                        Binding = new SlotBinding { Trigger = new TriggerSpec((Keys)((int)Keys.F13 + (n - 1))) }
                    });
                }
                while (p.Dials.Count < 4)
                {
                    int n = p.Dials.Count + 1;
                    p.Dials.Add(new DialControl { Id = "D" + n, Label = "Dial " + n });
                }
            }
        }

        private static AppConfig CreateDefaultConfig()
        {
            var def = new PadProfile
            {
                Name = "Default",
                MatchProcesses = "",
                Keys = new List<KeyControl>(),
                Dials = new List<DialControl>()
            };

            string[] defaultKeyLabels =
            {
                "Play / Pause", "Prev Track", "Next Track",
                "Mute Active", "Snip Screen", "Task View",
                "Copy", "Paste", "Undo",
                "Discord Mute", "App Switch", "Next Profile"
            };
            ActionSpec[] defaultKeyActions =
            {
                new ActionSpec { Type = ActionType.MediaPlayPause },
                new ActionSpec { Type = ActionType.MediaPrev },
                new ActionSpec { Type = ActionType.MediaNext },
                new ActionSpec { Type = ActionType.AppVolumeMute, Target = "*Active*" },
                new ActionSpec { Type = ActionType.KeyCombo, Target = "Win+Shift+S" },
                new ActionSpec { Type = ActionType.KeyCombo, Target = "Win+Tab" },
                new ActionSpec { Type = ActionType.KeyCombo, Target = "Ctrl+C" },
                new ActionSpec { Type = ActionType.KeyCombo, Target = "Ctrl+V" },
                new ActionSpec { Type = ActionType.KeyCombo, Target = "Ctrl+Z" },
                new ActionSpec { Type = ActionType.AppVolumeMute, Target = "Discord" },
                new ActionSpec { Type = ActionType.KeyCombo, Target = "Alt+Tab" },
                new ActionSpec { Type = ActionType.NextProfile }
            };

            for (int i = 0; i < 12; i++)
            {
                def.Keys.Add(new KeyControl
                {
                    Id = "K" + (i + 1),
                    Label = defaultKeyLabels[i],
                    Binding = new SlotBinding
                    {
                        Trigger = new TriggerSpec((Keys)((int)Keys.F13 + i)),
                        Action = defaultKeyActions[i]
                    }
                });
            }

            // Dial 1 (Large): Native Volume by default (ActionType.None passes through to Windows)
            def.Dials.Add(new DialControl
            {
                Id = "D1",
                Label = "Main Volume (Large)",
                TurnLeft = new SlotBinding { Trigger = new TriggerSpec(Keys.VolumeDown), Action = new ActionSpec { Type = ActionType.None } },
                Press = new SlotBinding { Trigger = new TriggerSpec(Keys.VolumeMute), Action = new ActionSpec { Type = ActionType.None } },
                TurnRight = new SlotBinding { Trigger = new TriggerSpec(Keys.VolumeUp), Action = new ActionSpec { Type = ActionType.None } }
            });

            // Dial 2 (Medium): Active App Volume
            def.Dials.Add(new DialControl
            {
                Id = "D2",
                Label = "Active App Vol (Med)",
                TurnLeft = new SlotBinding { Trigger = new TriggerSpec(Keys.F16, shift: true), Action = new ActionSpec { Type = ActionType.AppVolumeDown, Target = "*Active*", StepValue = 5 } },
                Press = new SlotBinding { Trigger = new TriggerSpec(Keys.F17, shift: true), Action = new ActionSpec { Type = ActionType.AppVolumeMute, Target = "*Active*" } },
                TurnRight = new SlotBinding { Trigger = new TriggerSpec(Keys.F18, shift: true), Action = new ActionSpec { Type = ActionType.AppVolumeUp, Target = "*Active*", StepValue = 5 } }
            });

            // Dial 3 (Small Top): Browser / Tab Scrubbing
            def.Dials.Add(new DialControl
            {
                Id = "D3",
                Label = "Tab Scrub (Top)",
                TurnLeft = new SlotBinding { Trigger = new TriggerSpec(Keys.F19, shift: true), Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "Ctrl+Shift+Tab" } },
                Press = new SlotBinding { Trigger = new TriggerSpec(Keys.F20, shift: true), Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "Ctrl+W" } },
                TurnRight = new SlotBinding { Trigger = new TriggerSpec(Keys.F21, shift: true), Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "Ctrl+Tab" } }
            });

            // Dial 4 (Small Bottom): Zoom / Undo
            def.Dials.Add(new DialControl
            {
                Id = "D4",
                Label = "Zoom / H-Scroll",
                TurnLeft = new SlotBinding { Trigger = new TriggerSpec(Keys.F22, shift: true), Action = new ActionSpec { Type = ActionType.MouseWheelDown, Target = "Ctrl", StepValue = 1 } },
                Press = new SlotBinding { Trigger = new TriggerSpec(Keys.F23, shift: true), Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "Ctrl+0" } },
                TurnRight = new SlotBinding { Trigger = new TriggerSpec(Keys.F24, shift: true), Action = new ActionSpec { Type = ActionType.MouseWheelUp, Target = "Ctrl", StepValue = 1 } }
            });

            // Second sample profile: Sim Racing
            var sim = def.Clone("Sim Racing");
            sim.MatchProcesses = "iRacingSim64DX11, AC2-Win64-Shipping, rFactor2, AMS2AVX, F1_24";
            sim.Dials[1].Label = "Discord Vol (Med)";
            sim.Dials[1].TurnLeft.Action = new ActionSpec { Type = ActionType.AppVolumeDown, Target = "Discord", StepValue = 5 };
            sim.Dials[1].Press.Action = new ActionSpec { Type = ActionType.AppVolumeMute, Target = "Discord" };
            sim.Dials[1].TurnRight.Action = new ActionSpec { Type = ActionType.AppVolumeUp, Target = "Discord", StepValue = 5 };

            sim.Dials[2].Label = "Brake Bias (Top)";
            sim.Dials[2].TurnLeft.Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "OemMinus" };
            sim.Dials[2].Press.Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "Space" };
            sim.Dials[2].TurnRight.Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "Oemplus" };

            sim.Dials[3].Label = "Traction Ctrl (Bot)";
            sim.Dials[3].TurnLeft.Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "[" };
            sim.Dials[3].Press.Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "P" };
            sim.Dials[3].TurnRight.Action = new ActionSpec { Type = ActionType.KeyCombo, Target = "]" };

            return new AppConfig
            {
                Enabled = true,
                AutoSwitchProfiles = true,
                ActiveProfileName = "Default",
                Profiles = new List<PadProfile> { def, sim }
            };
        }

        private static string FormatJson(string json)
        {
            var sb = new System.Text.StringBuilder();
            bool inQuotes = false;
            int indent = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\'))
                    inQuotes = !inQuotes;

                if (inQuotes)
                {
                    sb.Append(ch);
                    continue;
                }

                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    indent++;
                    sb.Append(' ', indent * 2);
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.AppendLine();
                    indent = Math.Max(0, indent - 1);
                    sb.Append(' ', indent * 2);
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    sb.Append(' ', indent * 2);
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
