using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DialPadStudio
{
    public class MainForm : Form
    {
        private readonly ProfileManager _profiles;
        private readonly InputEngine _engine;

        private ComboBox _cmbProfile;
        private TextBox _txtMatchProcesses;
        private CheckBox _chkAutoSwitch;
        private Button _btnToggleActive;
        private Label _lblStatus;

        private PadCanvas _canvas;
        private Panel _inspectorPanel;
        private TextBox _txtControlLabel;
        private FlowLayoutPanel _bindingsContainer;

        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private Timer _autoSwitchTimer;

        private bool _isSelectedDial;
        private int _selectedIndex; // 0..11 for keys, 0..3 for dials
        private bool _suppressUiEvents;
        private bool _forceExit;

        private Action<TriggerSpec> _activeLearnSetter;
        private Button _activeLearnButton;

        // Dark theme palette
        private static readonly Color BgWindow = Color.FromArgb(20, 22, 28);
        private static readonly Color BgPanel = Color.FromArgb(28, 31, 40);
        private static readonly Color BgCard = Color.FromArgb(38, 42, 54);
        private static readonly Color BorderSubtle = Color.FromArgb(62, 68, 86);
        private static readonly Color AccentBlue = Color.FromArgb(72, 148, 255);
        private static readonly Color AccentGreen = Color.FromArgb(56, 196, 126);
        private static readonly Color AccentAmber = Color.FromArgb(245, 166, 35);
        private static readonly Color TextPrimary = Color.FromArgb(238, 241, 248);
        private static readonly Color TextMuted = Color.FromArgb(148, 156, 176);

        public MainForm(ProfileManager profiles, InputEngine engine)
        {
            _profiles = profiles;
            _engine = engine;

            Text = "DialPad Studio — 12-Key + 4-Dial Config";
            Size = new Size(1060, 740);
            MinimumSize = new Size(940, 660);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f);

            BuildUi();
            BuildTray();
            WireEngine();

            SelectKey(0);
            RefreshProfileDropdown();
            LoadActiveProfileToUi();

            _autoSwitchTimer = new Timer { Interval = 500 };
            _autoSwitchTimer.Tick += AutoSwitchTimer_Tick;
            _autoSwitchTimer.Start();
        }

        private void BuildUi()
        {
            // Top toolbar
            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = BgPanel,
                Padding = new Padding(12, 10, 12, 10)
            };
            topBar.Paint += (s, e) =>
            {
                using (var p = new Pen(BorderSubtle))
                    e.Graphics.DrawLine(p, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };

            var lblProf = new Label
            {
                Text = "Profile:",
                AutoSize = true,
                ForeColor = TextMuted,
                Location = new Point(12, 18)
            };
            _cmbProfile = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(66, 14),
                Width = 155,
                BackColor = BgCard,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat
            };
            _cmbProfile.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressUiEvents || _cmbProfile.SelectedItem == null) return;
                if (_profiles.SetActiveProfile(_cmbProfile.SelectedItem.ToString()))
                {
                    _profiles.Save();
                    LoadActiveProfileToUi();
                    UpdateTrayMenu();
                }
            };

            var btnNew = MakeToolbarButton("+", new Point(228, 14), 32);
            btnNew.Click += (s, e) => CreateNewProfile(false);
            var btnClone = MakeToolbarButton("Clone", new Point(264, 14), 56);
            btnClone.Click += (s, e) => CreateNewProfile(true);
            var btnDel = MakeToolbarButton("Del", new Point(324, 14), 44);
            btnDel.Click += (s, e) => DeleteCurrentProfile();

            var lblMatch = new Label
            {
                Text = "Auto-Match (.exe):",
                AutoSize = true,
                ForeColor = TextMuted,
                Location = new Point(382, 18)
            };
            _txtMatchProcesses = new TextBox
            {
                Location = new Point(496, 15),
                Width = 175,
                BackColor = BgCard,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            _txtMatchProcesses.TextChanged += (s, e) =>
            {
                if (_suppressUiEvents) return;
                _profiles.GetActiveProfile().MatchProcesses = _txtMatchProcesses.Text;
                _profiles.Save();
            };

            _chkAutoSwitch = new CheckBox
            {
                Text = "Auto-Switch",
                AutoSize = true,
                Location = new Point(682, 17),
                ForeColor = TextPrimary,
                Checked = _profiles.Config.AutoSwitchProfiles
            };
            _chkAutoSwitch.CheckedChanged += (s, e) =>
            {
                if (_suppressUiEvents) return;
                _profiles.Config.AutoSwitchProfiles = _chkAutoSwitch.Checked;
                _profiles.Save();
            };

            var btnGuide = MakeToolbarButton("Setup Guide", new Point(786, 14), 94);
            btnGuide.Click += (s, e) => ShowSetupGuide();

            _btnToggleActive = new Button
            {
                Location = new Point(888, 13),
                Size = new Size(136, 30),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnToggleActive.FlatAppearance.BorderSize = 0;
            _btnToggleActive.Click += (s, e) =>
            {
                _profiles.Config.Enabled = !_profiles.Config.Enabled;
                _engine.IsEnabled = _profiles.Config.Enabled;
                _profiles.Save();
                UpdateActiveButtonStyle();
            };
            UpdateActiveButtonStyle();

            topBar.Controls.AddRange(new Control[]
            {
                lblProf, _cmbProfile, btnNew, btnClone, btnDel,
                lblMatch, _txtMatchProcesses, _chkAutoSwitch, btnGuide, _btnToggleActive
            });

            // Status bar
            var statusBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 28,
                BackColor = BgPanel,
                Padding = new Padding(12, 5, 12, 4)
            };
            _lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = TextMuted,
                Text = "Ready — Click any key or dial on the left to configure it."
            };
            statusBar.Controls.Add(_lblStatus);

            // Right inspector
            _inspectorPanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = 400,
                BackColor = BgPanel,
                Padding = new Padding(14)
            };
            _inspectorPanel.Paint += (s, e) =>
            {
                using (var p = new Pen(BorderSubtle))
                    e.Graphics.DrawLine(p, 0, 0, 0, _inspectorPanel.Height);
            };

            var lblHeader = new Label
            {
                Text = "CONTROL INSPECTOR",
                Dock = DockStyle.Top,
                Height = 24,
                ForeColor = AccentBlue,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            var labelRow = new Panel { Dock = DockStyle.Top, Height = 54 };
            var lblNamePrompt = new Label
            {
                Text = "Display Label:",
                Location = new Point(0, 4),
                AutoSize = true,
                ForeColor = TextMuted
            };
            _txtControlLabel = new TextBox
            {
                Location = new Point(0, 24),
                Width = 370,
                BackColor = BgCard,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f)
            };
            _txtControlLabel.TextChanged += (s, e) =>
            {
                if (_suppressUiEvents) return;
                var prof = _profiles.GetActiveProfile();
                if (_isSelectedDial)
                    prof.Dials[_selectedIndex].Label = _txtControlLabel.Text;
                else
                    prof.Keys[_selectedIndex].Label = _txtControlLabel.Text;
                _profiles.Save();
                _canvas.Invalidate();
            };
            labelRow.Controls.AddRange(new Control[] { lblNamePrompt, _txtControlLabel });

            _bindingsContainer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(0, 8, 0, 0)
            };

            _inspectorPanel.Controls.Add(_bindingsContainer);
            _inspectorPanel.Controls.Add(labelRow);
            _inspectorPanel.Controls.Add(lblHeader);

            // Left pad canvas
            _canvas = new PadCanvas
            {
                Dock = DockStyle.Fill,
                BackColor = BgWindow
            };
            _canvas.KeySelected += idx => SelectKey(idx);
            _canvas.DialSelected += idx => SelectDial(idx);

            Controls.Add(_canvas);
            Controls.Add(_inspectorPanel);
            Controls.Add(statusBar);
            Controls.Add(topBar);
        }

        private Button MakeToolbarButton(string text, Point loc, int width)
        {
            var b = new Button
            {
                Text = text,
                Location = loc,
                Size = new Size(width, 28),
                BackColor = BgCard,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = BorderSubtle;
            return b;
        }

        private void UpdateActiveButtonStyle()
        {
            if (_engine.IsEnabled)
            {
                _btnToggleActive.Text = "● ACTIVE";
                _btnToggleActive.BackColor = Color.FromArgb(26, 92, 60);
                _btnToggleActive.ForeColor = Color.FromArgb(140, 255, 195);
            }
            else
            {
                _btnToggleActive.Text = "⏸ PAUSED";
                _btnToggleActive.BackColor = Color.FromArgb(95, 58, 28);
                _btnToggleActive.ForeColor = Color.FromArgb(255, 210, 140);
            }
        }

        private void BuildTray()
        {
            _trayMenu = new ContextMenuStrip();
            _trayIcon = new NotifyIcon
            {
                Text = "DialPad Studio",
                Icon = SystemIcons.Application,
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
            UpdateTrayMenu();
        }

        private void UpdateTrayMenu()
        {
            _trayMenu.Items.Clear();
            _trayMenu.Items.Add("Open DialPad Studio", null, (s, e) => RestoreFromTray());
            _trayMenu.Items.Add(new ToolStripSeparator());

            foreach (var p in _profiles.Config.Profiles)
            {
                string name = p.Name;
                var item = new ToolStripMenuItem(name)
                {
                    Checked = string.Equals(name, _profiles.Config.ActiveProfileName, StringComparison.OrdinalIgnoreCase)
                };
                item.Click += (s, e) =>
                {
                    _profiles.SetActiveProfile(name);
                    _profiles.Save();
                    LoadActiveProfileToUi();
                    UpdateTrayMenu();
                };
                _trayMenu.Items.Add(item);
            }

            _trayMenu.Items.Add(new ToolStripSeparator());
            var pauseItem = new ToolStripMenuItem(_engine.IsEnabled ? "Pause Mapping" : "Resume Mapping");
            pauseItem.Click += (s, e) =>
            {
                _profiles.Config.Enabled = !_profiles.Config.Enabled;
                _engine.IsEnabled = _profiles.Config.Enabled;
                _profiles.Save();
                UpdateActiveButtonStyle();
                UpdateTrayMenu();
            };
            _trayMenu.Items.Add(pauseItem);

            _trayMenu.Items.Add("Exit", null, (s, e) =>
            {
                _forceExit = true;
                _trayIcon.Visible = false;
                Close();
            });
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_forceExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                _trayIcon.ShowBalloonTip(1500, "DialPad Studio", "Still running in the system tray.", ToolTipIcon.Info);
                return;
            }
            if (_autoSwitchTimer != null) _autoSwitchTimer.Stop();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            base.OnFormClosing(e);
        }

        private void WireEngine()
        {
            _engine.ResolveTrigger = trigger => _profiles.ResolveTrigger(trigger);
            _engine.OnActionExecuted = summary =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    _lblStatus.Text = string.Format("[{0}] Executed: {1}", _profiles.Config.ActiveProfileName, summary);
                }));
            };
            _engine.OnSwitchProfile = targetName =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    if (_profiles.SetActiveProfile(targetName))
                    {
                        _profiles.Save();
                        LoadActiveProfileToUi();
                        UpdateTrayMenu();
                        _lblStatus.Text = "Switched to profile: " + targetName;
                    }
                }));
            };
            _engine.OnNextProfile = () =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    string next = _profiles.CycleNextProfile();
                    _profiles.Save();
                    LoadActiveProfileToUi();
                    UpdateTrayMenu();
                    _lblStatus.Text = "Switched to profile: " + next;
                }));
            };
            _engine.OnLearnCaptured = captured =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    if (_activeLearnSetter != null)
                    {
                        _activeLearnSetter(captured);
                        _profiles.Save();
                    }
                    if (_activeLearnButton != null)
                    {
                        _activeLearnButton.Text = "Learn";
                        _activeLearnButton.BackColor = BgCard;
                    }
                    _activeLearnSetter = null;
                    _activeLearnButton = null;
                    RebuildInspectorBindings();
                    _canvas.Invalidate();
                    _lblStatus.Text = "Captured trigger: " + captured.ToDisplayString();
                }));
            };
        }

        private void AutoSwitchTimer_Tick(object sender, EventArgs e)
        {
            if (!_profiles.Config.AutoSwitchProfiles || !_engine.IsEnabled || _engine.IsLearning)
                return;

            string fg = CoreAudioHelper.GetForegroundProcessName();
            if (string.IsNullOrWhiteSpace(fg)) return;

            var match = _profiles.FindMatchingProfileForProcess(fg);
            string desired = match != null ? match.Name : "Default";
            if (!string.Equals(desired, _profiles.Config.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
            {
                if (_profiles.SetActiveProfile(desired))
                {
                    LoadActiveProfileToUi();
                    UpdateTrayMenu();
                    _lblStatus.Text = string.Format("Auto-switched to '{0}' (detected {1}.exe)", desired, fg);
                }
            }
        }

        private void RefreshProfileDropdown()
        {
            _suppressUiEvents = true;
            _cmbProfile.Items.Clear();
            foreach (var p in _profiles.Config.Profiles)
                _cmbProfile.Items.Add(p.Name);
            _cmbProfile.SelectedItem = _profiles.GetActiveProfile().Name;
            _suppressUiEvents = false;
        }

        private void LoadActiveProfileToUi()
        {
            _suppressUiEvents = true;
            var prof = _profiles.GetActiveProfile();
            _cmbProfile.SelectedItem = prof.Name;
            _txtMatchProcesses.Text = prof.MatchProcesses ?? "";
            _chkAutoSwitch.Checked = _profiles.Config.AutoSwitchProfiles;
            _canvas.Profile = prof;
            _canvas.Invalidate();
            _suppressUiEvents = false;

            if (_isSelectedDial)
                SelectDial(_selectedIndex);
            else
                SelectKey(_selectedIndex);
        }

        private void SelectKey(int index)
        {
            _isSelectedDial = false;
            _selectedIndex = Math.Max(0, Math.Min(11, index));
            _canvas.SetSelection(false, _selectedIndex);
            _suppressUiEvents = true;
            _txtControlLabel.Text = _profiles.GetActiveProfile().Keys[_selectedIndex].Label ?? "";
            _suppressUiEvents = false;
            RebuildInspectorBindings();
        }

        private void SelectDial(int index)
        {
            _isSelectedDial = true;
            _selectedIndex = Math.Max(0, Math.Min(3, index));
            _canvas.SetSelection(true, _selectedIndex);
            _suppressUiEvents = true;
            _txtControlLabel.Text = _profiles.GetActiveProfile().Dials[_selectedIndex].Label ?? "";
            _suppressUiEvents = false;
            RebuildInspectorBindings();
        }

        private void RebuildInspectorBindings()
        {
            _bindingsContainer.Controls.Clear();
            var prof = _profiles.GetActiveProfile();

            if (!_isSelectedDial)
            {
                var key = prof.Keys[_selectedIndex];
                _bindingsContainer.Controls.Add(CreateSlotCard("Key Press (" + key.Id + ")", key.Binding));
            }
            else
            {
                var dial = prof.Dials[_selectedIndex];
                _bindingsContainer.Controls.Add(CreateSlotCard("Turn Left ↺", dial.TurnLeft));
                _bindingsContainer.Controls.Add(CreateSlotCard("Press / Click ●", dial.Press));
                _bindingsContainer.Controls.Add(CreateSlotCard("Turn Right ↻", dial.TurnRight));
            }
        }

        private Panel CreateSlotCard(string title, SlotBinding slot)
        {
            var card = new Panel
            {
                Width = 368,
                Height = 166,
                BackColor = BgCard,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(10)
            };
            card.Paint += (s, e) =>
            {
                using (var p = new Pen(BorderSubtle))
                    e.Graphics.DrawRectangle(p, 0, 0, card.Width - 1, card.Height - 1);
            };

            var lblTitle = new Label
            {
                Text = title,
                Location = new Point(10, 8),
                AutoSize = true,
                ForeColor = AccentAmber,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            // Trigger row
            var lblTrig = new Label
            {
                Text = "Trigger:",
                Location = new Point(10, 34),
                AutoSize = true,
                ForeColor = TextMuted
            };
            var lblTrigVal = new Label
            {
                Text = slot.Trigger != null ? slot.Trigger.ToDisplayString() : "Unassigned",
                Location = new Point(64, 34),
                Size = new Size(168, 22),
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold)
            };

            var btnLearn = new Button
            {
                Text = "Learn",
                Location = new Point(236, 30),
                Size = new Size(64, 24),
                BackColor = BgPanel,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLearn.FlatAppearance.BorderColor = AccentBlue;
            btnLearn.Click += (s, e) =>
            {
                _engine.IsLearning = true;
                _activeLearnButton = btnLearn;
                btnLearn.Text = "Press...";
                btnLearn.BackColor = Color.FromArgb(40, 80, 150);
                _activeLearnSetter = captured => { slot.Trigger = captured; };
                _lblStatus.Text = "Press or turn the physical key/dial now...";
            };

            var btnClearTrig = new Button
            {
                Text = "Clear",
                Location = new Point(304, 30),
                Size = new Size(52, 24),
                BackColor = BgPanel,
                ForeColor = TextMuted,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnClearTrig.FlatAppearance.BorderColor = BorderSubtle;
            btnClearTrig.Click += (s, e) =>
            {
                slot.Trigger = new TriggerSpec();
                _profiles.Save();
                lblTrigVal.Text = "Unassigned";
                _canvas.Invalidate();
            };

            // Action Type row
            var lblAct = new Label
            {
                Text = "Action:",
                Location = new Point(10, 66),
                AutoSize = true,
                ForeColor = TextMuted
            };
            var cmbAct = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(64, 62),
                Width = 228,
                BackColor = BgPanel,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat
            };
            foreach (ActionType at in Enum.GetValues(typeof(ActionType)))
                cmbAct.Items.Add(at);
            cmbAct.SelectedItem = slot.Action.Type;

            var btnTest = new Button
            {
                Text = "Test",
                Location = new Point(298, 61),
                Size = new Size(58, 25),
                BackColor = Color.FromArgb(36, 76, 56),
                ForeColor = Color.FromArgb(170, 255, 210),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnTest.FlatAppearance.BorderSize = 0;
            btnTest.Click += (s, e) => _engine.ExecuteAction(slot.Action);

            // Target row
            var lblTarget = new Label
            {
                Text = "Target:",
                Location = new Point(10, 98),
                AutoSize = true,
                ForeColor = TextMuted
            };
            var txtTarget = new TextBox
            {
                Text = slot.Action.Target ?? "",
                Location = new Point(64, 95),
                Width = 228,
                BackColor = BgPanel,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            var numStep = new NumericUpDown
            {
                Location = new Point(298, 95),
                Width = 58,
                Minimum = 0,
                Maximum = 50,
                Value = Math.Max(0, Math.Min(50, slot.Action.StepValue)),
                BackColor = BgPanel,
                ForeColor = TextPrimary
            };

            var lblHint = new Label
            {
                Location = new Point(10, 128),
                Size = new Size(346, 30),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.25f)
            };

            Action updateHint = () =>
            {
                var t = (ActionType)cmbAct.SelectedItem;
                switch (t)
                {
                    case ActionType.KeyCombo:
                        lblHint.Text = "Key combo e.g. Ctrl+Tab, Ctrl+Shift+T, Alt+Tab, Win+Shift+S";
                        break;
                    case ActionType.AppVolumeUp:
                    case ActionType.AppVolumeDown:
                    case ActionType.AppVolumeMute:
                        lblHint.Text = "Process name (Discord, Spotify, chrome) or *Active* for focused app. Step = %.";
                        break;
                    case ActionType.MouseWheelUp:
                    case ActionType.MouseWheelDown:
                        lblHint.Text = "Optional modifier: Ctrl (Zoom), Shift (H-Scroll), or blank. Step = notches.";
                        break;
                    case ActionType.LaunchApp:
                        lblHint.Text = "Full path to .exe / .bat / URL.";
                        break;
                    case ActionType.SwitchProfile:
                        lblHint.Text = "Exact profile name to switch to (e.g. Sim Racing).";
                        break;
                    case ActionType.MasterVolumeUp:
                    case ActionType.MasterVolumeDown:
                        lblHint.Text = "Step = volume % per detent (0 = default 2%).";
                        break;
                    default:
                        lblHint.Text = "No target needed (None passes hardware key through to Windows).";
                        break;
                }
            };
            updateHint();

            cmbAct.SelectedIndexChanged += (s, e) =>
            {
                slot.Action.Type = (ActionType)cmbAct.SelectedItem;
                updateHint();
                _profiles.Save();
                _canvas.Invalidate();
            };
            txtTarget.TextChanged += (s, e) =>
            {
                slot.Action.Target = txtTarget.Text;
                _profiles.Save();
                _canvas.Invalidate();
            };
            numStep.ValueChanged += (s, e) =>
            {
                slot.Action.StepValue = (int)numStep.Value;
                _profiles.Save();
                _canvas.Invalidate();
            };

            card.Controls.AddRange(new Control[]
            {
                lblTitle, lblTrig, lblTrigVal, btnLearn, btnClearTrig,
                lblAct, cmbAct, btnTest, lblTarget, txtTarget, numStep, lblHint
            });

            return card;
        }

        private void CreateNewProfile(bool cloneCurrent)
        {
            string input = PromptInput(cloneCurrent ? "Clone Profile" : "New Profile", "Profile name:", cloneCurrent ? _profiles.GetActiveProfile().Name + " Copy" : "New Profile");
            if (string.IsNullOrWhiteSpace(input)) return;
            input = input.Trim();

            foreach (var p in _profiles.Config.Profiles)
            {
                if (string.Equals(p.Name, input, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("A profile with that name already exists.", "DialPad Studio");
                    return;
                }
            }

            PadProfile created = cloneCurrent
                ? _profiles.GetActiveProfile().Clone(input)
                : new PadProfile().Clone(input);

            if (!cloneCurrent)
            {
                // Copy key/dial structure from Default with cleared actions
                created = _profiles.Config.Profiles[0].Clone(input);
                created.MatchProcesses = "";
            }

            _profiles.Config.Profiles.Add(created);
            _profiles.SetActiveProfile(input);
            _profiles.Save();
            RefreshProfileDropdown();
            LoadActiveProfileToUi();
            UpdateTrayMenu();
        }

        private void DeleteCurrentProfile()
        {
            if (_profiles.Config.Profiles.Count <= 1)
            {
                MessageBox.Show("You must keep at least one profile.", "DialPad Studio");
                return;
            }
            var cur = _profiles.GetActiveProfile();
            if (MessageBox.Show("Delete profile '" + cur.Name + "'?", "Confirm", MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;

            _profiles.Config.Profiles.Remove(cur);
            _profiles.Config.ActiveProfileName = _profiles.Config.Profiles[0].Name;
            _profiles.Save();
            RefreshProfileDropdown();
            LoadActiveProfileToUi();
            UpdateTrayMenu();
        }

        private static string PromptInput(string title, string prompt, string defaultVal)
        {
            using (var f = new Form())
            {
                f.Text = title;
                f.Size = new Size(340, 145);
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = BgPanel;
                f.ForeColor = TextPrimary;

                var lbl = new Label { Text = prompt, Location = new Point(12, 12), AutoSize = true };
                var txt = new TextBox { Text = defaultVal, Location = new Point(12, 36), Width = 298, BackColor = BgCard, ForeColor = TextPrimary };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(150, 72), Width = 75, BackColor = AccentBlue, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(235, 72), Width = 75, BackColor = BgCard, ForeColor = TextPrimary, FlatStyle = FlatStyle.Flat };

                f.Controls.AddRange(new Control[] { lbl, txt, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog() == DialogResult.OK ? txt.Text : null;
            }
        }

        private void ShowSetupGuide()
        {
            string guide =
                "ONE-TIME SETUP IN MINI_KEYBOARD.exe:\r\n\r\n" +
                "Program your pad's onboard memory once with unused keys, then close MINI_KEYBOARD.exe for good:\r\n\r\n" +
                "• 12 Keys (K1 – K12):   F13  through  F24\r\n" +
                "• Dial 1 (Large):       Keep native Vol- / Mute / Vol+ (or use Learn)\r\n" +
                "• Dial 2 (Medium):      Shift+F16 (Left) / Shift+F17 (Press) / Shift+F18 (Right)\r\n" +
                "• Dial 3 (Small Top):   Shift+F19 (Left) / Shift+F20 (Press) / Shift+F21 (Right)\r\n" +
                "• Dial 4 (Small Bot):   Shift+F22 (Left) / Shift+F23 (Press) / Shift+F24 (Right)\r\n\r\n" +
                "TIP: If your pad is already flashed with different keys, just click 'Learn' on any slot and press/turn the physical control!";

            MessageBox.Show(this, guide, "One-Time Flash Guide", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    public class PadCanvas : Control
    {
        public PadProfile Profile { get; set; }
        public event Action<int> KeySelected;
        public event Action<int> DialSelected;

        private bool _selectedIsDial;
        private int _selectedIndex;

        private readonly RectangleF[] _keyRects = new RectangleF[12];
        private readonly RectangleF[] _dialRects = new RectangleF[4];

        public PadCanvas()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            Cursor = Cursors.Hand;
        }

        public void SetSelection(bool isDial, int index)
        {
            _selectedIsDial = isDial;
            _selectedIndex = index;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            for (int i = 0; i < 12; i++)
            {
                if (_keyRects[i].Contains(e.Location))
                {
                    if (KeySelected != null) KeySelected(i);
                    return;
                }
            }
            for (int i = 0; i < 4; i++)
            {
                float cx = _dialRects[i].X + _dialRects[i].Width / 2f;
                float cy = _dialRects[i].Y + _dialRects[i].Height / 2f;
                float r = _dialRects[i].Width / 2f;
                float dx = e.X - cx;
                float dy = e.Y - cy;
                if (dx * dx + dy * dy <= r * r)
                {
                    if (DialSelected != null) DialSelected(i);
                    return;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float pad = 22f;
            float chassisW = Math.Min(Width - pad * 2, 540f);
            float chassisH = Math.Min(Height - pad * 2, 620f);
            float cx = (Width - chassisW) / 2f;
            float cy = (Height - chassisH) / 2f;

            var chassis = new RectangleF(cx, cy, chassisW, chassisH);
            using (var path = RoundedRect(chassis, 18f))
            using (var bg = new SolidBrush(Color.FromArgb(26, 29, 37)))
            using (var border = new Pen(Color.FromArgb(62, 68, 86), 2f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            // Top-right 3x4 grid of 12 keys (matching user's diagram)
            float gridLeft = cx + chassisW * 0.30f;
            float gridTop = cy + 26f;
            float gridW = chassisW * 0.65f;
            float gridH = chassisH * 0.50f;
            float gap = 10f;
            float keyW = (gridW - gap * 2) / 3f;
            float keyH = (gridH - gap * 3) / 4f;

            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    int idx = row * 3 + col;
                    var r = new RectangleF(
                        gridLeft + col * (keyW + gap),
                        gridTop + row * (keyH + gap),
                        keyW,
                        keyH
                    );
                    _keyRects[idx] = r;
                    DrawKey(g, r, idx);
                }
            }

            // Bottom 4 dials matching user's diagram:
            // D1: Large bottom-left
            // D2: Medium bottom-middle
            // D3: Small bottom-right top
            // D4: Small bottom-right bottom
            float d1Size = Math.Min(chassisW * 0.31f, chassisH * 0.27f);
            float d2Size = d1Size * 0.72f;
            float d34Size = d1Size * 0.56f;

            _dialRects[0] = new RectangleF(cx + chassisW * 0.07f, cy + chassisH * 0.62f, d1Size, d1Size);
            _dialRects[1] = new RectangleF(cx + chassisW * 0.44f, cy + chassisH * 0.68f, d2Size, d2Size);
            _dialRects[2] = new RectangleF(cx + chassisW * 0.74f, cy + chassisH * 0.56f, d34Size, d34Size);
            _dialRects[3] = new RectangleF(cx + chassisW * 0.74f, cy + chassisH * 0.77f, d34Size, d34Size);

            for (int i = 0; i < 4; i++)
                DrawDial(g, _dialRects[i], i);
        }

        private void DrawKey(Graphics g, RectangleF r, int idx)
        {
            bool selected = !_selectedIsDial && _selectedIndex == idx;
            var key = Profile != null && idx < Profile.Keys.Count ? Profile.Keys[idx] : null;

            Color fill = selected ? Color.FromArgb(46, 62, 92) : Color.FromArgb(38, 42, 54);
            Color stroke = selected ? Color.FromArgb(72, 148, 255) : Color.FromArgb(72, 78, 98);

            using (var path = RoundedRect(r, 9f))
            using (var br = new SolidBrush(fill))
            using (var pen = new Pen(stroke, selected ? 2.2f : 1.2f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            if (key == null) return;

            string trig = (key.Binding != null && key.Binding.Trigger != null) ? key.Binding.Trigger.ToDisplayString() : "";
            string label = string.IsNullOrWhiteSpace(key.Label) ? key.Id : key.Label;
            string act = (key.Binding != null && key.Binding.Action != null) ? key.Binding.Action.ToSummaryString() : "—";

            using (var fSmall = new Font("Consolas", 7.5f))
            using (var fBold = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (var fAct = new Font("Segoe UI", 7.5f))
            using (var brMuted = new SolidBrush(Color.FromArgb(148, 156, 176)))
            using (var brMain = new SolidBrush(Color.FromArgb(238, 241, 248)))
            using (var brAccent = new SolidBrush(Color.FromArgb(115, 185, 255)))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                g.DrawString(trig, fSmall, brMuted, new RectangleF(r.X + 4, r.Y + 4, r.Width - 8, 14));
                g.DrawString(label, fBold, brMain, new RectangleF(r.X + 4, r.Y + r.Height * 0.34f, r.Width - 8, 18), sf);
                g.DrawString(act, fAct, brAccent, new RectangleF(r.X + 4, r.Y + r.Height * 0.64f, r.Width - 8, 16), sf);
            }
        }

        private void DrawDial(Graphics g, RectangleF r, int idx)
        {
            bool selected = _selectedIsDial && _selectedIndex == idx;
            var dial = Profile != null && idx < Profile.Dials.Count ? Profile.Dials[idx] : null;

            Color outerFill = selected ? Color.FromArgb(46, 62, 92) : Color.FromArgb(36, 40, 52);
            Color stroke = selected ? Color.FromArgb(72, 148, 255) : Color.FromArgb(88, 96, 118);

            using (var br = new SolidBrush(outerFill))
            using (var pen = new Pen(stroke, selected ? 2.8f : 1.6f))
            {
                g.FillEllipse(br, r);
                g.DrawEllipse(pen, r);
            }

            var inner = new RectangleF(r.X + r.Width * 0.14f, r.Y + r.Height * 0.14f, r.Width * 0.72f, r.Height * 0.72f);
            using (var brIn = new SolidBrush(Color.FromArgb(24, 27, 35)))
            using (var penIn = new Pen(Color.FromArgb(56, 62, 78), 1f))
            {
                g.FillEllipse(brIn, inner);
                g.DrawEllipse(penIn, inner);
            }

            if (dial == null) return;

            string label = string.IsNullOrWhiteSpace(dial.Label) ? dial.Id : dial.Label;
            using (var fBold = new Font("Segoe UI", idx == 0 ? 8.5f : 7.5f, FontStyle.Bold))
            using (var brMain = new SolidBrush(Color.FromArgb(238, 241, 248)))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                g.DrawString(label, fBold, brMain, inner, sf);
            }
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
