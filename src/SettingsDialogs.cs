using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GamingRigController
{
    public class SettingsDialog : Form
    {
        private AppConfig _cfg;
        private TextBox _txtSimHub;
        private TextBox _txtFanatec;
        private TextBox _txtCrewChief;
        private TextBox _txtMainGame;
        private TextBox _txtF1Game;
        private TextBox _txtMainAudio;
        private TextBox _txtF1Audio;
        private TextBox _txtShakerPattern;
        private TextBox _txtDefaultMic;
        private TextBox _txtWebcamMic;
        private TextBox _txtNanoleafDesk;
        private TextBox _txtNanoleafF1;
        private TextBox _txtOpenRgbPath;
        private ComboBox _cmbSyncSpeed;
        private CheckBox _chkAutoSim;
        private CheckBox _chkAutoNanoleaf;
        private CheckBox _chkAutoOpenRgb;
        private CheckBox _chkSyncTurnOff;
        private CheckBox _chkSyncDeck;
        private CheckBox _chkStartMinimized;
        private CheckBox _chkAlwaysOnTop;

        public SettingsDialog(AppConfig cfg)
        {
            _cfg = cfg;
            Text = "Controller Settings & Stream Deck Webhooks";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(13, 17, 23);
            ForeColor = Color.FromArgb(230, 237, 243);
            ClientSize = new Size(520, 706);
            Font = new Font("Segoe UI", 9f);

            int y = 14;
            _txtSimHub = AddRow("SimHub Exe Path:", _cfg.SimHubPath, ref y);
            _txtFanatec = AddRow("Fanatec/FanaLab Path:", _cfg.FanatecPath, ref y);
            _txtCrewChief = AddRow("CrewChief Exe Path:", _cfg.CrewChiefPath, ref y);
            _txtMainGame = AddRow("Main Game Launch URL:", _cfg.MainGameLaunchUrl, ref y);
            _txtF1Game = AddRow("F1 Game Launch URL:", _cfg.F1GameLaunchUrl, ref y);
            _txtMainAudio = AddRow("Desk Audio Match:", _cfg.MainAudioPattern, ref y);
            _txtF1Audio = AddRow("F1 Audio Match:", _cfg.F1AudioPattern, ref y);
            _txtShakerPattern = AddRow("Bass Shaker Guard Match:", _cfg.BassShakerPattern, ref y);
            _txtDefaultMic = AddRow("Default Mic Match:", _cfg.DefaultMicPattern, ref y);
            _txtWebcamMic = AddRow("Webcam Mic Match:", _cfg.WebcamMicPattern, ref y);
            _txtNanoleafDesk = AddRow("Nanoleaf Desk Scene:", _cfg.NanoleafDeskScene, ref y);
            _txtNanoleafF1 = AddRow("Nanoleaf F1 Scene:", _cfg.NanoleafF1Scene, ref y);
            _txtOpenRgbPath = AddRow("OpenRGB Exe Path:", _cfg.OpenRgbPath, ref y);

            Label lblSpd = new Label();
            lblSpd.Text = "RGB Gradient Speed:";
            lblSpd.Location = new Point(16, y + 3);
            lblSpd.Size = new Size(160, 20);
            lblSpd.ForeColor = Color.FromArgb(180, 190, 200);
            Controls.Add(lblSpd);

            _cmbSyncSpeed = new ComboBox();
            _cmbSyncSpeed.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbSyncSpeed.Location = new Point(182, y);
            _cmbSyncSpeed.Size = new Size(180, 24);
            _cmbSyncSpeed.BackColor = Color.FromArgb(22, 27, 34);
            _cmbSyncSpeed.ForeColor = Color.White;
            _cmbSyncSpeed.Items.AddRange(new object[] { "0.5x (Relaxed)", "1.0x (Smooth)", "1.5x (Lively)", "2.5x (Fast)" });
            if (_cfg.NanoleafSyncSpeed <= 0.7) _cmbSyncSpeed.SelectedIndex = 0;
            else if (_cfg.NanoleafSyncSpeed <= 1.25) _cmbSyncSpeed.SelectedIndex = 1;
            else if (_cfg.NanoleafSyncSpeed <= 2.0) _cmbSyncSpeed.SelectedIndex = 2;
            else _cmbSyncSpeed.SelectedIndex = 3;
            Controls.Add(_cmbSyncSpeed);
            y += 30;

            _chkAutoSim = new CheckBox();
            _chkAutoSim.Text = "Auto-launch/stop SimHub, FanaLab & CrewChief on mode switch";
            _chkAutoSim.Checked = _cfg.AutoManageSimApps;
            _chkAutoSim.Location = new Point(16, y);
            _chkAutoSim.Size = new Size(480, 22);
            Controls.Add(_chkAutoSim);
            y += 24;

            _chkAutoNanoleaf = new CheckBox();
            _chkAutoNanoleaf.Text = "Auto-apply Nanoleaf Scene on mode switch";
            _chkAutoNanoleaf.Checked = _cfg.AutoSwitchNanoleaf;
            _chkAutoNanoleaf.Location = new Point(16, y);
            _chkAutoNanoleaf.Size = new Size(480, 22);
            Controls.Add(_chkAutoNanoleaf);
            y += 24;

            _chkAutoOpenRgb = new CheckBox();
            _chkAutoOpenRgb.Text = "Auto-launch OpenRGB SDK Server (minimized) when NL -> PC Sync starts";
            _chkAutoOpenRgb.Checked = _cfg.AutoLaunchOpenRgb;
            _chkAutoOpenRgb.Location = new Point(16, y);
            _chkAutoOpenRgb.Size = new Size(480, 22);
            Controls.Add(_chkAutoOpenRgb);
            y += 24;

            _chkSyncTurnOff = new CheckBox();
            _chkSyncTurnOff.Text = "Turn off PC & Razer RGB automatically when Nanoleaf turns OFF";
            _chkSyncTurnOff.Checked = _cfg.NanoleafSyncTurnOffWhenOff;
            _chkSyncTurnOff.Location = new Point(16, y);
            _chkSyncTurnOff.Size = new Size(480, 22);
            Controls.Add(_chkSyncTurnOff);
            y += 24;

            _chkSyncDeck = new CheckBox();
            _chkSyncDeck.Text = "Sync physical Elgato Stream Deck via Smart Profile helper EXEs";
            _chkSyncDeck.Checked = _cfg.SyncPhysicalStreamDeck;
            _chkSyncDeck.Location = new Point(16, y);
            _chkSyncDeck.Size = new Size(480, 22);
            Controls.Add(_chkSyncDeck);
            y += 24;

            _chkStartMinimized = new CheckBox();
            _chkStartMinimized.Text = "Start minimized to System Tray";
            _chkStartMinimized.Checked = _cfg.StartMinimizedToTray;
            _chkStartMinimized.Location = new Point(16, y);
            _chkStartMinimized.Size = new Size(480, 22);
            Controls.Add(_chkStartMinimized);
            y += 24;

            _chkAlwaysOnTop = new CheckBox();
            _chkAlwaysOnTop.Text = "Keep widget Always on Top of other windows";
            _chkAlwaysOnTop.Checked = _cfg.AlwaysOnTop;
            _chkAlwaysOnTop.Location = new Point(16, y);
            _chkAlwaysOnTop.Size = new Size(480, 22);
            Controls.Add(_chkAlwaysOnTop);
            y += 30;

            Label lblWebhook = new Label();
            lblWebhook.Text = string.Format(
                "Stream Deck HTTP Webhooks (use Stream Deck 'Website -> GET in background'):\n" +
                "  http://127.0.0.1:{0}/profile/main | /profile/f1 | /nanoleaf/syncpc/toggle | /audio/atmos\n" +
                "Smart Profile Targets: StreamDeck_MainMode.exe  /  StreamDeck_F1Mode.exe",
                _cfg.WebhookPort);
            lblWebhook.Location = new Point(16, y);
            lblWebhook.Size = new Size(488, 52);
            lblWebhook.ForeColor = Color.FromArgb(139, 148, 158);
            lblWebhook.Font = new Font("Segoe UI", 8f);
            Controls.Add(lblWebhook);
            y += 58;

            Button btnSave = new Button();
            btnSave.Text = "Save Settings";
            btnSave.BackColor = Color.FromArgb(0, 150, 199);
            btnSave.ForeColor = Color.White;
            btnSave.FlatStyle = FlatStyle.Flat;
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Location = new Point(304, y);
            btnSave.Size = new Size(100, 30);
            btnSave.Click += delegate
            {
                _cfg.SimHubPath = _txtSimHub.Text.Trim();
                _cfg.FanatecPath = _txtFanatec.Text.Trim();
                _cfg.CrewChiefPath = _txtCrewChief.Text.Trim();
                _cfg.MainGameLaunchUrl = _txtMainGame.Text.Trim();
                _cfg.F1GameLaunchUrl = _txtF1Game.Text.Trim();
                _cfg.MainAudioPattern = _txtMainAudio.Text.Trim();
                _cfg.F1AudioPattern = _txtF1Audio.Text.Trim();
                _cfg.BassShakerPattern = _txtShakerPattern.Text.Trim();
                _cfg.DefaultMicPattern = _txtDefaultMic.Text.Trim();
                _cfg.WebcamMicPattern = _txtWebcamMic.Text.Trim();
                _cfg.NanoleafDeskScene = _txtNanoleafDesk.Text.Trim();
                _cfg.NanoleafF1Scene = _txtNanoleafF1.Text.Trim();
                _cfg.OpenRgbPath = _txtOpenRgbPath.Text.Trim();
                double[] speeds = new double[] { 0.5, 1.0, 1.5, 2.5 };
                int spdIdx = _cmbSyncSpeed.SelectedIndex;
                _cfg.NanoleafSyncSpeed = (spdIdx >= 0 && spdIdx < speeds.Length) ? speeds[spdIdx] : 1.0;
                _cfg.AutoManageSimApps = _chkAutoSim.Checked;
                _cfg.AutoSwitchNanoleaf = _chkAutoNanoleaf.Checked;
                _cfg.AutoLaunchOpenRgb = _chkAutoOpenRgb.Checked;
                _cfg.NanoleafSyncTurnOffWhenOff = _chkSyncTurnOff.Checked;
                _cfg.SyncPhysicalStreamDeck = _chkSyncDeck.Checked;
                _cfg.StartMinimizedToTray = _chkStartMinimized.Checked;
                _cfg.AlwaysOnTop = _chkAlwaysOnTop.Checked;
                ConfigManager.Save(_cfg);
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(btnSave);

            Button btnCancel = new Button();
            btnCancel.Text = "Cancel";
            btnCancel.BackColor = Color.FromArgb(33, 38, 45);
            btnCancel.ForeColor = Color.White;
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Location = new Point(412, y);
            btnCancel.Size = new Size(92, 30);
            btnCancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(btnCancel);
        }

        private TextBox AddRow(string labelText, string initialVal, ref int y)
        {
            Label lbl = new Label();
            lbl.Text = labelText;
            lbl.Location = new Point(16, y + 3);
            lbl.Size = new Size(155, 20);
            lbl.ForeColor = Color.FromArgb(180, 190, 200);
            Controls.Add(lbl);

            TextBox txt = new TextBox();
            txt.Text = initialVal ?? "";
            txt.Location = new Point(176, y);
            txt.Size = new Size(328, 22);
            txt.BackColor = Color.FromArgb(22, 27, 34);
            txt.ForeColor = Color.White;
            txt.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(txt);

            y += 28;
            return txt;
        }
    }

    public class EditMacroDialog : Form
    {
        private DeckButtonConfig _btn;
        private TextBox _txtLabel;
        private ComboBox _cmbType;
        private TextBox _txtCommand;
        private TextBox _txtColor;
        private TextBox _txtImagePath;

        public EditMacroDialog(DeckButtonConfig btn)
        {
            _btn = btn;
            Text = "Edit On-Screen Stream Deck Button";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(13, 17, 23);
            ForeColor = Color.FromArgb(230, 237, 243);
            ClientSize = new Size(420, 270);
            Font = new Font("Segoe UI", 9f);

            Label l1 = new Label { Text = "Button Label:", Location = new Point(16, 18), Size = new Size(100, 20) };
            _txtLabel = new TextBox
            {
                Text = _btn.Label,
                Location = new Point(124, 15),
                Size = new Size(256, 22),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            Label l2 = new Label { Text = "Action Type:", Location = new Point(16, 52), Size = new Size(100, 20) };
            _cmbType = new ComboBox
            {
                Location = new Point(124, 49),
                Size = new Size(256, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White
            };
            _cmbType.Items.AddRange(new object[] { "url", "app", "internal" });
            int idx = _cmbType.Items.IndexOf(_btn.ActionType ?? "url");
            _cmbType.SelectedIndex = idx >= 0 ? idx : 0;

            Label l3 = new Label { Text = "Command / URL:", Location = new Point(16, 86), Size = new Size(100, 20) };
            _txtCommand = new TextBox
            {
                Text = _btn.Command,
                Location = new Point(124, 83),
                Size = new Size(256, 22),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            Label l4 = new Label { Text = "Accent (#Hex):", Location = new Point(16, 120), Size = new Size(100, 20) };
            _txtColor = new TextBox
            {
                Text = _btn.AccentHex,
                Location = new Point(124, 117),
                Size = new Size(276, 22),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            Label l5 = new Label { Text = "Image Path:", Location = new Point(16, 154), Size = new Size(100, 20) };
            _txtImagePath = new TextBox
            {
                Text = _btn.ImagePath ?? "",
                Location = new Point(124, 151),
                Size = new Size(276, 22),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            Label hint = new Label
            {
                Text = "Internal: profile:main | profile:f1 | audio:atmos | mic:ugreen:toggle | nanoleaf:syncrgb | sim:simhub | sim:fanatec",
                Location = new Point(16, 182),
                Size = new Size(388, 34),
                ForeColor = Color.FromArgb(139, 148, 158),
                Font = new Font("Segoe UI", 7.5f)
            };

            Button btnOk = new Button
            {
                Text = "Save",
                BackColor = Color.FromArgb(0, 150, 199),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(224, 226),
                Size = new Size(84, 28)
            };
            btnOk.FlatAppearance.BorderSize = 0;
            btnOk.Click += delegate
            {
                _btn.Label = _txtLabel.Text.Trim();
                _btn.ActionType = Convert.ToString(_cmbType.SelectedItem);
                _btn.Command = _txtCommand.Text.Trim();
                _btn.AccentHex = _txtColor.Text.Trim();
                _btn.ImagePath = _txtImagePath.Text.Trim();
                DialogResult = DialogResult.OK;
                Close();
            };

            Button btnCancel = new Button
            {
                Text = "Cancel",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(316, 226),
                Size = new Size(84, 28)
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Controls.AddRange(new Control[] { l1, _txtLabel, l2, _cmbType, l3, _txtCommand, l4, _txtColor, l5, _txtImagePath, hint, btnOk, btnCancel });
        }
    }

    public class SamsungTvSetupDialog : Form
    {
        private AppConfig _cfg;
        private TextBox _txtTvIp;
        private TextBox _txtTvMac;
        private TextBox _txtTvToken;
        private TextBox _txtStToken;
        private TextBox _txtStDeviceId;
        private Label _lblStatus;
        private string _foundCloudTvName;

        public SamsungTvSetupDialog(AppConfig cfg)
        {
            _cfg = cfg;
            _foundCloudTvName = cfg.SamsungTvName ?? "";
            Text = "Samsung SmartThings TV & HDMI-ARC Setup";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(13, 17, 23);
            ForeColor = Color.FromArgb(230, 237, 243);
            ClientSize = new Size(480, 350);
            Font = new Font("Segoe UI", 9f);

            int y = 14;
            _txtTvIp = AddInputRow("Samsung TV Local IP:", _cfg.SamsungTvIp ?? "", ref y);
            _txtTvMac = AddInputRow("TV MAC (Wake-on-LAN):", _cfg.SamsungTvMac ?? "", ref y);
            _txtTvToken = AddInputRow("Local Pairing Token:", _cfg.SamsungTvToken ?? "", ref y);
            _txtStToken = AddInputRow("SmartThings PAT Token:", _cfg.SmartThingsToken ?? "", ref y);
            _txtStDeviceId = AddInputRow("SmartThings Device ID:", _cfg.SmartThingsDeviceId ?? "", ref y);

            Button btnGetToken = new Button
            {
                Text = "Get SmartThings Token",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.FromArgb(0, 240, 255),
                FlatStyle = FlatStyle.Flat,
                Location = new Point(16, 178),
                Size = new Size(210, 28)
            };
            btnGetToken.FlatAppearance.BorderSize = 1;
            btnGetToken.FlatAppearance.BorderColor = Color.FromArgb(0, 240, 255);
            btnGetToken.Click += delegate
            {
                HardwareAndProcessManager.LaunchShellTarget("https://account.smartthings.com/tokens");
            };

            Button btnFindCloud = new Button
            {
                Text = "Auto-Find Cloud TV",
                BackColor = Color.FromArgb(24, 42, 52),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(234, 178),
                Size = new Size(226, 28)
            };
            btnFindCloud.FlatAppearance.BorderSize = 1;
            btnFindCloud.FlatAppearance.BorderColor = Color.FromArgb(0, 240, 255);
            btnFindCloud.Click += delegate
            {
                string pat = _txtStToken.Text.Trim();
                string devId;
                string devName;
                string err;
                if (SamsungTvClient.DiscoverCloudTv(pat, out devId, out devName, out err))
                {
                    _txtStDeviceId.Text = devId;
                    if (!string.IsNullOrEmpty(devName))
                    {
                        _foundCloudTvName = devName;
                    }
                    _lblStatus.ForeColor = Color.FromArgb(0, 230, 118);
                    _lblStatus.Text = string.Format("Found SmartThings TV: {0} ({1})", devName, devId);
                }
                else
                {
                    _lblStatus.ForeColor = Color.FromArgb(255, 179, 0);
                    _lblStatus.Text = "SmartThings lookup: " + err;
                }
            };

            _lblStatus = new Label
            {
                Text = "Local LAN (Search + Pair + WoL) handles TV Volume/Mute/Power/Source keys.\nEnable 'Power On with Mobile' on TV. Add a SmartThings PAT for direct sound output switching.",
                Location = new Point(16, 214),
                Size = new Size(444, 76),
                ForeColor = Color.FromArgb(139, 148, 158),
                Font = new Font("Segoe UI", 8f)
            };

            Button btnOk = new Button
            {
                Text = "Save",
                BackColor = Color.FromArgb(0, 150, 199),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(272, 302),
                Size = new Size(90, 30)
            };
            btnOk.FlatAppearance.BorderSize = 0;
            btnOk.Click += delegate
            {
                _cfg.SamsungTvIp = _txtTvIp.Text.Trim();
                _cfg.SamsungTvMac = _txtTvMac.Text.Trim();
                _cfg.SamsungTvToken = _txtTvToken.Text.Trim();
                _cfg.SmartThingsToken = _txtStToken.Text.Trim();
                _cfg.SmartThingsDeviceId = _txtStDeviceId.Text.Trim();
                if (!string.IsNullOrEmpty(_foundCloudTvName))
                {
                    _cfg.SamsungTvName = _foundCloudTvName;
                }
                ConfigManager.Save(_cfg);
                DialogResult = DialogResult.OK;
                Close();
            };

            Button btnCancel = new Button
            {
                Text = "Cancel",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(370, 302),
                Size = new Size(90, 30)
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Controls.AddRange(new Control[] { btnGetToken, btnFindCloud, _lblStatus, btnOk, btnCancel });
        }

        private TextBox AddInputRow(string labelText, string initialVal, ref int y)
        {
            Label lbl = new Label
            {
                Text = labelText,
                Location = new Point(16, y + 3),
                Size = new Size(155, 20),
                ForeColor = Color.FromArgb(180, 190, 200)
            };
            TextBox tb = new TextBox
            {
                Text = initialVal ?? "",
                Location = new Point(176, y),
                Size = new Size(284, 22),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(lbl);
            Controls.Add(tb);
            y += 32;
            return tb;
        }
    }

    public class ArcadeWheelDialog : Form
    {
        private AppConfig _cfg;
        private Label _lblLiveTop;
        private Label _lblLiveButtons;
        private Label _lblDetectedPrompt;
        private ComboBox _cboWheelProfile;
        private NumericUpDown _numSelectBtn;
        private ComboBox _cboXboxTarget;
        private ComboBox _cboLocation;
        private TextBox _txtActiveMappings;
        private Label _lblFfbTip;
        private NumericUpDown _numSteerSens;
        private NumericUpDown _numAntiDeadzone;
        private NumericUpDown _numShakerGain;
        private CheckBox _chkThrottleHum;
        private CheckBox _chkInvertPedals;
        private CheckBox _chkAutoStart;
        private Label _lblDiagStatus;
        private Button _btnToggle;
        private Timer _liveTimer;
        private int _lastDetectedBtn;

        public ArcadeWheelDialog(AppConfig cfg, int initialBtn = 1)
        {
            _cfg = cfg;
            Text = "Galactic Racer: Fanatec Wheel -> Xbox 360 + Shaker Bridge";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(13, 17, 23);
            ForeColor = Color.FromArgb(230, 237, 243);
            ClientSize = new Size(590, 552);
            Font = new Font("Segoe UI", 9f);

            // 1. Live status & axes readout
            _lblLiveTop = new Label
            {
                Location = new Point(16, 10),
                Size = new Size(558, 48),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.FromArgb(0, 240, 255),
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Padding = new Padding(8, 4, 8, 2),
                UseMnemonic = false
            };
            Controls.Add(_lblLiveTop);

            // 2. Live Button pressed & output indicator
            _lblLiveButtons = new Label
            {
                Location = new Point(16, 64),
                Size = new Size(558, 26),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.FromArgb(139, 148, 158),
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Padding = new Padding(8, 3, 8, 3),
                Text = "Wheel Buttons: [ None ]    -->    Xbox Pad Output: [ None ]",
                UseMnemonic = false
            };
            Controls.Add(_lblLiveButtons);

            // 3. Section Header: Button & Paddle Remapper
            Label lblMapHeader = new Label
            {
                Text = "BUTTON & PADDLE REMAPPER",
                Location = new Point(16, 96),
                Size = new Size(185, 16),
                ForeColor = Color.FromArgb(0, 240, 255),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                UseMnemonic = false
            };
            Controls.Add(lblMapHeader);

            Label lblActiveWheel = new Label
            {
                Text = "Rim:",
                Location = new Point(208, 96),
                Size = new Size(34, 16),
                ForeColor = Color.FromArgb(255, 232, 31),
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                UseMnemonic = false
            };
            Controls.Add(lblActiveWheel);

            _cboWheelProfile = new ComboBox
            {
                Location = new Point(244, 93),
                Size = new Size(330, 22),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.FromArgb(0, 240, 255),
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold)
            };
            _cboWheelProfile.Items.Add("Fanatec CSL Steering Wheel GT3 (McLaren GT3 V2)");
            _cboWheelProfile.Items.Add("Fanatec ClubSport Formula V2.5 (+ Podium APM)");
            _cboWheelProfile.SelectedIndex = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            _cboWheelProfile.SelectedIndexChanged += delegate
            {
                string sel = _cboWheelProfile.SelectedItem != null ? _cboWheelProfile.SelectedItem.ToString() : "";
                string newProfile = sel.Contains("GT3") ? AppConfig.WHEEL_CSL_GT3 : AppConfig.WHEEL_FORMULA_V25;
                if (!string.Equals(_cfg.GetActiveWheelProfile(), newProfile, StringComparison.OrdinalIgnoreCase))
                {
                    _cfg.SetActiveWheelProfile(newProfile);
                    ConfigManager.Save(_cfg);
                    PopulateLocationDropdown();
                    SyncSelectedMappingToDropdown();
                    SyncSelectedLocationToDropdown();
                    UpdateMappingsText();
                    _lblDiagStatus.ForeColor = Color.FromArgb(0, 230, 118);
                    _lblDiagStatus.Text = string.Format("Active Wheel profile switched to {0}.", newProfile);
                }
            };
            Controls.Add(_cboWheelProfile);

            _lblDetectedPrompt = new Label
            {
                Text = "Press any button or paddle on your Fanatec wheel to detect it:",
                Location = new Point(16, 114),
                Size = new Size(558, 16),
                ForeColor = Color.FromArgb(180, 190, 200),
                Font = new Font("Segoe UI", 8f),
                UseMnemonic = false
            };
            Controls.Add(_lblDetectedPrompt);

            Label lblBtnNum = new Label
            {
                Text = "Wheel Button #:",
                Location = new Point(16, 136),
                Size = new Size(105, 20),
                ForeColor = Color.FromArgb(200, 210, 220),
                UseMnemonic = false
            };
            Controls.Add(lblBtnNum);

            _numSelectBtn = new NumericUpDown
            {
                Location = new Point(122, 134),
                Size = new Size(48, 22),
                Minimum = 1,
                Maximum = 32,
                Value = Math.Max(1, Math.Min(32, initialBtn)),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            _numSelectBtn.ValueChanged += delegate
            {
                SyncSelectedMappingToDropdown();
                SyncSelectedLocationToDropdown();
            };
            Controls.Add(_numSelectBtn);

            Label lblXboxAction = new Label
            {
                Text = "Xbox Action:",
                Location = new Point(178, 136),
                Size = new Size(78, 20),
                ForeColor = Color.FromArgb(200, 210, 220),
                UseMnemonic = false
            };
            Controls.Add(lblXboxAction);

            _cboXboxTarget = new ComboBox
            {
                Location = new Point(258, 134),
                Size = new Size(186, 22),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White
            };
            _cboXboxTarget.Items.AddRange(new object[] {
                "A (Accelerate / Boost / Select)",
                "B (Brake / Drift / Cancel)",
                "X (Action / Weapon)",
                "Y (Change View / Boost)",
                "LB (Left Bumper / Shift Down)",
                "RB (Right Bumper / Shift Up)",
                "RT (Full Gas / Right Trigger)",
                "LT (Full Brake / Left Trigger)",
                "Start (Pause / Menu)",
                "Back (Map / Restart)",
                "LS (Left Stick Click)",
                "RS (Right Stick Click / Arm Ramjet)",
                "DpadUp",
                "DpadDown",
                "DpadLeft",
                "DpadRight",
                "None (Unassigned)"
            });
            _cboXboxTarget.SelectedIndex = 0;
            Controls.Add(_cboXboxTarget);

            Button btnAssign = new Button
            {
                Text = "Assign",
                BackColor = Color.FromArgb(0, 150, 199),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(450, 133),
                Size = new Size(62, 25)
            };
            btnAssign.FlatAppearance.BorderSize = 0;
            btnAssign.Click += delegate
            {
                int btnNum = (int)_numSelectBtn.Value;
                string sel = _cboXboxTarget.SelectedItem != null ? _cboXboxTarget.SelectedItem.ToString() : "";
                string target = ExtractTargetName(sel);

                if (_cfg.ArcadeButtonMap == null) _cfg.ArcadeButtonMap = new Dictionary<string, string>();
                _cfg.ArcadeButtonMap[btnNum.ToString()] = target;
                _cfg.SyncCurrentMapsToProfile();
                ConfigManager.Save(_cfg);
                UpdateMappingsText();
                _lblDiagStatus.ForeColor = Color.FromArgb(0, 230, 118);
                _lblDiagStatus.Text = string.Format("Assigned Wheel Button {0} -> Xbox {1}.", btnNum, target);
            };
            Controls.Add(btnAssign);

            Button btnResetMap = new Button
            {
                Text = "Defaults",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.FromArgb(200, 210, 220),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f),
                Location = new Point(518, 133),
                Size = new Size(56, 25)
            };
            btnResetMap.FlatAppearance.BorderSize = 1;
            btnResetMap.FlatAppearance.BorderColor = Color.FromArgb(48, 54, 61);
            btnResetMap.Click += delegate
            {
                bool isGt3 = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase);
                if (isGt3)
                {
                    _cfg.ArcadeButtonMap = AppConfig.GetDefaultGt3ButtonMap();
                    _cfg.ArcadeButtonMap_GT3 = new Dictionary<string, string>(_cfg.ArcadeButtonMap);
                }
                else
                {
                    _cfg.ArcadeButtonMap = AppConfig.GetDefaultFormulaButtonMap();
                    _cfg.ArcadeButtonMap_Formula = new Dictionary<string, string>(_cfg.ArcadeButtonMap);
                }
                ConfigManager.Save(_cfg);
                SyncSelectedMappingToDropdown();
                UpdateMappingsText();
                _lblDiagStatus.ForeColor = Color.FromArgb(0, 240, 255);
                _lblDiagStatus.Text = string.Format("Reset button mappings to default layout for {0}.", _cfg.GetActiveWheelProfile());
            };
            Controls.Add(btnResetMap);

            // Row 2: Wheel Visual Location Binding
            Label lblLoc = new Label
            {
                Text = "HUD Location:",
                Location = new Point(16, 166),
                Size = new Size(105, 20),
                ForeColor = Color.FromArgb(200, 210, 220),
                UseMnemonic = false
            };
            Controls.Add(lblLoc);

            _cboLocation = new ComboBox
            {
                Location = new Point(122, 164),
                Size = new Size(198, 22),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White
            };
            PopulateLocationDropdown();
            Controls.Add(_cboLocation);

            Button btnSetLoc = new Button
            {
                Text = "Set Location",
                BackColor = Color.FromArgb(24, 46, 56),
                ForeColor = Color.FromArgb(0, 240, 255),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(326, 163),
                Size = new Size(92, 25)
            };
            btnSetLoc.FlatAppearance.BorderSize = 1;
            btnSetLoc.FlatAppearance.BorderColor = Color.FromArgb(0, 240, 255);
            btnSetLoc.Click += delegate
            {
                int btnNum = (int)_numSelectBtn.Value;
                string loc = _cboLocation.SelectedItem != null ? _cboLocation.SelectedItem.ToString() : "None";
                if (loc.StartsWith("None", StringComparison.OrdinalIgnoreCase))
                {
                    if (_cfg.ArcadeLocationMap != null)
                    {
                        List<string> toRemove = new List<string>();
                        foreach (var kvp in _cfg.ArcadeLocationMap)
                        {
                            if (kvp.Value == btnNum) toRemove.Add(kvp.Key);
                        }
                        for (int i = 0; i < toRemove.Count; i++) _cfg.ArcadeLocationMap.Remove(toRemove[i]);
                        ConfigManager.Save(_cfg);
                    }
                    _lblDiagStatus.ForeColor = Color.FromArgb(0, 240, 255);
                    _lblDiagStatus.Text = string.Format("Cleared location mapping for Button {0}.", btnNum);
                    return;
                }

                if (_cfg.ArcadeLocationMap == null) _cfg.ArcadeLocationMap = new Dictionary<string, int>();
                List<string> prev = new List<string>();
                foreach (var kvp in _cfg.ArcadeLocationMap)
                {
                    if (kvp.Value == btnNum && kvp.Key != loc) prev.Add(kvp.Key);
                }
                for (int i = 0; i < prev.Count; i++) _cfg.ArcadeLocationMap.Remove(prev[i]);

                _cfg.ArcadeLocationMap[loc] = btnNum;
                _cfg.SyncCurrentMapsToProfile();
                ConfigManager.Save(_cfg);
                _lblDiagStatus.ForeColor = Color.FromArgb(0, 230, 118);
                _lblDiagStatus.Text = string.Format("Bound Wheel Button {0} ➜ HUD Location [{1}].", btnNum, loc);
            };
            Controls.Add(btnSetLoc);

            Button btnResetLocs = new Button
            {
                Text = "Reset Locs",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.FromArgb(200, 210, 220),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f),
                Location = new Point(422, 163),
                Size = new Size(76, 25)
            };
            btnResetLocs.FlatAppearance.BorderSize = 1;
            btnResetLocs.FlatAppearance.BorderColor = Color.FromArgb(48, 54, 61);
            btnResetLocs.Click += delegate
            {
                bool isGt3 = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase);
                if (isGt3)
                {
                    _cfg.ArcadeLocationMap = AppConfig.GetDefaultGt3LocationMap();
                    _cfg.ArcadeLocationMap_GT3 = new Dictionary<string, int>(_cfg.ArcadeLocationMap);
                }
                else
                {
                    _cfg.ArcadeLocationMap = AppConfig.GetDefaultFormulaLocationMap();
                    _cfg.ArcadeLocationMap_Formula = new Dictionary<string, int>(_cfg.ArcadeLocationMap);
                }
                ConfigManager.Save(_cfg);
                SyncSelectedLocationToDropdown();
                _lblDiagStatus.ForeColor = Color.FromArgb(0, 240, 255);
                _lblDiagStatus.Text = string.Format("Reset physical wheel locations to factory default coordinates for {0}.", _cfg.GetActiveWheelProfile());
            };
            Controls.Add(btnResetLocs);

            Button btnOpenHudDirect = new Button
            {
                Text = "⚡ HUD",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.FromArgb(255, 232, 31),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(502, 163),
                Size = new Size(72, 25)
            };
            btnOpenHudDirect.FlatAppearance.BorderSize = 1;
            btnOpenHudDirect.FlatAppearance.BorderColor = Color.FromArgb(255, 232, 31);
            btnOpenHudDirect.Click += delegate
            {
                ApplyUiToConfig();
                GalacticWheelHudForm.ShowHud(_cfg, this);
            };
            Controls.Add(btnOpenHudDirect);

            _txtActiveMappings = new TextBox
            {
                Location = new Point(16, 196),
                Size = new Size(558, 34),
                Multiline = true,
                ReadOnly = true,
                BackColor = Color.FromArgb(18, 22, 28),
                ForeColor = Color.FromArgb(139, 148, 158),
                Font = new Font("Segoe UI", 7.8f),
                BorderStyle = BorderStyle.None
            };
            Controls.Add(_txtActiveMappings);
            UpdateMappingsText();
            SyncSelectedMappingToDropdown();
            SyncSelectedLocationToDropdown();

            // 4. Force Feedback & Centering Banner
            Label lblTuneHeader = new Label
            {
                Text = "TUNING & FORCE FEEDBACK",
                Location = new Point(16, 236),
                Size = new Size(558, 16),
                ForeColor = Color.FromArgb(0, 240, 255),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                UseMnemonic = false
            };
            Controls.Add(lblTuneHeader);

            _lblFfbTip = new Label
            {
                Text = "Fanatec Tuning Guidance: Arcade pad games output NO direct wheel FFB or rumble vibrations (game rumble is routed to your Bass Shaker). Heavy damping/friction makes steering feel sluggish or delayed like input lag. For instant response, keep Damper (NDP/DPR) LOW (0-10%) and Friction (NFR) OFF (0-5%). Set Spring (SPR) to 20-35% for centering, and SEN to 270°-360°.",
                Location = new Point(16, 252),
                Size = new Size(558, 52),
                BackColor = Color.FromArgb(24, 30, 40),
                ForeColor = Color.FromArgb(255, 204, 0),
                Font = new Font("Segoe UI", 7.8f),
                Padding = new Padding(6, 4, 6, 4),
                UseMnemonic = false
            };
            Controls.Add(_lblFfbTip);

            // 5. Sensitivity & Shaker controls
            _numSteerSens = AddNumRow("Steering Sensitivity (1.0 - 4.0):", 308, 1.0m, 4.0m, 0.1m, 1, (decimal)Math.Max(1.0, Math.Min(4.0, _cfg.ArcadeSteeringSensitivity)));
            _numAntiDeadzone = AddNumRow("Anti-Deadzone % (0 - 25):", 336, 0m, 25m, 1m, 0, Math.Max(0, Math.Min(25, _cfg.ArcadeAntiDeadzonePercent)));
            _numShakerGain = AddNumRow("Bass Shaker Gain % (0 - 100):", 364, 0m, 100m, 5m, 0, Math.Max(0, Math.Min(100, _cfg.ArcadeShakerGainPercent)));

            _chkThrottleHum = new CheckBox
            {
                Text = "Add Throttle Pedal Engine/Thruster Haptics to Shaker",
                Checked = _cfg.ArcadeShakerThrottleHum,
                Location = new Point(16, 392),
                Size = new Size(558, 22)
            };
            _chkInvertPedals = new CheckBox
            {
                Text = "Manual Invert Pedal Axes (auto-baseline handles resting pedals)",
                Checked = _cfg.ArcadeInvertPedals,
                Location = new Point(16, 416),
                Size = new Size(558, 22)
            };
            _chkAutoStart = new CheckBox
            {
                Text = "Auto-start Wheel + Shaker Bridge when launching Galactic Racer",
                Checked = _cfg.ArcadeBridgeAutoStart,
                Location = new Point(16, 440),
                Size = new Size(558, 22)
            };

            _lblDiagStatus = new Label
            {
                Text = "Press wheel buttons/paddles to test mappings, or adjust sensitivity.",
                Location = new Point(16, 468),
                Size = new Size(558, 26),
                ForeColor = Color.FromArgb(139, 148, 158),
                Font = new Font("Segoe UI", 8f),
                UseMnemonic = false
            };

            _btnToggle = new Button
            {
                Text = ArcadeWheelBridge.IsRunning ? "Stop Bridge" : "Start Bridge",
                BackColor = Color.FromArgb(24, 42, 52),
                ForeColor = Color.FromArgb(0, 240, 255),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(16, 502),
                Size = new Size(96, 30)
            };
            _btnToggle.FlatAppearance.BorderSize = 1;
            _btnToggle.FlatAppearance.BorderColor = Color.FromArgb(0, 240, 255);
            _btnToggle.Click += delegate
            {
                ApplyUiToConfig();
                if (ArcadeWheelBridge.IsRunning)
                {
                    ArcadeWheelBridge.Stop();
                    _lblDiagStatus.Text = "Galactic Wheel + Shaker Bridge stopped.";
                }
                else
                {
                    string msg;
                    bool ok = ArcadeWheelBridge.Start(_cfg, out msg);
                    _lblDiagStatus.ForeColor = ok ? Color.FromArgb(0, 230, 118) : Color.FromArgb(255, 179, 0);
                    _lblDiagStatus.Text = msg;
                }
                RefreshLiveReadout();
            };

            Button btnTestRumble = new Button
            {
                Text = "Test Shaker",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(118, 502),
                Size = new Size(100, 30)
            };
            btnTestRumble.FlatAppearance.BorderSize = 1;
            btnTestRumble.FlatAppearance.BorderColor = Color.FromArgb(48, 54, 61);
            btnTestRumble.Click += delegate
            {
                ApplyUiToConfig();
                if (!ArcadeWheelBridge.IsRunning)
                {
                    string msg;
                    if (!ArcadeWheelBridge.Start(_cfg, out msg))
                    {
                        _lblDiagStatus.ForeColor = Color.FromArgb(255, 179, 0);
                        _lblDiagStatus.Text = msg;
                        return;
                    }
                }
                ArcadeWheelBridge.TriggerTestRumble(1200);
                _lblDiagStatus.ForeColor = Color.FromArgb(0, 230, 118);
                _lblDiagStatus.Text = "Sent 1.2s test rumble (38Hz + 68Hz) to Bass Shaker.";
                RefreshLiveReadout();
            };

            Button btnCalibrate = new Button
            {
                Text = "Calibrate Axes",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.FromArgb(0, 240, 255),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(224, 502),
                Size = new Size(108, 30)
            };
            btnCalibrate.FlatAppearance.BorderSize = 1;
            btnCalibrate.FlatAppearance.BorderColor = Color.FromArgb(0, 240, 255);
            btnCalibrate.Click += delegate
            {
                ArcadeWheelBridge.RecalibratePedals();
                _lblDiagStatus.ForeColor = Color.FromArgb(0, 240, 255);
                _lblDiagStatus.Text = "Pedal baselines reset. Release pedals, then press gas/brake to test.";
            };

            Button btnHud = new Button
            {
                Text = "⚡ Wheel HUD",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.FromArgb(255, 232, 31),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Location = new Point(338, 502),
                Size = new Size(98, 30)
            };
            btnHud.FlatAppearance.BorderSize = 1;
            btnHud.FlatAppearance.BorderColor = Color.FromArgb(255, 232, 31);
            btnHud.Click += delegate
            {
                ApplyUiToConfig();
                GalacticWheelHudForm.ShowHud(_cfg, this);
            };

            Button btnSave = new Button
            {
                Text = "Save",
                BackColor = Color.FromArgb(0, 150, 199),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Location = new Point(442, 502),
                Size = new Size(64, 30)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += delegate
            {
                ApplyUiToConfig();
                DialogResult = DialogResult.OK;
                Close();
            };

            Button btnClose = new Button
            {
                Text = "Close",
                BackColor = Color.FromArgb(33, 38, 45),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(512, 502),
                Size = new Size(62, 30)
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += delegate
            {
                ApplyUiToConfig();
                DialogResult = DialogResult.OK;
                Close();
            };

            Controls.AddRange(new Control[] {
                _chkThrottleHum, _chkInvertPedals, _chkAutoStart,
                _lblDiagStatus, _btnToggle, btnTestRumble, btnCalibrate, btnHud, btnSave, btnClose
            });

            _liveTimer = new Timer();
            _liveTimer.Interval = 80;
            _liveTimer.Tick += delegate { RefreshLiveReadout(); };
            _liveTimer.Start();
            RefreshLiveReadout();
        }

        private static string ExtractTargetName(string comboText)
        {
            if (string.IsNullOrEmpty(comboText)) return "None";
            if (comboText.StartsWith("A ")) return "A";
            if (comboText.StartsWith("B ")) return "B";
            if (comboText.StartsWith("X ")) return "X";
            if (comboText.StartsWith("Y ")) return "Y";
            if (comboText.StartsWith("LB ")) return "LB";
            if (comboText.StartsWith("RB ")) return "RB";
            if (comboText.StartsWith("RT ")) return "RT";
            if (comboText.StartsWith("LT ")) return "LT";
            if (comboText.StartsWith("Start ")) return "Start";
            if (comboText.StartsWith("Back ")) return "Back";
            if (comboText.StartsWith("LS ")) return "LS";
            if (comboText.StartsWith("RS ")) return "RS";
            if (comboText.StartsWith("DpadUp")) return "DpadUp";
            if (comboText.StartsWith("DpadDown")) return "DpadDown";
            if (comboText.StartsWith("DpadLeft")) return "DpadLeft";
            if (comboText.StartsWith("DpadRight")) return "DpadRight";
            return "None";
        }

        private void SyncSelectedMappingToDropdown()
        {
            int btnNum = (int)_numSelectBtn.Value;
            string target = "None";
            if (_cfg.ArcadeButtonMap != null && _cfg.ArcadeButtonMap.TryGetValue(btnNum.ToString(), out target))
            {
            }
            else
            {
                switch (btnNum)
                {
                    case 1: target = "A"; break;
                    case 2: target = "B"; break;
                    case 3: target = "X"; break;
                    case 4: target = "Y"; break;
                    case 5: target = "RB"; break;
                    case 6: target = "LB"; break;
                    case 7: target = "Back"; break;
                    case 8: target = "Start"; break;
                    case 9: target = "LS"; break;
                    case 10: target = "RS"; break;
                    default: target = "None"; break;
                }
            }

            for (int i = 0; i < _cboXboxTarget.Items.Count; i++)
            {
                string item = _cboXboxTarget.Items[i].ToString();
                if (ExtractTargetName(item).Equals(target, StringComparison.OrdinalIgnoreCase))
                {
                    _cboXboxTarget.SelectedIndex = i;
                    return;
                }
            }
            _cboXboxTarget.SelectedIndex = _cboXboxTarget.Items.Count - 1;
        }

        private void PopulateLocationDropdown()
        {
            if (_cboLocation == null) return;
            string curLoc = _cboLocation.SelectedItem != null ? _cboLocation.SelectedItem.ToString() : "None";
            _cboLocation.Items.Clear();

            bool isGt3 = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase);
            if (isGt3)
            {
                _cboLocation.Items.AddRange(new object[] {
                    "BTN N (VIEW)",
                    "TOGGLE L (UP)",
                    "TOGGLE L (DN)",
                    "ROTARY L (MPS)",
                    "BTN Y",
                    "BTN X",
                    "SHIFTER L",
                    "ANALOG PADDLE L",
                    "FUNKYSWITCH (LS)",
                    "BTN P (MENU)",
                    "TOGGLE R (UP)",
                    "TOGGLE R (DN)",
                    "ROTARY R (MPS)",
                    "BTN B",
                    "BTN A",
                    "SHIFTER R",
                    "ANALOG PADDLE R",
                    "XBOX GUIDE",
                    "None (Unassigned)"
                });
            }
            else
            {
                _cboLocation.Items.AddRange(new object[] {
                    "TOP-R INNER",
                    "TOP-R MID",
                    "TOP-R OUTER",
                    "TOP-L INNER",
                    "TOP-L MID",
                    "TOP-L OUTER",
                    "APM SHIFTER R",
                    "APM SHIFTER L",
                    "APM UPPER R",
                    "APM UPPER L",
                    "MID-R (MENU)",
                    "MID-L (VIEW)",
                    "FUNKYSWITCH (RS)",
                    "JOYSTICK (LS)",
                    "LOWER-R BTN",
                    "LOWER-L BTN",
                    "None (Unassigned)"
                });
            }

            int idx = _cboLocation.FindStringExact(curLoc);
            _cboLocation.SelectedIndex = idx >= 0 ? idx : 0;
        }

        private string FindLocationForBtn(int btnNum)
        {
            if (_cfg.ArcadeLocationMap != null)
            {
                foreach (var kvp in _cfg.ArcadeLocationMap)
                {
                    if (kvp.Value == btnNum) return kvp.Key;
                }
            }

            bool isGt3 = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase);
            if (isGt3)
            {
                switch (btnNum)
                {
                    case 1: return "BTN X";
                    case 2: return "BTN A";
                    case 3: return "BTN B";
                    case 4: return "BTN Y";
                    case 5: return "FUNKYSWITCH (LS)";
                    case 6: return "TOGGLE R (UP)";
                    case 7: return "TOGGLE L (UP)";
                    case 8: return "SHIFTER R";
                    case 9: return "BTN N (VIEW)";
                    case 10: return "SHIFTER L";
                    case 11: return "BTN P (MENU)";
                    case 12: return "TOGGLE L (DN)";
                    case 25: return "XBOX GUIDE";
                    default: return "None (Unassigned)";
                }
            }
            else
            {
                switch (btnNum)
                {
                    case 1: return "TOP-R INNER";
                    case 2: return "TOP-R OUTER";
                    case 3: return "TOP-L MID";
                    case 4: return "TOP-R MID";
                    case 5: return "APM SHIFTER R";
                    case 6: return "APM SHIFTER L";
                    case 7: return "MID-L (VIEW)";
                    case 8: return "MID-R (MENU)";
                    case 9: return "JOYSTICK (LS)";
                    case 10: return "FUNKYSWITCH (RS)";
                    case 11: return "LOWER-L BTN";
                    case 12: return "LOWER-R BTN";
                    case 13: return "TOP-L OUTER";
                    case 14: return "TOP-L INNER";
                    case 29: return "APM UPPER L";
                    case 30: return "APM UPPER R";
                    default: return "None (Unassigned)";
                }
            }
        }

        private void SyncSelectedLocationToDropdown()
        {
            if (_cboLocation == null) return;
            int btnNum = (int)_numSelectBtn.Value;
            string loc = FindLocationForBtn(btnNum);

            for (int i = 0; i < _cboLocation.Items.Count; i++)
            {
                string item = _cboLocation.Items[i].ToString();
                if (string.Equals(item, loc, StringComparison.OrdinalIgnoreCase))
                {
                    _cboLocation.SelectedIndex = i;
                    return;
                }
            }
            _cboLocation.SelectedIndex = _cboLocation.Items.Count - 1;
        }

        private void UpdateMappingsText()
        {
            Dictionary<string, string> map = _cfg.ArcadeButtonMap;
            if (map == null || map.Count == 0)
            {
                _txtActiveMappings.Text = "Defaults: Btn 1->A, Btn 2->B, Btn 3->X, Btn 4->Y, Btn 5->RB, Btn 6->LB, Btn 7->Back, Btn 8->Start, Btn 9->LS, Btn 10->RS.";
                return;
            }
            List<string> parts = new List<string>();
            for (int i = 1; i <= 32; i++)
            {
                string val;
                if (map.TryGetValue(i.ToString(), out val) && !string.IsNullOrEmpty(val) && !string.Equals(val, "None", StringComparison.OrdinalIgnoreCase))
                {
                    parts.Add(string.Format("Btn {0}->{1}", i, val));
                }
            }
            _txtActiveMappings.Text = parts.Count > 0
                ? "Active mappings: " + string.Join(", ", parts.ToArray())
                : "No mappings (all unassigned).";
        }

        private NumericUpDown AddNumRow(string labelText, int y, decimal minVal, decimal maxVal, decimal inc, int decimals, decimal initVal)
        {
            Label lbl = new Label
            {
                Text = labelText,
                Location = new Point(16, y + 2),
                Size = new Size(350, 20),
                ForeColor = Color.FromArgb(180, 190, 200),
                UseMnemonic = false
            };
            NumericUpDown num = new NumericUpDown
            {
                Location = new Point(380, y),
                Size = new Size(194, 22),
                Minimum = minVal,
                Maximum = maxVal,
                Increment = inc,
                DecimalPlaces = decimals,
                Value = Math.Max(minVal, Math.Min(maxVal, initVal)),
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(lbl);
            Controls.Add(num);
            return num;
        }

        private void ApplyUiToConfig()
        {
            _cfg.ArcadeSteeringSensitivity = (double)_numSteerSens.Value;
            _cfg.ArcadeAntiDeadzonePercent = (int)_numAntiDeadzone.Value;
            _cfg.ArcadeShakerGainPercent = (int)_numShakerGain.Value;
            _cfg.ArcadeShakerThrottleHum = _chkThrottleHum.Checked;
            _cfg.ArcadeInvertPedals = _chkInvertPedals.Checked;
            _cfg.ArcadeBridgeAutoStart = _chkAutoStart.Checked;
            ConfigManager.Save(_cfg);
        }

        private void RefreshLiveReadout()
        {
            ArcadeBridgeSnapshot s = ArcadeWheelBridge.GetSnapshot();
            bool vigemOk = s.ViGEmConnected || ArcadeWheelBridge.IsViGEmBusInstalled();
            int shakerIdx = ArcadeWheelBridge.FindBassShakerWaveOutIndex(_cfg);

            _btnToggle.Text = s.Running ? "Stop Bridge" : "Start Bridge";
            _btnToggle.BackColor = s.Running ? Color.FromArgb(18, 46, 32) : Color.FromArgb(24, 42, 52);
            _btnToggle.ForeColor = s.Running ? Color.FromArgb(0, 230, 118) : Color.FromArgb(0, 240, 255);

            int gasPct = s.ThrottleOut * 100 / 255;
            int brakePct = s.BrakeOut * 100 / 255;
            _lblLiveTop.Text = string.Format(
                "ViGEmBus: {0}   |   Wheel: {1}   |   Shaker: {2}\nSteer: {3}   |   Gas (RT): {4}/255 ({5}%)   |   Brake (LT): {6}/255 ({7}%)   |   Game Rumble L:{8} S:{9}",
                vigemOk ? "OK" : "MISSING",
                s.Running ? (s.FanatecFound ? s.FanatecName : "None") : "Idle",
                shakerIdx >= 0 ? "USB2.0 Ready" : "Not Found",
                s.SteerOut,
                s.ThrottleOut,
                gasPct,
                s.BrakeOut,
                brakePct,
                s.LargeMotor,
                s.SmallMotor);

            // Format physical and xbox button status
            uint rawBtns = s.RawButtons;
            ushort xBtns = s.MappedXButtons;

            List<string> physList = new List<string>();
            int singlePressed = 0;
            for (int b = 0; b < 32; b++)
            {
                if ((rawBtns & (1u << b)) != 0)
                {
                    physList.Add("Btn " + (b + 1));
                    singlePressed = b + 1;
                }
            }

            List<string> xboxList = new List<string>();
            if ((xBtns & 0x1000) != 0) xboxList.Add("A");
            if ((xBtns & 0x2000) != 0) xboxList.Add("B");
            if ((xBtns & 0x4000) != 0) xboxList.Add("X");
            if ((xBtns & 0x8000) != 0) xboxList.Add("Y");
            if ((xBtns & 0x0100) != 0) xboxList.Add("LB");
            if ((xBtns & 0x0200) != 0) xboxList.Add("RB");
            if ((xBtns & 0x0010) != 0) xboxList.Add("Start");
            if ((xBtns & 0x0020) != 0) xboxList.Add("Back");
            if ((xBtns & 0x0040) != 0) xboxList.Add("LS");
            if ((xBtns & 0x0080) != 0) xboxList.Add("RS");
            if ((xBtns & 0x0001) != 0) xboxList.Add("DpadUp");
            if ((xBtns & 0x0002) != 0) xboxList.Add("DpadDown");
            if ((xBtns & 0x0004) != 0) xboxList.Add("DpadLeft");
            if ((xBtns & 0x0008) != 0) xboxList.Add("DpadRight");
            if (s.ThrottleOut > 10) xboxList.Add(string.Format("RT Gas ({0}%)", gasPct));
            if (s.BrakeOut > 10) xboxList.Add(string.Format("LT Brake ({0}%)", brakePct));
            if (Math.Abs(s.ThumbRxOut) > 1500 || Math.Abs(s.ThumbRyOut) > 1500)
            {
                xboxList.Add(string.Format("Camera RS (X:{0}, Y:{1})", s.ThumbRxOut, s.ThumbRyOut));
            }

            string physStr = physList.Count > 0 ? string.Join(", ", physList.ToArray()) : "None";
            string xbStr = xboxList.Count > 0 ? string.Join(", ", xboxList.ToArray()) : "None";

            _lblLiveButtons.Text = string.Format("Wheel Buttons: [ {0} ]    -->    Xbox Pad Output: [ {1} ]", physStr, xbStr);
            _lblLiveButtons.ForeColor = physList.Count > 0 ? Color.FromArgb(0, 255, 128) : Color.FromArgb(139, 148, 158);

            if (singlePressed > 0 && singlePressed != _lastDetectedBtn)
            {
                _lastDetectedBtn = singlePressed;
                _numSelectBtn.Value = singlePressed;
                SyncSelectedMappingToDropdown();
                SyncSelectedLocationToDropdown();
                string curLoc = FindLocationForBtn(singlePressed);
                _lblDetectedPrompt.Text = string.Format("Detected Wheel Button {0} (Current HUD Location: [{1}])! Set action or location:", singlePressed, curLoc);
                _lblDetectedPrompt.ForeColor = Color.FromArgb(0, 240, 255);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_liveTimer != null)
            {
                _liveTimer.Stop();
                _liveTimer.Dispose();
            }
            base.OnFormClosing(e);
        }
    }
}
