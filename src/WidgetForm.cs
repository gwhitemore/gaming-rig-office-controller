using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace GamingRigController
{
    public class WidgetForm : Form
    {
        private const int WM_HOTKEY = 0x0312;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int HT_CAPTION = 0x2;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const int HOTKEY_TOGGLE_HUD = 9001;
        private const int HOTKEY_SWAP_PROFILE = 9002;

        private static readonly Color BgDark = Color.FromArgb(13, 17, 23);
        private static readonly Color MainBgLight = Color.FromArgb(52, 62, 78);
        private static readonly Color CardDark = Color.FromArgb(22, 27, 34);
        private static readonly Color BorderDark = Color.FromArgb(82, 96, 114);
        private static readonly Color TextPrimary = Color.FromArgb(230, 237, 243);
        private static readonly Color TextMuted = Color.FromArgb(139, 148, 158);
        private static readonly Color AccentCyan = Color.FromArgb(0, 240, 255);
        private static readonly Color AccentF1Red = Color.FromArgb(255, 30, 0);
        private static readonly Color AccentGreen = Color.FromArgb(0, 230, 118);
        private static readonly Color AccentAmber = Color.FromArgb(255, 179, 0);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private AppConfig _config;
        private StreamDeckBridge _bridge;
        private NotifyIcon _trayIcon;
        private ToolStripMenuItem _trayLockCursorItem;
        private System.Windows.Forms.Timer _refreshTimer;
        private System.Windows.Forms.Timer _cursorGuardTimer;
        private bool _startHidden;
        private bool _suppressEvents;

        private List<MonitorTargetInfo> _lastMonitors;
        private List<AudioEndpointInfo> _lastAudio;
        private HardwareStatus _lastHardware;
        private NanoleafStatus _lastNanoleaf;
        private SamsungTvStatus _lastTv;

        private string _lastActiveAudioName = "None";
        private bool _lastIsMainAudioActive = false;
        private bool _lastIsF1AudioActive = false;
        private bool _lastStageFound = false;
        private bool _lastIsAtmos = false;
        private bool _lastTonorAvailable = false;
        private bool _lastTonorMuted = false;
        private bool _lastUgreenAvailable = false;
        private bool _lastUgreenMuted = false;

        // UI Controls
        private Panel _headerPanel;
        private Label _lblActiveBadge;

        private Panel _cardMain;
        private Panel _cardMainStripe;
        private Label _lblMainTitle;
        private Label _lblMainSub;
        private Button _btnSaveMainSnap;

        private Panel _cardF1;
        private Panel _cardF1Stripe;
        private Label _lblF1Title;
        private Label _lblF1Sub;
        private Button _btnSaveF1Snap;

        private Panel _cardGalactic;
        private Panel _cardGalacticStripe;
        private Label _lblGalacticTitle;
        private Label _lblGalacticSub;
        private Button _btnSaveGalacticSnap;

        private Label _lblActiveAudio;
        private Button _btnAudioMain;
        private Button _btnWakeStage360;
        private bool _stage360Waking;
        private Button _btnAtmos;
        private Button _btnAudioF1;
        private Button _btnTonorMic;
        private Button _btnUgreenMic;
        private Label _lblShakerPill;

        private ComboBox _cmbTvIp;
        private Button _btnTvFind;
        private Button _btnTvPair;
        private Button _btnTvPower;
        private Label _lblTvStatus;
        private Button _btnTvVolDown;
        private Button _btnTvVolUp;
        private Button _btnTvMute;
        private ComboBox _cmbTvSource;
        private Button _btnTvSourceApply;
        private bool _tvScanning;

        private Label _lblFanatecPill;
        private Label _lblMon34;
        private Label _lblMon49;
        private Label _lblMonDell;
        private Label _lblMonStage;
        private Button _btnSimHub;
        private Button _btnFanatecApp;
        private Button _btnCrewChief;
        private Button _btnArcadeBridge;
        private CheckBox _chkLockCursor;
        private CheckBox _chkAutoSimApps;
        private CheckBox _chkAutoWheelBridge;
        private Button _btnWheelConfig;
        private Button _btnWheelHud;
        private Button _btnIflagFix;

        private ComboBox _cmbNanoleafIp;
        private Button _btnNanoleafFind;
        private Button _btnNanoleafPair;
        private Button _btnNanoleafPower;
        private Label _lblNanoleafStatus;
        private TrackBar _trackBrightness;
        private ComboBox _cmbNanoleafScene;
        private Button _btnNanoleafScene;
        private Button _btnNanoToPcSync;
        private ToolTip _ttNanoSync;
        private Button _btnPcRgbSwatch;
        private Button _btnApplyRgbUi;
        private Button _btnNanoleafApp;
        private bool _nanoleafScanning;
        private List<PcRgbInfo> _pcRgbProfiles;
        private int _pcRgbIndex;
        private PcRgbInfo _activePcRgb;
        private bool _uiTintedByPcRgb;
        private LightingSyncStatusSnapshot _lastLightingSync;

        private Label _lblDeckModeTag;
        private Button[] _deckButtons;

        private CheckBox _chkStartWindows;
        private Label _lblStatusBar;

        public WidgetForm(AppConfig config, bool startHidden, bool showWheelHudOnStart = false)
        {
            _config = config;
            _startHidden = startHidden;
            _lastMonitors = new List<MonitorTargetInfo>();
            _lastAudio = new List<AudioEndpointInfo>();
            _lastHardware = new HardwareStatus();
            _lastNanoleaf = new NanoleafStatus();
            _lastTv = new SamsungTvStatus();
            _pcRgbProfiles = new List<PcRgbInfo>();
            _lastLightingSync = new LightingSyncStatusSnapshot();

            InitializeWindow();
            BuildLayout();
            InitializeTray();

            if (showWheelHudOnStart)
            {
                System.Windows.Forms.Timer hudTimer = new System.Windows.Forms.Timer();
                hudTimer.Interval = 200;
                hudTimer.Tick += delegate
                {
                    hudTimer.Stop();
                    hudTimer.Dispose();
                    GalacticWheelHudForm.ShowHud(_config, this);
                };
                hudTimer.Start();
            }

            string err;
            _bridge = new StreamDeckBridge(_config.WebhookPort, HandleBridgeRoute, HandleBridgeImageRoute);
            if (!_bridge.Start(out err))
            {
                SetStatus("Webhook port busy: " + err);
            }

            MediaManager.Start();
            TabletManager.Initialize(_config, delegate (string msg) { SafeUi(delegate { SetStatus(msg); }); });

            _refreshTimer = new System.Windows.Forms.Timer();
            _refreshTimer.Interval = 4000;
            _refreshTimer.Tick += delegate { RefreshLiveState(false); };
            _refreshTimer.Start();

            _cursorGuardTimer = new System.Windows.Forms.Timer();
            _cursorGuardTimer.Interval = 35;
            _cursorGuardTimer.Tick += delegate { HardwareAndProcessManager.EnforceStage360CursorGuard(_config); };
            _cursorGuardTimer.Start();
        }

        private void InitializeWindow()
        {
            Text = "Gaming Rig Controller";
            Icon = CreateRigTrayIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(948, 616);
            BackColor = MainBgLight;
            ForeColor = TextPrimary;
            Font = UiFont(9f);
            ShowInTaskbar = false;
            TopMost = _config.AlwaysOnTop;
            DoubleBuffered = true;

            EnsureWindowVisibleOnActiveScreens(true);

            Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, ClientSize.Width, ClientSize.Height, 14, 14));

            if (_startHidden)
            {
                Opacity = 0.0;
            }
        }

        private void EnsureWindowVisibleOnActiveScreens(bool preferSavedPosition)
        {
            int targetX = preferSavedPosition ? _config.WindowX : Location.X;
            int targetY = preferSavedPosition ? _config.WindowY : Location.Y;

            bool hasCandidate = !preferSavedPosition || (_config.WindowX != -1 || _config.WindowY != -1);
            if (hasCandidate)
            {
                Rectangle titleBarRect = new Rectangle(targetX, targetY, ClientSize.Width, 44);
                Screen[] screens = Screen.AllScreens;
                for (int i = 0; i < screens.Length; i++)
                {
                    Rectangle intersect = Rectangle.Intersect(screens[i].WorkingArea, titleBarRect);
                    if (intersect.Width >= 80 && intersect.Height >= 20)
                    {
                        if (preferSavedPosition)
                        {
                            Location = new Point(targetX, targetY);
                        }
                        return;
                    }
                }
            }

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(
                Math.Max(wa.Left + 8, wa.Right - ClientSize.Width - 16),
                Math.Max(wa.Top + 8, wa.Bottom - ClientSize.Height - 16));
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RegisterHotKey(Handle, HOTKEY_TOGGLE_HUD, MOD_CONTROL | MOD_ALT, (uint)Keys.F12);
            RegisterHotKey(Handle, HOTKEY_SWAP_PROFILE, MOD_CONTROL | MOD_ALT, (uint)Keys.F11);

            _suppressEvents = true;
            _chkStartWindows.Checked = HardwareAndProcessManager.IsStartupEnabled();
            _suppressEvents = false;

            RefreshPcRgbState();
            RefreshLiveState(true);
            DetectStartupProfile();
            UpdateProfileVisuals();

            if (_config.NanoleafMasterSyncEnabled)
            {
                LightingSyncService.Start(_config, OnLightingSyncStatusChanged);
            }
            UpdateLightingSyncUi();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_startHidden)
            {
                _startHidden = false;
                Hide();
                Opacity = 1.0;
            }

            try
            {
                List<string> rescued;
                HardwareAndProcessManager.RescueWindowsOffGhostDisplay(out rescued);
            }
            catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(BorderDark, 1.5f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        private void BuildLayout()
        {
            // Header
            _headerPanel = new Panel();
            _headerPanel.Location = new Point(1, 1);
            _headerPanel.Size = new Size(ClientSize.Width - 2, 44);
            _headerPanel.BackColor = Color.FromArgb(18, 23, 30);
            _headerPanel.MouseDown += DragWindowMouseDown;
            Controls.Add(_headerPanel);

            Label lblTitle = new Label();
            lblTitle.Text = "GAMING RIG CONTROLLER";
            lblTitle.Font = UiFont(9.5f, FontStyle.Bold);
            lblTitle.ForeColor = Color.White;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(14, 4);
            lblTitle.Size = new Size(260, 20);
            lblTitle.MouseDown += DragWindowMouseDown;
            _headerPanel.Controls.Add(lblTitle);

            _lblActiveBadge = new Label();
            _lblActiveBadge.Text = "MODE: MAIN SCREEN ONLY";
            _lblActiveBadge.Font = UiFont(7.5f, FontStyle.Bold);
            _lblActiveBadge.ForeColor = AccentCyan;
            _lblActiveBadge.UseMnemonic = false;
            _lblActiveBadge.Location = new Point(14, 24);
            _lblActiveBadge.Size = new Size(340, 16);
            _lblActiveBadge.MouseDown += DragWindowMouseDown;
            _headerPanel.Controls.Add(_lblActiveBadge);

            Button btnTablet = MakeFlatButton("📱 Tablet", 664, 9, 80, 26, Color.FromArgb(24, 42, 52));
            btnTablet.Font = UiFont(7.8f, FontStyle.Bold);
            btnTablet.ForeColor = AccentCyan;
            btnTablet.FlatAppearance.BorderSize = 1;
            btnTablet.FlatAppearance.BorderColor = AccentCyan;
            btnTablet.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    TabletManager.SleepTablet();
                    SetStatus("Tablet: Sleep command sent.");
                }
                else
                {
                    TabletManager.ToggleTabletScreen();
                    SetStatus("Tablet: Screen toggle dispatched.");
                }
            };
            ToolTip ttTablet = new ToolTip();
            ttTablet.SetToolTip(btnTablet, "Left-click: Toggle Cockpit Tablet Screen (Wake / Sleep via ADB).\nRight-click: Put tablet screen to sleep immediately.");
            _headerPanel.Controls.Add(btnTablet);

            Button btnSettings = MakeFlatButton("Settings", 752, 9, 72, 26, Color.FromArgb(33, 38, 45));
            btnSettings.Font = UiFont(8f, FontStyle.Bold);
            btnSettings.Click += delegate
            {
                using (SettingsDialog dlg = new SettingsDialog(_config))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        TopMost = _config.AlwaysOnTop;
                        _suppressEvents = true;
                        if (_chkAutoSimApps != null) _chkAutoSimApps.Checked = _config.AutoManageSimApps;
                        if (_chkAutoWheelBridge != null) _chkAutoWheelBridge.Checked = _config.ArcadeBridgeAutoStart;
                        _suppressEvents = false;
                        if (_config.StartWithWindows)
                        {
                            string sm;
                            HardwareAndProcessManager.SetStartupEnabled(true, _config.StartMinimizedToTray, out sm);
                        }
                        RefreshLiveState(true);
                        if (LightingSyncService.IsRunning)
                        {
                            LightingSyncService.TriggerImmediatePoll();
                        }
                        SetStatus("Saved settings.");
                    }
                }
            };
            _headerPanel.Controls.Add(btnSettings);

            Button btnHide = MakeFlatButton("Tray", 830, 9, 56, 26, Color.FromArgb(33, 38, 45));
            btnHide.Font = UiFont(8f, FontStyle.Bold);
            btnHide.Click += delegate { MinimizeToTray(); };
            _headerPanel.Controls.Add(btnHide);

            Button btnClose = MakeFlatButton("X", 892, 9, 40, 26, Color.FromArgb(90, 24, 28));
            btnClose.Font = UiFont(8.5f, FontStyle.Bold);
            btnClose.ForeColor = Color.White;
            btnClose.Click += delegate { Close(); };
            _headerPanel.Controls.Add(btnClose);

            // LEFT COLUMN (x=12, w=456)
            // Section 1: Display & Master Modes
            Panel dispSection = CreateSectionPanel("DISPLAY & RIG MASTER MODES", 12, 52, 456, 200);

            _cardMain = new Panel();
            _cardMain.Location = new Point(8, 31);
            _cardMain.Size = new Size(440, 48);
            _cardMain.BackColor = CardDark;
            _cardMain.Cursor = Cursors.Hand;
            _cardMain.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileMain); };
            dispSection.Controls.Add(_cardMain);

            _cardMainStripe = new Panel();
            _cardMainStripe.Location = new Point(0, 0);
            _cardMainStripe.Size = new Size(4, 48);
            _cardMainStripe.BackColor = AccentCyan;
            _cardMain.Controls.Add(_cardMainStripe);

            _lblMainTitle = new Label();
            _lblMainTitle.Text = "MAIN SCREEN ONLY  (Desk / Destiny 2)";
            _lblMainTitle.Font = UiFont(9f, FontStyle.Bold);
            _lblMainTitle.UseMnemonic = false;
            _lblMainTitle.Location = new Point(12, 5);
            _lblMainTitle.Size = new Size(356, 20);
            _lblMainTitle.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileMain); };
            _cardMain.Controls.Add(_lblMainTitle);

            _lblMainSub = new Label();
            _lblMainSub.Text = "34\" LC34G55T 165Hz (Primary) + Stage 360 HDMI Audio";
            _lblMainSub.Font = UiFont(7.5f);
            _lblMainSub.ForeColor = TextMuted;
            _lblMainSub.UseMnemonic = false;
            _lblMainSub.Location = new Point(12, 25);
            _lblMainSub.Size = new Size(356, 18);
            _lblMainSub.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileMain); };
            _cardMain.Controls.Add(_lblMainSub);

            _btnSaveMainSnap = MakeFlatButton("Save", 372, 10, 60, 28, Color.FromArgb(33, 38, 45));
            _btnSaveMainSnap.Font = UiFont(8f);
            _btnSaveMainSnap.Click += delegate { CaptureSnapshot(ConfigManager.ProfileMain); };
            _cardMain.Controls.Add(_btnSaveMainSnap);

            _cardF1 = new Panel();
            _cardF1.Location = new Point(8, 85);
            _cardF1.Size = new Size(440, 48);
            _cardF1.BackColor = CardDark;
            _cardF1.Cursor = Cursors.Hand;
            _cardF1.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileF1); };
            dispSection.Controls.Add(_cardF1);

            _cardF1Stripe = new Panel();
            _cardF1Stripe.Location = new Point(0, 0);
            _cardF1Stripe.Size = new Size(4, 48);
            _cardF1Stripe.BackColor = BorderDark;
            _cardF1.Controls.Add(_cardF1Stripe);

            _lblF1Title = new Label();
            _lblF1Title.Text = "NEW F1 26  (F1 Sim Rig)";
            _lblF1Title.Font = UiFont(9f, FontStyle.Bold);
            _lblF1Title.UseMnemonic = false;
            _lblF1Title.Location = new Point(12, 5);
            _lblF1Title.Size = new Size(356, 20);
            _lblF1Title.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileF1); };
            _cardF1.Controls.Add(_lblF1Title);

            _lblF1Sub = new Label();
            _lblF1Sub.Text = "49\" C49RG9x 120Hz (Primary) + 24\" Dell HUD + S/PDIF";
            _lblF1Sub.Font = UiFont(7.5f);
            _lblF1Sub.ForeColor = TextMuted;
            _lblF1Sub.UseMnemonic = false;
            _lblF1Sub.Location = new Point(12, 25);
            _lblF1Sub.Size = new Size(356, 18);
            _lblF1Sub.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileF1); };
            _cardF1.Controls.Add(_lblF1Sub);

            _btnSaveF1Snap = MakeFlatButton("Save", 372, 10, 60, 28, Color.FromArgb(33, 38, 45));
            _btnSaveF1Snap.Font = UiFont(8f);
            _btnSaveF1Snap.Click += delegate { CaptureSnapshot(ConfigManager.ProfileF1); };
            _cardF1.Controls.Add(_btnSaveF1Snap);

            _cardGalactic = new Panel();
            _cardGalactic.Location = new Point(8, 139);
            _cardGalactic.Size = new Size(440, 48);
            _cardGalactic.BackColor = CardDark;
            _cardGalactic.Cursor = Cursors.Hand;
            _cardGalactic.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileGalactic); };
            dispSection.Controls.Add(_cardGalactic);

            _cardGalacticStripe = new Panel();
            _cardGalacticStripe.Location = new Point(0, 0);
            _cardGalacticStripe.Size = new Size(4, 48);
            _cardGalacticStripe.BackColor = BorderDark;
            _cardGalactic.Controls.Add(_cardGalacticStripe);

            _lblGalacticTitle = new Label();
            _lblGalacticTitle.Text = "GALACTIC RACER  (49\" + HUD + S/PDIF + Wheel->Pad)";
            _lblGalacticTitle.Font = UiFont(9f, FontStyle.Bold);
            _lblGalacticTitle.UseMnemonic = false;
            _lblGalacticTitle.Location = new Point(12, 5);
            _lblGalacticTitle.Size = new Size(298, 20);
            _lblGalacticTitle.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileGalactic); };
            _cardGalactic.Controls.Add(_lblGalacticTitle);

            _lblGalacticSub = new Label();
            _lblGalacticSub.Text = "49\" C49RG9x 120Hz (Primary) + 24\" Dell HUD + Wheel Bridge";
            _lblGalacticSub.Font = UiFont(7.5f);
            _lblGalacticSub.ForeColor = TextMuted;
            _lblGalacticSub.UseMnemonic = false;
            _lblGalacticSub.Location = new Point(12, 25);
            _lblGalacticSub.Size = new Size(298, 18);
            _lblGalacticSub.Click += delegate { ActivateMasterProfile(ConfigManager.ProfileGalactic); };
            _cardGalactic.Controls.Add(_lblGalacticSub);

            Button btnGalacticHud = MakeFlatButton("⚡ HUD", 314, 10, 56, 28, Color.FromArgb(28, 38, 22));
            btnGalacticHud.Font = UiFont(7.8f, FontStyle.Bold);
            btnGalacticHud.ForeColor = Color.FromArgb(255, 232, 31);
            btnGalacticHud.FlatAppearance.BorderSize = 1;
            btnGalacticHud.FlatAppearance.BorderColor = Color.FromArgb(255, 232, 31);
            btnGalacticHud.Click += delegate { GalacticWheelHudForm.ShowHud(_config, this); };
            _cardGalactic.Controls.Add(btnGalacticHud);

            _btnSaveGalacticSnap = MakeFlatButton("Save", 376, 10, 56, 28, Color.FromArgb(33, 38, 45));
            _btnSaveGalacticSnap.Font = UiFont(8f);
            _btnSaveGalacticSnap.Click += delegate { CaptureSnapshot(ConfigManager.ProfileGalactic); };
            _cardGalactic.Controls.Add(_btnSaveGalacticSnap);

            // Section 2: Audio, Spatial & Microphones
            Panel audioCard = CreateSectionPanel("AUDIO, DOLBY ATMOS & MICROPHONES", 12, 258, 456, 146);

            _lblActiveAudio = new Label();
            _lblActiveAudio.Text = "Default Output: Scanning...";
            _lblActiveAudio.Font = UiFont(8f, FontStyle.Bold);
            _lblActiveAudio.UseMnemonic = false;
            _lblActiveAudio.Location = new Point(10, 29);
            _lblActiveAudio.Size = new Size(436, 18);
            audioCard.Controls.Add(_lblActiveAudio);

            _btnAudioMain = MakeFlatButton("Stage 360", 10, 51, 104, 27, Color.FromArgb(33, 38, 45));
            _btnAudioMain.Font = UiFont(7.8f, FontStyle.Bold);
            _btnAudioMain.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    WakeStage360Quick();
                }
                else if (me.Button == MouseButtons.Left)
                {
                    SwitchAudioManual(ConfigManager.ProfileMain);
                }
            };
            audioCard.Controls.Add(_btnAudioMain);

            _btnWakeStage360 = MakeFlatButton("Wake H1", 120, 51, 86, 27, Color.FromArgb(24, 42, 52));
            _btnWakeStage360.Font = UiFont(7.6f, FontStyle.Bold);
            _btnWakeStage360.ForeColor = AccentCyan;
            _btnWakeStage360.FlatAppearance.BorderSize = 1;
            _btnWakeStage360.FlatAppearance.BorderColor = AccentCyan;
            _btnWakeStage360.Click += delegate { WakeStage360Quick(); };
            audioCard.Controls.Add(_btnWakeStage360);

            _btnAtmos = MakeFlatButton("Atmos: OFF", 212, 51, 108, 27, Color.FromArgb(33, 38, 45));
            _btnAtmos.Font = UiFont(7.8f, FontStyle.Bold);
            _btnAtmos.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    HardwareAndProcessManager.LaunchShellTarget("mmsys.cpl");
                }
                else if (me.Button == MouseButtons.Left)
                {
                    ToggleAtmosQuick();
                }
            };
            audioCard.Controls.Add(_btnAtmos);

            _btnAudioF1 = MakeFlatButton("SoundBlaster", 326, 51, 120, 27, Color.FromArgb(33, 38, 45));
            _btnAudioF1.Font = UiFont(7.6f, FontStyle.Bold);
            _btnAudioF1.Click += delegate { SwitchAudioManual(ConfigManager.ProfileF1); };
            audioCard.Controls.Add(_btnAudioF1);

            _btnTonorMic = MakeFlatButton("Tonor Mic: --", 10, 83, 214, 26, Color.FromArgb(33, 38, 45));
            _btnTonorMic.Font = UiFont(7.8f, FontStyle.Bold);
            _btnTonorMic.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    string mName;
                    if (AudioManager.SetDefaultMicByPattern(_config.DefaultMicPattern, out mName))
                    {
                        SetStatus("Default Mic -> " + mName);
                        RefreshAudioAndHardware();
                    }
                }
                else if (me.Button == MouseButtons.Left)
                {
                    ToggleTonorMicQuick();
                }
            };
            audioCard.Controls.Add(_btnTonorMic);

            _btnUgreenMic = MakeFlatButton("UGREEN Mic: --", 232, 83, 214, 26, Color.FromArgb(33, 38, 45));
            _btnUgreenMic.Font = UiFont(7.8f, FontStyle.Bold);
            _btnUgreenMic.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    string mName;
                    if (AudioManager.SetDefaultMicByPattern(_config.WebcamMicPattern, out mName))
                    {
                        SetStatus("Default Mic -> " + mName);
                        RefreshAudioAndHardware();
                    }
                }
                else if (me.Button == MouseButtons.Left)
                {
                    ToggleUgreenMicQuick();
                }
            };
            audioCard.Controls.Add(_btnUgreenMic);

            _lblShakerPill = new Label();
            _lblShakerPill.Text = "SHAKER USB2.0: CHECKING...";
            _lblShakerPill.Font = UiFont(7.6f, FontStyle.Bold);
            _lblShakerPill.TextAlign = ContentAlignment.MiddleLeft;
            _lblShakerPill.UseMnemonic = false;
            _lblShakerPill.Location = new Point(10, 115);
            _lblShakerPill.Size = new Size(436, 22);
            _lblShakerPill.BackColor = Color.FromArgb(20, 34, 28);
            _lblShakerPill.ForeColor = AccentGreen;
            audioCard.Controls.Add(_lblShakerPill);

            // Section 2B: Samsung SmartThings TV & HDMI-ARC Stage 360 Audio
            Panel tvCard = CreateSectionPanel("SAMSUNG SMARTTHINGS TV & STAGE 360 ARC", 12, 410, 456, 160);

            Label lblTv = new Label();
            lblTv.Text = "TV IP:";
            lblTv.Font = UiFont(8f);
            lblTv.UseMnemonic = false;
            lblTv.Location = new Point(10, 34);
            lblTv.Size = new Size(38, 18);
            lblTv.ForeColor = TextMuted;
            tvCard.Controls.Add(lblTv);

            _cmbTvIp = new ComboBox();
            _cmbTvIp.Location = new Point(50, 31);
            _cmbTvIp.Size = new Size(126, 24);
            _cmbTvIp.DropDownStyle = ComboBoxStyle.DropDown;
            _cmbTvIp.BackColor = BgDark;
            _cmbTvIp.ForeColor = TextPrimary;
            _cmbTvIp.FlatStyle = FlatStyle.Flat;
            PopulateTvIpList(_config.SamsungTvIp);
            _cmbTvIp.Leave += delegate
            {
                if (_suppressEvents) return;
                string ipText = _cmbTvIp.Text.Trim();
                if (!string.Equals(ipText, _config.SamsungTvIp ?? "", StringComparison.OrdinalIgnoreCase))
                {
                    _config.SamsungTvIp = ipText;
                    ConfigManager.Save(_config);
                    if (SamsungTvClient.IsConfigured(_config))
                    {
                        RefreshSamsungTvAsync();
                    }
                    else
                    {
                        UpdateSamsungTvUi();
                    }
                }
            };
            _cmbTvIp.SelectedIndexChanged += delegate
            {
                if (_suppressEvents) return;
                string ipText = _cmbTvIp.Text.Trim();
                if (!string.IsNullOrEmpty(ipText))
                {
                    _config.SamsungTvIp = ipText;
                    ConfigManager.Save(_config);
                    if (SamsungTvClient.IsConfigured(_config))
                    {
                        RefreshSamsungTvAsync();
                    }
                }
            };
            tvCard.Controls.Add(_cmbTvIp);

            _btnTvFind = MakeFlatButton("Search", 182, 30, 64, 25, Color.FromArgb(24, 42, 52));
            _btnTvFind.Font = UiFont(7.8f, FontStyle.Bold);
            _btnTvFind.ForeColor = AccentCyan;
            _btnTvFind.FlatAppearance.BorderSize = 1;
            _btnTvFind.FlatAppearance.BorderColor = AccentCyan;
            _btnTvFind.Click += delegate { ScanForSamsungTv(); };
            tvCard.Controls.Add(_btnTvFind);

            _btnTvPair = MakeFlatButton("Pair", 252, 30, 54, 25, Color.FromArgb(33, 38, 45));
            _btnTvPair.Font = UiFont(7.8f, FontStyle.Bold);
            _btnTvPair.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    OpenSamsungTvSetupDialog();
                }
                else if (me.Button == MouseButtons.Left)
                {
                    PairSamsungTv();
                }
            };
            tvCard.Controls.Add(_btnTvPair);

            _btnTvPower = MakeFlatButton("Power", 312, 30, 64, 25, Color.FromArgb(33, 38, 45));
            _btnTvPower.Font = UiFont(7.8f, FontStyle.Bold);
            _btnTvPower.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    ForceTvPowerOnQuick();
                }
                else if (me.Button == MouseButtons.Left)
                {
                    ToggleTvPower();
                }
            };
            ToolTip ttTvPower = new ToolTip();
            ttTvPower.SetToolTip(_btnTvPower, "Left-click: Toggle TV Power (Wake-on-LAN if off).\nRight-click: Force TV Turn ON (Wake-on-LAN).");
            tvCard.Controls.Add(_btnTvPower);

            _lblTvStatus = new Label();
            _lblTvStatus.Text = "Checking...";
            _lblTvStatus.Font = UiFont(7.6f);
            _lblTvStatus.ForeColor = TextMuted;
            _lblTvStatus.TextAlign = ContentAlignment.MiddleRight;
            _lblTvStatus.UseMnemonic = false;
            _lblTvStatus.Location = new Point(380, 32);
            _lblTvStatus.Size = new Size(66, 20);
            tvCard.Controls.Add(_lblTvStatus);

            Label lblTvOut = new Label();
            lblTvOut.Text = "Output:";
            lblTvOut.Font = UiFont(8f, FontStyle.Bold);
            lblTvOut.ForeColor = TextPrimary;
            lblTvOut.UseMnemonic = false;
            lblTvOut.Location = new Point(10, 66);
            lblTvOut.Size = new Size(48, 18);
            tvCard.Controls.Add(lblTvOut);

            _cmbTvSource = new ComboBox();
            _cmbTvSource.Location = new Point(60, 63);
            _cmbTvSource.Size = new Size(296, 24);
            _cmbTvSource.Font = UiFont(8.2f);
            _cmbTvSource.DropDownWidth = 310;
            _cmbTvSource.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbTvSource.BackColor = Color.FromArgb(33, 38, 45);
            _cmbTvSource.ForeColor = TextPrimary;
            _cmbTvSource.FlatStyle = FlatStyle.Flat;
            _cmbTvSource.Items.AddRange(new object[]
            {
                "Cycle HDMI (Sky / FireTV / ARC)",
                "TV Speaker (Auto Select)",
                "Receiver HDMI-ARC (Auto Select)",
                "Sound Output Menu (TV Speaker / ARC)",
                "Stage 360 + Cycle TV HDMI",
                "Source Menu Bar"
            });
            string savedTvSrc = string.IsNullOrEmpty(_config.SamsungTvDefaultSource) ? "Cycle HDMI (Sky / FireTV / ARC)" : _config.SamsungTvDefaultSource;
            if (string.Equals(savedTvSrc, "TV Speaker <-> ARC (Auto Toggle)", StringComparison.OrdinalIgnoreCase))
            {
                savedTvSrc = "TV Speaker (Auto Select)";
            }
            if (_cmbTvSource.Items.Contains(savedTvSrc))
            {
                _cmbTvSource.SelectedItem = savedTvSrc;
            }
            else
            {
                _cmbTvSource.SelectedIndex = 0;
            }
            tvCard.Controls.Add(_cmbTvSource);

            _btnTvSourceApply = MakeFlatButton("Apply", 362, 61, 84, 27, Color.FromArgb(24, 52, 66));
            _btnTvSourceApply.Font = UiFont(8.2f, FontStyle.Bold);
            _btnTvSourceApply.ForeColor = AccentCyan;
            _btnTvSourceApply.FlatAppearance.BorderSize = 1;
            _btnTvSourceApply.FlatAppearance.BorderColor = AccentCyan;
            _btnTvSourceApply.Click += delegate { ApplyTvSelectedSource(); };
            tvCard.Controls.Add(_btnTvSourceApply);

            Button btnCycleHdmi = MakeFlatButton("Sky / FireTV HDMI", 10, 94, 138, 27, Color.FromArgb(24, 52, 66));
            btnCycleHdmi.Font = UiFont(8f, FontStyle.Bold);
            btnCycleHdmi.ForeColor = AccentCyan;
            btnCycleHdmi.FlatAppearance.BorderSize = 1;
            btnCycleHdmi.FlatAppearance.BorderColor = AccentCyan;
            btnCycleHdmi.Click += delegate { SendTvActionQuick("Cycle HDMI (Sky / FireTV / ARC)"); };
            tvCard.Controls.Add(btnCycleHdmi);

            Button btnTvSpeaker = MakeFlatButton("TV Speaker", 154, 94, 86, 27, Color.FromArgb(33, 38, 45));
            btnTvSpeaker.Font = UiFont(7.8f, FontStyle.Bold);
            btnTvSpeaker.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    SendTvActionQuick("Sound Output Menu (TV Speaker / ARC)");
                }
                else if (me.Button == MouseButtons.Left)
                {
                    SendTvActionQuick("TV Speaker (Auto Select)");
                }
            };
            tvCard.Controls.Add(btnTvSpeaker);

            Button btnArcOut = MakeFlatButton("ARC Soundbar", 246, 94, 94, 27, Color.FromArgb(33, 38, 45));
            btnArcOut.Font = UiFont(7.8f, FontStyle.Bold);
            btnArcOut.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    SendTvActionQuick("Sound Output Menu (TV Speaker / ARC)");
                }
                else if (me.Button == MouseButtons.Left)
                {
                    SendTvActionQuick("Receiver HDMI-ARC (Auto Select)");
                }
            };
            tvCard.Controls.Add(btnArcOut);

            _btnTvVolDown = MakeFlatButton("Vol -", 346, 94, 48, 27, Color.FromArgb(33, 38, 45));
            _btnTvVolDown.Font = UiFont(7.8f, FontStyle.Bold);
            _btnTvVolDown.Click += delegate { StepTvVolume(false); };
            tvCard.Controls.Add(_btnTvVolDown);

            _btnTvVolUp = MakeFlatButton("Vol +", 398, 94, 48, 27, Color.FromArgb(33, 38, 45));
            _btnTvVolUp.Font = UiFont(7.8f, FontStyle.Bold);
            _btnTvVolUp.Click += delegate { StepTvVolume(true); };
            tvCard.Controls.Add(_btnTvVolUp);

            _btnTvMute = MakeFlatButton("Mute", 10, 126, 62, 26, Color.FromArgb(33, 38, 45));
            _btnTvMute.Font = UiFont(7.8f, FontStyle.Bold);
            _btnTvMute.Click += delegate { ToggleTvMute(); };
            tvCard.Controls.Add(_btnTvMute);

            Button btnTvSrc = MakeFlatButton("TV Source", 78, 126, 80, 26, Color.FromArgb(33, 38, 45));
            btnTvSrc.Font = UiFont(7.6f, FontStyle.Bold);
            btnTvSrc.Click += delegate { SendTvKeyQuick("KEY_SOURCE", "Source Bar"); };
            tvCard.Controls.Add(btnTvSrc);

            Button btnTvLeft = MakeFlatButton("< Left", 164, 126, 64, 26, Color.FromArgb(33, 38, 45));
            btnTvLeft.Font = UiFont(7.6f, FontStyle.Bold);
            btnTvLeft.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    SendTvKeyQuick("KEY_UP", "Up");
                }
                else if (me.Button == MouseButtons.Left)
                {
                    SendTvKeyQuick("KEY_LEFT", "Left");
                }
            };
            tvCard.Controls.Add(btnTvLeft);

            Button btnTvEnter = MakeFlatButton("OK / Select", 234, 126, 84, 26, Color.FromArgb(33, 38, 45));
            btnTvEnter.Font = UiFont(7.6f, FontStyle.Bold);
            btnTvEnter.Click += delegate { SendTvKeyQuick("KEY_ENTER", "OK"); };
            tvCard.Controls.Add(btnTvEnter);

            Button btnTvRight = MakeFlatButton("Right >", 324, 126, 64, 26, Color.FromArgb(33, 38, 45));
            btnTvRight.Font = UiFont(7.6f, FontStyle.Bold);
            btnTvRight.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    SendTvKeyQuick("KEY_DOWN", "Down");
                }
                else if (me.Button == MouseButtons.Left)
                {
                    SendTvKeyQuick("KEY_RIGHT", "Right");
                }
            };
            tvCard.Controls.Add(btnTvRight);

            Button btnTvExit = MakeFlatButton("Exit", 394, 126, 52, 26, Color.FromArgb(33, 38, 45));
            btnTvExit.Font = UiFont(7.6f, FontStyle.Bold);
            btnTvExit.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    SendTvKeyQuick("KEY_RETURN", "Back");
                }
                else if (me.Button == MouseButtons.Left)
                {
                    SendTvKeyQuick("KEY_EXIT", "Exit");
                }
            };
            tvCard.Controls.Add(btnTvExit);

            // RIGHT COLUMN (x=480, w=456)
            // Section 3: Connections & Hardware Status
            Panel connCard = CreateSectionPanel("CONNECTIONS, SIM GEAR & APPS", 480, 52, 456, 96);

            _lblFanatecPill = new Label();
            _lblFanatecPill.Text = "FANATEC USB: CHECKING";
            _lblFanatecPill.Font = UiFont(7.4f, FontStyle.Bold);
            _lblFanatecPill.TextAlign = ContentAlignment.MiddleCenter;
            _lblFanatecPill.UseMnemonic = false;
            _lblFanatecPill.Location = new Point(10, 31);
            _lblFanatecPill.Size = new Size(164, 24);
            _lblFanatecPill.BackColor = Color.FromArgb(33, 38, 45);
            connCard.Controls.Add(_lblFanatecPill);

            _lblMon34 = MakeMonitorBadge("34\" G55", 180, 31, 64);
            _lblMon49 = MakeMonitorBadge("49\" RG9", 248, 31, 64);
            _lblMonDell = MakeMonitorBadge("DELL 24", 316, 31, 64);
            _lblMonStage = MakeMonitorBadge("S360", 384, 31, 62);
            _lblMonStage.Cursor = Cursors.Hand;
            _lblMonStage.Click += delegate { WakeStage360Quick(); };
            connCard.Controls.AddRange(new Control[] { _lblMon34, _lblMon49, _lblMonDell, _lblMonStage });

            _chkLockCursor = new CheckBox();
            _chkLockCursor.Text = "Lock cursor off S360";
            _chkLockCursor.Font = UiFont(7.8f);
            _chkLockCursor.ForeColor = TextMuted;
            _chkLockCursor.Checked = _config.LockCursorOffStage360;
            _chkLockCursor.Location = new Point(10, 63);
            _chkLockCursor.Size = new Size(148, 22);
            _chkLockCursor.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _config.LockCursorOffStage360 = _chkLockCursor.Checked;
                if (_trayLockCursorItem != null) _trayLockCursorItem.Checked = _chkLockCursor.Checked;
                ConfigManager.Save(_config);
                if (_chkLockCursor.Checked)
                {
                    List<string> rescued;
                    int n = HardwareAndProcessManager.RescueWindowsOffGhostDisplay(out rescued);
                    if (n > 0)
                    {
                        SetStatus(string.Format("Rescued {0} window(s) off S360 ghost display to main screen.", n));
                    }
                }
            };
            _chkLockCursor.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    List<string> rescued;
                    int n = HardwareAndProcessManager.RescueWindowsOffGhostDisplay(out rescued);
                    SetStatus(n > 0
                        ? string.Format("Rescued {0} window(s) off S360: {1}", n, string.Join(", ", rescued.ToArray()))
                        : "No windows stranded on S360 ghost display.");
                }
            };
            ToolTip ttLockCursor = new ToolTip();
            ttLockCursor.SetToolTip(_chkLockCursor, "Left-click: Lock cursor from entering S360 audio ghost screen.\nRight-click: Rescue any windows (Chrome, Wheel HUD) stranded on S360 back to main display!");
            connCard.Controls.Add(_chkLockCursor);

            Button btnBluetooth = MakeFlatButton("Bluetooth", 164, 61, 64, 25, Color.FromArgb(33, 38, 45));
            btnBluetooth.Font = UiFont(7.6f);
            btnBluetooth.Click += delegate { HardwareAndProcessManager.LaunchShellTarget("ms-settings:bluetooth"); };
            connCard.Controls.Add(btnBluetooth);

            Button btnJoy = MakeFlatButton("Joy.cpl", 232, 61, 54, 25, Color.FromArgb(33, 38, 45));
            btnJoy.Font = UiFont(7.6f);
            btnJoy.Click += delegate { HardwareAndProcessManager.LaunchShellTarget("joy.cpl"); };
            connCard.Controls.Add(btnJoy);

            _btnIflagFix = MakeFlatButton("iFlag Fix", 290, 61, 88, 25, Color.FromArgb(33, 38, 45));
            _btnIflagFix.Font = UiFont(7.6f, FontStyle.Bold);
            _btnIflagFix.FlatAppearance.BorderSize = 1;
            _btnIflagFix.FlatAppearance.BorderColor = BorderDark;
            ToolTip ttIflag = new ToolTip();
            ttIflag.SetToolTip(_btnIflagFix, "Left-click: Disable iFlag Game Controller interfaces (prevents F1 joystick popups while keeping SimHub LEDs active).\nRight-click: Re-enable.");
            _btnIflagFix.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Left)
                {
                    string msg;
                    bool ok = HardwareAndProcessManager.SetIflagControllersDisabled(true, out msg);
                    UpdateIflagButtonState();
                    SetStatus(msg);
                }
                else if (me.Button == MouseButtons.Right)
                {
                    DialogResult res = MessageBox.Show(this,
                        "Re-enable iFlag USB Game Controller interfaces?\n\n(Games will detect them as unmapped joysticks again until fixed).",
                        "iFlag Game Controllers",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);
                    if (res == DialogResult.Yes)
                    {
                        string msg;
                        bool ok = HardwareAndProcessManager.SetIflagControllersDisabled(false, out msg);
                        UpdateIflagButtonState();
                        SetStatus(msg);
                    }
                }
            };
            connCard.Controls.Add(_btnIflagFix);

            Button btnRefresh = MakeFlatButton("Refresh", 382, 61, 64, 25, Color.FromArgb(33, 38, 45));
            btnRefresh.Font = UiFont(7.6f);
            btnRefresh.Click += delegate { RefreshLiveState(true); SetStatus("Refreshed hardware, TV & Nanoleaf."); };
            connCard.Controls.Add(btnRefresh);

            // Section 4: Automated App Launches
            Panel appsCard = CreateSectionPanel("AUTOMATED APP LAUNCHES", 480, 156, 456, 98);

            _btnSimHub = MakeFlatButton("SimHub", 10, 31, 94, 28, Color.FromArgb(33, 38, 45));
            _btnSimHub.Font = UiFont(7.8f, FontStyle.Bold);
            _btnSimHub.Click += delegate
            {
                SetStatus(HardwareAndProcessManager.ToggleSimApp("simhub", _config));
                RefreshAudioAndHardware();
            };
            appsCard.Controls.Add(_btnSimHub);

            _btnFanatecApp = MakeFlatButton("Fanatec", 110, 31, 94, 28, Color.FromArgb(33, 38, 45));
            _btnFanatecApp.Font = UiFont(7.8f, FontStyle.Bold);
            _btnFanatecApp.Click += delegate
            {
                SetStatus(HardwareAndProcessManager.ToggleSimApp("fanatec", _config));
                RefreshAudioAndHardware();
            };
            appsCard.Controls.Add(_btnFanatecApp);

            _btnCrewChief = MakeFlatButton("CrewChief", 210, 31, 102, 28, Color.FromArgb(33, 38, 45));
            _btnCrewChief.Font = UiFont(7.8f, FontStyle.Bold);
            _btnCrewChief.Click += delegate
            {
                SetStatus(HardwareAndProcessManager.ToggleSimApp("crewchief", _config));
                RefreshAudioAndHardware();
            };
            appsCard.Controls.Add(_btnCrewChief);

            _btnArcadeBridge = MakeFlatButton("Xbox 360 Emu", 318, 31, 128, 28, Color.FromArgb(24, 42, 52));
            _btnArcadeBridge.Font = UiFont(7.8f, FontStyle.Bold);
            _btnArcadeBridge.ForeColor = AccentCyan;
            _btnArcadeBridge.FlatAppearance.BorderSize = 1;
            _btnArcadeBridge.FlatAppearance.BorderColor = AccentCyan;
            _btnArcadeBridge.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    OpenArcadeWheelDialog();
                }
                else if (me.Button == MouseButtons.Left)
                {
                    ToggleArcadeBridgeQuick();
                }
            };
            appsCard.Controls.Add(_btnArcadeBridge);

            _chkAutoSimApps = new CheckBox();
            _chkAutoSimApps.Text = "Auto Sim Apps";
            _chkAutoSimApps.Font = UiFont(7.8f);
            _chkAutoSimApps.ForeColor = TextMuted;
            _chkAutoSimApps.Checked = _config.AutoManageSimApps;
            _chkAutoSimApps.Location = new Point(10, 66);
            _chkAutoSimApps.Size = new Size(142, 22);
            _chkAutoSimApps.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _config.AutoManageSimApps = _chkAutoSimApps.Checked;
                ConfigManager.Save(_config);
                SetStatus(_chkAutoSimApps.Checked
                    ? "Auto-launch SimHub, FanaLab & CrewChief enabled."
                    : "Auto-launch SimHub, FanaLab & CrewChief disabled.");
            };
            appsCard.Controls.Add(_chkAutoSimApps);

            _chkAutoWheelBridge = new CheckBox();
            _chkAutoWheelBridge.Text = "Auto Wheel->Pad";
            _chkAutoWheelBridge.Font = UiFont(7.8f);
            _chkAutoWheelBridge.ForeColor = TextMuted;
            _chkAutoWheelBridge.Checked = _config.ArcadeBridgeAutoStart;
            _chkAutoWheelBridge.Location = new Point(158, 66);
            _chkAutoWheelBridge.Size = new Size(154, 22);
            _chkAutoWheelBridge.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _config.ArcadeBridgeAutoStart = _chkAutoWheelBridge.Checked;
                ConfigManager.Save(_config);
                SetStatus(_chkAutoWheelBridge.Checked
                    ? "Auto-start Galactic Wheel -> Pad bridge enabled."
                    : "Auto-start Galactic Wheel -> Pad bridge disabled.");
            };
            appsCard.Controls.Add(_chkAutoWheelBridge);

            _btnWheelConfig = MakeFlatButton("Config", 318, 64, 58, 25, Color.FromArgb(33, 38, 45));
            _btnWheelConfig.Font = UiFont(7.8f, FontStyle.Bold);
            _btnWheelConfig.ForeColor = AccentCyan;
            _btnWheelConfig.Click += delegate { OpenArcadeWheelDialog(); };
            appsCard.Controls.Add(_btnWheelConfig);

            _btnWheelHud = MakeFlatButton("Wheel HUD", 380, 64, 66, 25, Color.FromArgb(28, 36, 20));
            _btnWheelHud.Font = UiFont(7.6f, FontStyle.Bold);
            _btnWheelHud.ForeColor = Color.FromArgb(255, 232, 31);
            _btnWheelHud.FlatAppearance.BorderSize = 1;
            _btnWheelHud.FlatAppearance.BorderColor = Color.FromArgb(255, 232, 31);
            _btnWheelHud.Click += delegate { GalacticWheelHudForm.ShowHud(_config, this); };
            appsCard.Controls.Add(_btnWheelHud);

            // Section 5: Nanoleaf & PC RGB Sync
            Panel nanoCard = CreateSectionPanel("NANOLEAF & PC RGB COLOR SYNC", 480, 262, 456, 132);

            Label lblIp = new Label();
            lblIp.Text = "IP:";
            lblIp.UseMnemonic = false;
            lblIp.Location = new Point(10, 34);
            lblIp.Size = new Size(24, 18);
            lblIp.ForeColor = TextMuted;
            nanoCard.Controls.Add(lblIp);

            _cmbNanoleafIp = new ComboBox();
            _cmbNanoleafIp.Location = new Point(36, 31);
            _cmbNanoleafIp.Size = new Size(124, 24);
            _cmbNanoleafIp.DropDownStyle = ComboBoxStyle.DropDown;
            _cmbNanoleafIp.BackColor = BgDark;
            _cmbNanoleafIp.ForeColor = TextPrimary;
            _cmbNanoleafIp.FlatStyle = FlatStyle.Flat;
            PopulateNanoleafIpList(_config.NanoleafIp);
            _cmbNanoleafIp.Leave += delegate
            {
                if (_suppressEvents) return;
                string ipText = _cmbNanoleafIp.Text.Trim();
                if (!string.Equals(ipText, _config.NanoleafIp ?? "", StringComparison.OrdinalIgnoreCase))
                {
                    _config.NanoleafIp = ipText;
                    ConfigManager.Save(_config);
                    if (NanoleafClient.IsConfigured(_config))
                    {
                        RefreshNanoleafAsync();
                    }
                }
            };
            _cmbNanoleafIp.SelectedIndexChanged += delegate
            {
                if (_suppressEvents) return;
                string ipText = _cmbNanoleafIp.Text.Trim();
                if (!string.IsNullOrEmpty(ipText))
                {
                    _config.NanoleafIp = ipText;
                    ConfigManager.Save(_config);
                    if (NanoleafClient.IsConfigured(_config))
                    {
                        RefreshNanoleafAsync();
                    }
                }
            };
            nanoCard.Controls.Add(_cmbNanoleafIp);

            _btnNanoleafFind = MakeFlatButton("Search", 166, 30, 64, 25, Color.FromArgb(24, 42, 52));
            _btnNanoleafFind.Font = UiFont(7.8f, FontStyle.Bold);
            _btnNanoleafFind.ForeColor = AccentCyan;
            _btnNanoleafFind.FlatAppearance.BorderSize = 1;
            _btnNanoleafFind.FlatAppearance.BorderColor = AccentCyan;
            _btnNanoleafFind.Click += delegate { ScanForNanoleaf(); };
            nanoCard.Controls.Add(_btnNanoleafFind);

            _btnNanoleafPair = MakeFlatButton("Pair", 236, 30, 54, 25, Color.FromArgb(33, 38, 45));
            _btnNanoleafPair.Font = UiFont(7.8f, FontStyle.Bold);
            _btnNanoleafPair.Click += delegate { PairNanoleaf(); };
            nanoCard.Controls.Add(_btnNanoleafPair);

            _btnNanoleafPower = MakeFlatButton("Power: --", 296, 30, 88, 25, Color.FromArgb(33, 38, 45));
            _btnNanoleafPower.Font = UiFont(7.6f, FontStyle.Bold);
            _btnNanoleafPower.Click += delegate { ToggleNanoleafPower(); };
            nanoCard.Controls.Add(_btnNanoleafPower);

            _lblNanoleafStatus = new Label();
            _lblNanoleafStatus.Text = "Unpaired";
            _lblNanoleafStatus.Font = UiFont(7.6f);
            _lblNanoleafStatus.ForeColor = TextMuted;
            _lblNanoleafStatus.TextAlign = ContentAlignment.MiddleRight;
            _lblNanoleafStatus.UseMnemonic = false;
            _lblNanoleafStatus.Location = new Point(388, 32);
            _lblNanoleafStatus.Size = new Size(58, 20);
            nanoCard.Controls.Add(_lblNanoleafStatus);

            Label lblBri = new Label();
            lblBri.Text = "Bri:";
            lblBri.UseMnemonic = false;
            lblBri.Location = new Point(10, 65);
            lblBri.Size = new Size(30, 18);
            lblBri.ForeColor = TextMuted;
            nanoCard.Controls.Add(lblBri);

            _trackBrightness = new TrackBar();
            _trackBrightness.AutoSize = false;
            _trackBrightness.Location = new Point(42, 62);
            _trackBrightness.Size = new Size(138, 24);
            _trackBrightness.Minimum = 0;
            _trackBrightness.Maximum = 100;
            _trackBrightness.TickStyle = TickStyle.None;
            _trackBrightness.Value = 100;
            _trackBrightness.MouseUp += delegate
            {
                NanoleafClient.SetBrightnessAsync(_config, _trackBrightness.Value, delegate(bool ok, string msg)
                {
                    if (ok) LightingSyncService.TriggerImmediatePoll();
                    SafeUi(delegate { SetStatus(ok ? string.Format("Nanoleaf brightness {0}%.", _trackBrightness.Value) : "Nanoleaf: " + msg); });
                });
            };
            nanoCard.Controls.Add(_trackBrightness);

            _cmbNanoleafScene = new ComboBox();
            _cmbNanoleafScene.Location = new Point(186, 63);
            _cmbNanoleafScene.Size = new Size(188, 24);
            _cmbNanoleafScene.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbNanoleafScene.BackColor = Color.FromArgb(33, 38, 45);
            _cmbNanoleafScene.ForeColor = TextPrimary;
            nanoCard.Controls.Add(_cmbNanoleafScene);

            _btnNanoleafScene = MakeFlatButton("Scene", 380, 62, 66, 25, Color.FromArgb(33, 38, 45));
            _btnNanoleafScene.Font = UiFont(7.8f, FontStyle.Bold);
            _btnNanoleafScene.Click += delegate
            {
                string scene = Convert.ToString(_cmbNanoleafScene.SelectedItem);
                if (!string.IsNullOrEmpty(scene))
                {
                    NanoleafClient.SetEffectAsync(_config, scene, delegate(bool ok, string msg)
                    {
                        if (ok) LightingSyncService.TriggerImmediatePoll();
                        SafeUi(delegate { SetStatus(ok ? "Nanoleaf scene: " + scene : "Nanoleaf: " + msg); });
                    });
                }
            };
            nanoCard.Controls.Add(_btnNanoleafScene);

            _btnNanoToPcSync = MakeFlatButton("NL -> PC Sync: OFF", 10, 95, 178, 27, Color.FromArgb(24, 42, 52));
            _btnNanoToPcSync.Font = UiFont(7.6f, FontStyle.Bold);
            _btnNanoToPcSync.ForeColor = AccentCyan;
            _btnNanoToPcSync.FlatAppearance.BorderSize = 1;
            _btnNanoToPcSync.FlatAppearance.BorderColor = AccentCyan;
            _btnNanoToPcSync.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    RescanOpenRgbDevices();
                }
                else if (me.Button == MouseButtons.Left)
                {
                    ToggleNanoleafMasterSync();
                }
            };
            _ttNanoSync = new ToolTip();
            _ttNanoSync.SetToolTip(_btnNanoToPcSync, "Left-click: Toggle Nanoleaf Master -> OpenRGB smooth gradient sync (PC RGB + Razer).\nRight-click: Rescan OpenRGB devices / launch OpenRGB server.");
            nanoCard.Controls.Add(_btnNanoToPcSync);

            _btnPcRgbSwatch = MakeFlatButton("PC -> NL", 194, 95, 86, 27, Color.FromArgb(33, 38, 45));
            _btnPcRgbSwatch.Font = UiFont(7.5f, FontStyle.Bold);
            _btnPcRgbSwatch.FlatAppearance.BorderSize = 1;
            _btnPcRgbSwatch.FlatAppearance.BorderColor = BorderDark;
            _btnPcRgbSwatch.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Right)
                {
                    PickCustomPcRgbColor();
                }
                else if (me.Button == MouseButtons.Left)
                {
                    SyncPcRgbToNanoleaf();
                }
            };
            _ttNanoSync.SetToolTip(_btnPcRgbSwatch, "Reverse sync: Left-click pushes PC/Custom color -> Nanoleaf.\nRight-click picks a custom color.");
            nanoCard.Controls.Add(_btnPcRgbSwatch);

            _btnApplyRgbUi = MakeFlatButton("Tint UI", 286, 95, 66, 27, Color.FromArgb(33, 38, 45));
            _btnApplyRgbUi.Font = UiFont(7.5f, FontStyle.Bold);
            _btnApplyRgbUi.Click += delegate
            {
                _uiTintedByPcRgb = !_uiTintedByPcRgb;
                UpdateProfileVisuals();
                UpdatePcRgbUi();
                UpdateLightingSyncUi();
                SetStatus(_uiTintedByPcRgb
                    ? "UI accent tinted to active RGB theme."
                    : "UI tint reset to mode default.");
            };
            nanoCard.Controls.Add(_btnApplyRgbUi);

            _btnNanoleafApp = MakeFlatButton("Pegboard", 358, 95, 88, 27, Color.FromArgb(33, 38, 45));
            _btnNanoleafApp.Font = UiFont(7.5f, FontStyle.Bold);
            _btnNanoleafApp.ForeColor = AccentCyan;
            _btnNanoleafApp.FlatAppearance.BorderSize = 1;
            _btnNanoleafApp.FlatAppearance.BorderColor = BorderDark;
            _btnNanoleafApp.Click += delegate
            {
                SetStatus(HardwareAndProcessManager.LaunchOrFocusSimApp("nanoleaf", _config));
            };
            _ttNanoSync.SetToolTip(_btnNanoleafApp, "Launch or focus Nanoleaf Desktop (Pegboard) app to add/manage scenes.");
            nanoCard.Controls.Add(_btnNanoleafApp);

            _btnNanoToPcSync.BringToFront();
            _btnPcRgbSwatch.BringToFront();
            _btnApplyRgbUi.BringToFront();
            _btnNanoleafApp.BringToFront();

            // Section 6: Stream Deck Grid
            Panel deckCard = CreateSectionPanel("STREAM DECK MACROS (RIGHT-CLICK TO EDIT)", 480, 402, 456, 168);

            _lblDeckModeTag = new Label();
            _lblDeckModeTag.Text = "DESK DECK";
            _lblDeckModeTag.Font = UiFont(7.6f, FontStyle.Bold);
            _lblDeckModeTag.ForeColor = AccentCyan;
            _lblDeckModeTag.BackColor = Color.FromArgb(26, 33, 44);
            _lblDeckModeTag.TextAlign = ContentAlignment.MiddleRight;
            _lblDeckModeTag.UseMnemonic = false;
            _lblDeckModeTag.Location = new Point(336, 4);
            _lblDeckModeTag.Size = new Size(110, 17);
            deckCard.Controls.Add(_lblDeckModeTag);
            _lblDeckModeTag.BringToFront();

            _deckButtons = new Button[6];
            for (int i = 0; i < 6; i++)
            {
                int row = i / 3;
                int col = i % 3;
                int bx = 10 + col * 148;
                int by = 32 + row * 64;
                int idx = i;

                Button b = MakeFlatButton("Macro", bx, by, 140, 56, CardDark);
                b.Font = UiFont(8.2f, FontStyle.Bold);
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = BorderDark;
                b.MouseUp += delegate(object sender, MouseEventArgs me)
                {
                    if (me.Button == MouseButtons.Right)
                    {
                        EditDeckButton(idx);
                    }
                    else if (me.Button == MouseButtons.Left)
                    {
                        ExecuteDeckButton(idx);
                    }
                };
                _deckButtons[i] = b;
                deckCard.Controls.Add(b);
            }

            // Footer
            _chkStartWindows = new CheckBox();
            _chkStartWindows.Text = "Start with Windows";
            _chkStartWindows.Font = UiFont(7.8f, FontStyle.Bold);
            _chkStartWindows.ForeColor = Color.FromArgb(235, 240, 246);
            _chkStartWindows.Checked = HardwareAndProcessManager.IsStartupEnabled();
            _chkStartWindows.Location = new Point(14, 580);
            _chkStartWindows.Size = new Size(172, 22);
            _chkStartWindows.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _config.StartWithWindows = _chkStartWindows.Checked;
                ConfigManager.Save(_config);
                string msg;
                HardwareAndProcessManager.SetStartupEnabled(_chkStartWindows.Checked, _config.StartMinimizedToTray, out msg);
                SetStatus(msg);
            };
            Controls.Add(_chkStartWindows);

            _lblStatusBar = new Label();
            _lblStatusBar.Text = "Ready.";
            _lblStatusBar.Font = UiFont(8f);
            _lblStatusBar.ForeColor = Color.FromArgb(220, 228, 238);
            _lblStatusBar.BackColor = Color.FromArgb(18, 23, 30);
            _lblStatusBar.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatusBar.UseMnemonic = false;
            _lblStatusBar.Location = new Point(190, 579);
            _lblStatusBar.Size = new Size(442, 24);
            _lblStatusBar.Padding = new Padding(8, 0, 8, 0);
            Controls.Add(_lblStatusBar);

            Label lblHotkeys = new Label();
            lblHotkeys.Text = "Ctrl+Alt+F12 / F11";
            lblHotkeys.Font = UiFont(7.6f, FontStyle.Bold);
            lblHotkeys.ForeColor = Color.FromArgb(230, 237, 243);
            lblHotkeys.TextAlign = ContentAlignment.MiddleCenter;
            lblHotkeys.UseMnemonic = false;
            lblHotkeys.Location = new Point(638, 581);
            lblHotkeys.Size = new Size(124, 20);
            Controls.Add(lblHotkeys);

            Button btnToTray = MakeFlatButton("To Tray", 768, 578, 80, 26, Color.FromArgb(33, 38, 45));
            btnToTray.Font = UiFont(7.8f, FontStyle.Bold);
            btnToTray.Click += delegate { MinimizeToTray(); };
            Controls.Add(btnToTray);

            Button btnExitApp = MakeFlatButton("Exit App", 854, 578, 82, 26, Color.FromArgb(80, 24, 28));
            btnExitApp.Font = UiFont(7.8f, FontStyle.Bold);
            btnExitApp.ForeColor = Color.White;
            btnExitApp.Click += delegate { Close(); };
            Controls.Add(btnExitApp);
        }

        private void InitializeTray()
        {
            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = Icon ?? CreateRigTrayIcon();
            _trayIcon.Text = "Gaming Rig Controller";
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Left)
                {
                    ToggleHudVisibility();
                }
            };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Show / Hide Widget", null, delegate { ToggleHudVisibility(); });
            menu.Items.Add("⚡ Open Cockpit HUD (" + _config.GetActiveWheelProfile() + ")", null, delegate { GalacticWheelHudForm.ShowHud(_config, this); });
            menu.Items.Add("⚙ Wheel & Pedals Remapper...", null, delegate { OpenArcadeWheelDialog(); });

            ToolStripMenuItem wheelMenu = new ToolStripMenuItem("🏎 Active Wheel Rim");
            ToolStripMenuItem gt3Item = new ToolStripMenuItem("CSL Steering Wheel GT3 (McLaren GT3 V2)");
            gt3Item.Checked = string.Equals(_config.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase);
            gt3Item.Click += delegate
            {
                _config.SetActiveWheelProfile(AppConfig.WHEEL_CSL_GT3);
                ConfigManager.Save(_config);
                SetStatus("Active wheel profile switched to CSL Steering Wheel GT3.");
            };
            wheelMenu.DropDownItems.Add(gt3Item);

            ToolStripMenuItem formulaItem = new ToolStripMenuItem("ClubSport Formula V2.5 (+ Podium APM)");
            formulaItem.Checked = string.Equals(_config.GetActiveWheelProfile(), AppConfig.WHEEL_FORMULA_V25, StringComparison.OrdinalIgnoreCase);
            formulaItem.Click += delegate
            {
                _config.SetActiveWheelProfile(AppConfig.WHEEL_FORMULA_V25);
                ConfigManager.Save(_config);
                SetStatus("Active wheel profile switched to ClubSport Formula V2.5.");
            };
            wheelMenu.DropDownItems.Add(formulaItem);
            menu.Items.Add(wheelMenu);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Switch to Main Screen ONLY (Desk)", null, delegate { ActivateMasterProfile(ConfigManager.ProfileMain); });
            menu.Items.Add("Switch to NEW F1 26 (Sim Rig)", null, delegate { ActivateMasterProfile(ConfigManager.ProfileF1); });
            menu.Items.Add("Switch to Galactic Racer (Sim Rig + HUD)", null, delegate { ActivateMasterProfile(ConfigManager.ProfileGalactic); });
            menu.Items.Add("Toggle Audio (Stage 360 <-> S/PDIF)", null, delegate { ToggleAudioQuick(); });
            menu.Items.Add("Wake Stage 360 (HDMI H1 + Audio)", null, delegate { WakeStage360Quick(); });
            menu.Items.Add("Toggle Stage 360 Atmos", null, delegate { ToggleAtmosQuick(); });
            menu.Items.Add("Toggle UGREEN Webcam Mic", null, delegate { ToggleUgreenMicQuick(); });
            menu.Items.Add("Toggle Nanoleaf Power", null, delegate { ToggleNanoleafPower(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("📱 Wake Tablet Screen", null, delegate { TabletManager.WakeTablet(); SetStatus("Tablet: Wake command sent."); });
            menu.Items.Add("📱 Sleep Tablet Screen", null, delegate { TabletManager.SleepTablet(); SetStatus("Tablet: Sleep command sent."); });
            menu.Items.Add("📱 Toggle Tablet Screen", null, delegate { TabletManager.ToggleTabletScreen(); SetStatus("Tablet: Screen toggle dispatched."); });

            _trayLockCursorItem = new ToolStripMenuItem("Lock Cursor off Stage 360");
            _trayLockCursorItem.Checked = _config.LockCursorOffStage360;
            _trayLockCursorItem.Click += delegate
            {
                _config.LockCursorOffStage360 = !_config.LockCursorOffStage360;
                _trayLockCursorItem.Checked = _config.LockCursorOffStage360;
                _suppressEvents = true;
                _chkLockCursor.Checked = _config.LockCursorOffStage360;
                _suppressEvents = false;
                ConfigManager.Save(_config);
            };
            menu.Items.Add(_trayLockCursorItem);
            menu.Items.Add("Rescue Windows from Stage 360", null, delegate
            {
                List<string> rescued;
                int n = HardwareAndProcessManager.RescueWindowsOffGhostDisplay(out rescued);
                SetStatus(n > 0
                    ? string.Format("Rescued {0} window(s) off S360: {1}", n, string.Join(", ", rescued.ToArray()))
                    : "No windows stranded on Stage 360 ghost display.");
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Close(); });

            _trayIcon.ContextMenuStrip = menu;
        }

        private void DetectStartupProfile()
        {
            DisplayManager.SanitizeSavedSnapshots(_config);

            if (_lastMonitors != null && _lastMonitors.Count > 0)
            {
                string detected = DisplayManager.DetectCurrentProfile(_lastMonitors);
                if (!string.IsNullOrEmpty(detected))
                {
                    if (string.Equals(detected, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(_config.ActiveProfile, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase))
                    {
                        detected = ConfigManager.ProfileGalactic;
                    }
                    _config.ActiveProfile = detected;
                    if ((_config.SavedMonitorSnapshots == null || !_config.SavedMonitorSnapshots.ContainsKey(detected)) &&
                        DisplayManager.IsCleanProfileState(detected, _lastMonitors))
                    {
                        string snapMsg;
                        DisplayManager.CaptureCurrentLayoutSnapshot(detected, _config, out snapMsg);
                    }
                }
            }
        }

        private void ActivateMasterProfile(string profileName)
        {
            string displayMsg;
            bool dispOk = DisplayManager.ApplyProfile(profileName, _config, out displayMsg);

            string audioDevice;
            bool audioOk = AudioManager.SwitchAudioForProfile(profileName, _config, out audioDevice);

            _config.ActiveProfile = profileName;
            ConfigManager.Save(_config);

            HardwareAndProcessManager.ApplySimAppsForProfile(profileName, _config);
            StreamDeckBridge.SyncPhysicalStreamDeckProfile(profileName, _config);
            NanoleafClient.ApplyProfileSceneAsync(profileName, _config, delegate(bool ok, string msg)
            {
                if (ok) LightingSyncService.TriggerImmediatePoll();
            });

            if (string.Equals(profileName, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase))
            {
                GalacticWheelHudForm.ShowHud(_config, this);
            }

            EnsureWindowVisibleOnActiveScreens(false);
            SafeUi(delegate { EnsureWindowVisibleOnActiveScreens(false); });
            UpdateProfileVisuals();
            RefreshLiveState(false);

            string summary = dispOk ? displayMsg : ("Display: " + displayMsg);
            if (audioOk)
            {
                summary += " | Audio -> " + audioDevice;
            }
            SetStatus(summary);
        }

        private void CaptureSnapshot(string profileName)
        {
            string msg;
            bool ok = DisplayManager.CaptureCurrentLayoutSnapshot(profileName, _config, out msg);
            SetStatus(msg);
            if (ok)
            {
                UpdateProfileVisuals();
            }
        }

        private void SwitchAudioManual(string profileTarget)
        {
            string matched;
            if (AudioManager.SwitchAudioForProfile(profileTarget, _config, out matched))
            {
                SetStatus("Audio -> " + matched);
                RefreshAudioAndHardware();
            }
            else
            {
                SetStatus("Matching audio output not active/connected.");
            }
        }

        private void ToggleAudioQuick()
        {
            string matched;
            if (AudioManager.QuickToggleAudio(_config, out matched))
            {
                SetStatus("Audio -> " + matched);
                RefreshAudioAndHardware();
            }
            else
            {
                SetStatus("Could not toggle Stage 360 <-> S/PDIF.");
            }
        }

        private void ToggleAtmosQuick()
        {
            bool atmosOn;
            string msg;
            AudioManager.ToggleStage360Atmos(_config, out atmosOn, out msg);
            SetStatus(msg);
            RefreshAudioAndHardware();
        }

        private void WakeStage360Quick()
        {
            if (_stage360Waking)
            {
                return;
            }

            _stage360Waking = true;
            if (_btnWakeStage360 != null)
            {
                _btnWakeStage360.Enabled = false;
                _btnWakeStage360.Text = "Waking...";
            }
            SetStatus("Waking Stage 360 (bouncing HDMI H1 & sending audio pulse)...");

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string finalMsg = "";
                try
                {
                    string dispMsg;
                    bool bounced = DisplayManager.BounceStage360Hdmi(_config, out dispMsg);
                    if (!bounced)
                    {
                        finalMsg = dispMsg;
                    }
                    else
                    {
                        string audMsg;
                        AudioManager.WakeStage360Audio(_config, out audMsg);
                        finalMsg = audMsg;
                    }
                }
                catch (Exception ex)
                {
                    finalMsg = "Stage 360 wake error: " + ex.Message;
                }

                SafeUi(delegate
                {
                    _stage360Waking = false;
                    if (_btnWakeStage360 != null)
                    {
                        _btnWakeStage360.Enabled = true;
                        _btnWakeStage360.Text = "Wake H1";
                    }
                    UpdateProfileVisuals();
                    RefreshLiveState(false);
                    SetStatus(finalMsg);
                });
            });
        }

        private void ToggleTonorMicQuick()
        {
            bool isMuted;
            string msg;
            AudioManager.ToggleDefaultMicMute(_config, out isMuted, out msg);
            SetStatus(msg);
            RefreshAudioAndHardware();
        }

        private void ToggleUgreenMicQuick()
        {
            bool isOn;
            string msg;
            AudioManager.ToggleWebcamMic(_config, out isOn, out msg);
            SetStatus(msg);
            RefreshAudioAndHardware();
        }

        private void PopulateNanoleafIpList(string selectedIp)
        {
            _suppressEvents = true;
            try
            {
                _cmbNanoleafIp.Items.Clear();
                List<string> all = new List<string>();
                if (!string.IsNullOrEmpty(selectedIp) && !all.Contains(selectedIp))
                {
                    all.Add(selectedIp);
                }
                if (_config.DiscoveredNanoleafIps != null)
                {
                    for (int i = 0; i < _config.DiscoveredNanoleafIps.Count; i++)
                    {
                        string ip = _config.DiscoveredNanoleafIps[i];
                        if (!string.IsNullOrEmpty(ip) && !all.Contains(ip))
                        {
                            all.Add(ip);
                        }
                    }
                }
                for (int i = 0; i < all.Count; i++)
                {
                    _cmbNanoleafIp.Items.Add(all[i]);
                }
                _cmbNanoleafIp.Text = selectedIp ?? "";
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void ScanForNanoleaf()
        {
            if (_nanoleafScanning)
            {
                return;
            }

            _nanoleafScanning = true;
            _btnNanoleafFind.Enabled = false;
            _lblNanoleafStatus.Text = "Scanning...";
            _lblNanoleafStatus.ForeColor = AccentCyan;
            SetStatus("Scanning LAN for Nanoleaf lights on port 16021...");

            NanoleafClient.DiscoverAsync(_config.NanoleafPort, delegate(List<string> found, string summary)
            {
                SafeUi(delegate
                {
                    _nanoleafScanning = false;
                    _btnNanoleafFind.Enabled = true;

                    if (found != null && found.Count > 0)
                    {
                        _config.DiscoveredNanoleafIps = found;
                        string currentText = _cmbNanoleafIp.Text.Trim();
                        if (string.IsNullOrEmpty(currentText))
                        {
                            _config.NanoleafIp = found[0];
                        }
                        else if (!found.Contains(currentText) && string.IsNullOrEmpty(_config.NanoleafToken))
                        {
                            _config.NanoleafIp = found[0];
                        }
                        ConfigManager.Save(_config);
                        PopulateNanoleafIpList(_config.NanoleafIp);

                        if (NanoleafClient.IsConfigured(_config))
                        {
                            SetStatus(summary + " Querying status...");
                            RefreshNanoleafAsync();
                        }
                        else
                        {
                            SetStatus(string.Format("Found Nanoleaf at {0}! Hold power 5-7s & click Pair.", _config.NanoleafIp));
                            UpdateNanoleafUi();
                        }
                    }
                    else
                    {
                        SetStatus(summary);
                        UpdateNanoleafUi();
                    }
                });
            });
        }

        private void PairNanoleaf()
        {
            string ip = _cmbNanoleafIp.Text.Trim();
            _config.NanoleafIp = ip;
            ConfigManager.Save(_config);
            SetStatus("Pairing Nanoleaf at " + ip + "...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string token;
                string err;
                bool ok = NanoleafClient.PairDevice(ip, _config.NanoleafPort, out token, out err);
                SafeUi(delegate
                {
                    if (ok)
                    {
                        _config.NanoleafToken = token;
                        ConfigManager.Save(_config);
                        SetStatus("Nanoleaf paired successfully!");
                        RefreshNanoleafAsync();
                    }
                    else
                    {
                        SetStatus("Nanoleaf pair: " + err);
                    }
                });
            });
        }

        private void ToggleNanoleafPower()
        {
            bool nextOn = !_lastNanoleaf.IsOn;
            NanoleafClient.SetPowerAsync(_config, nextOn, delegate(bool ok, string msg)
            {
                if (ok) LightingSyncService.TriggerImmediatePoll();
                SafeUi(delegate
                {
                    if (ok)
                    {
                        _lastNanoleaf.IsOn = nextOn;
                        UpdateNanoleafUi();
                        SetStatus("Nanoleaf power " + (nextOn ? "ON" : "OFF") + ".");
                    }
                    else
                    {
                        SetStatus("Nanoleaf: " + msg);
                    }
                });
            });
        }

        private void PopulateTvIpList(string currentIp)
        {
            if (_cmbTvIp == null) return;
            _suppressEvents = true;
            try
            {
                string selectedIp = (currentIp ?? "").Trim();
                _cmbTvIp.Items.Clear();

                List<string> all = new List<string>();
                if (!string.IsNullOrEmpty(selectedIp))
                {
                    all.Add(selectedIp);
                }
                if (_config.DiscoveredSamsungTvIps != null)
                {
                    for (int i = 0; i < _config.DiscoveredSamsungTvIps.Count; i++)
                    {
                        string ip = _config.DiscoveredSamsungTvIps[i];
                        if (!string.IsNullOrEmpty(ip) && !all.Contains(ip))
                        {
                            all.Add(ip);
                        }
                    }
                }
                for (int i = 0; i < all.Count; i++)
                {
                    _cmbTvIp.Items.Add(all[i]);
                }
                _cmbTvIp.Text = selectedIp;
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void ScanForSamsungTv()
        {
            if (_tvScanning)
            {
                return;
            }

            _tvScanning = true;
            _btnTvFind.Enabled = false;
            _lblTvStatus.Text = "Scanning...";
            _lblTvStatus.ForeColor = AccentCyan;
            SetStatus("Scanning LAN & SmartThings for Samsung TV...");

            SamsungTvClient.DiscoverAsync(_config, delegate(List<string> found, string summary)
            {
                SafeUi(delegate
                {
                    _tvScanning = false;
                    _btnTvFind.Enabled = true;

                    if (found != null && found.Count > 0)
                    {
                        for (int i = 0; i < found.Count; i++)
                        {
                            if (!_config.DiscoveredSamsungTvIps.Contains(found[i]))
                            {
                                _config.DiscoveredSamsungTvIps.Add(found[i]);
                            }
                        }
                        if (string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
                        {
                            _config.SamsungTvIp = found[0];
                        }
                    }

                    ConfigManager.Save(_config);
                    PopulateTvIpList(_config.SamsungTvIp);

                    if (SamsungTvClient.IsConfigured(_config))
                    {
                        SetStatus(summary);
                        RefreshSamsungTvAsync();
                    }
                    else
                    {
                        SetStatus(summary);
                        UpdateSamsungTvUi();
                    }
                });
            });
        }

        private void PairSamsungTv()
        {
            string ip = _cmbTvIp != null ? _cmbTvIp.Text.Trim() : (_config.SamsungTvIp ?? "");
            if (string.IsNullOrEmpty(ip))
            {
                SetStatus("Enter Samsung TV IP or click Search first.");
                return;
            }

            _config.SamsungTvIp = ip;
            ConfigManager.Save(_config);
            SetStatus("Connecting to TV " + ip + ":8002 — click 'Allow' if prompted on TV screen...");

            SamsungTvClient.PairLocalAsync(_config, delegate(bool ok, string msg)
            {
                SafeUi(delegate
                {
                    SetStatus(ok ? "Samsung TV paired! Ready for ARC / Volume control." : "Samsung TV pair: " + msg);
                    RefreshSamsungTvAsync();
                });
            });
        }

        private void OpenSamsungTvSetupDialog()
        {
            if (_cmbTvIp != null && !string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
            {
                _config.SamsungTvIp = _cmbTvIp.Text.Trim();
            }

            using (SamsungTvSetupDialog dlg = new SamsungTvSetupDialog(_config))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    PopulateTvIpList(_config.SamsungTvIp);
                    SetStatus("Saved Samsung TV & SmartThings configuration.");
                    RefreshSamsungTvAsync();
                }
            }
        }

        private void RefreshSamsungTvAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                SamsungTvStatus st = SamsungTvClient.GetStatus(_config);
                SafeUi(delegate
                {
                    _lastTv = st;
                    UpdateSamsungTvUi();
                });
            });
        }

        private void UpdateSamsungTvUi()
        {
            if (_lblTvStatus == null) return;

            if (_tvScanning)
            {
                _lblTvStatus.Text = "Scanning...";
                _lblTvStatus.ForeColor = AccentCyan;
                return;
            }

            if (!SamsungTvClient.IsConfigured(_config))
            {
                _lblTvStatus.Text = "Click Search";
                _lblTvStatus.ForeColor = TextMuted;
                return;
            }

            if (_lastTv != null && _lastTv.Reachable)
            {
                bool isStandby = string.Equals(_lastTv.PowerState, "standby", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(_lastTv.PowerState, "off", StringComparison.OrdinalIgnoreCase);
                if (isStandby)
                {
                    _lblTvStatus.Text = "Standby";
                    _lblTvStatus.ForeColor = AccentAmber;
                    _btnTvPower.BackColor = Color.FromArgb(33, 38, 45);
                }
                else
                {
                    _btnTvPower.BackColor = Color.FromArgb(0, 90, 60);
                    _lblTvStatus.ForeColor = AccentGreen;
                    if (_lastTv.IsMuted)
                    {
                        _lblTvStatus.Text = "Muted";
                    }
                    else if (_lastTv.Volume >= 0)
                    {
                        _lblTvStatus.Text = "Vol " + _lastTv.Volume;
                    }
                    else if (_lastTv.CloudConfigured && _lastTv.IsPaired)
                    {
                        _lblTvStatus.Text = "ARC+Cloud";
                    }
                    else if (_lastTv.CloudConfigured)
                    {
                        _lblTvStatus.Text = "Cloud Ready";
                    }
                    else if (_lastTv.IsPaired)
                    {
                        _lblTvStatus.Text = "ARC Ready";
                    }
                    else
                    {
                        _lblTvStatus.Text = "Click Pair";
                        _lblTvStatus.ForeColor = AccentCyan;
                    }
                }

                _btnTvMute.BackColor = _lastTv.IsMuted ? Color.FromArgb(72, 24, 28) : Color.FromArgb(33, 38, 45);
            }
            else
            {
                _btnTvPower.BackColor = Color.FromArgb(33, 38, 45);
                _btnTvMute.BackColor = Color.FromArgb(33, 38, 45);
                if (!SamsungTvClient.IsCloudConfigured(_config) && string.IsNullOrEmpty(_config.SamsungTvToken))
                {
                    _lblTvStatus.Text = "Click Pair";
                    _lblTvStatus.ForeColor = TextMuted;
                }
                else
                {
                    _lblTvStatus.Text = "Standby";
                    _lblTvStatus.ForeColor = AccentAmber;
                }
            }
        }

        private void StepTvVolume(bool up)
        {
            if (_cmbTvIp != null && !string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
            {
                _config.SamsungTvIp = _cmbTvIp.Text.Trim();
            }

            SamsungTvClient.VolumeStepAsync(_config, up, delegate(bool ok, string msg)
            {
                SafeUi(delegate
                {
                    SetStatus(msg);
                    if (ok)
                    {
                        RefreshSamsungTvAsync();
                    }
                });
            });
        }

        private void ToggleTvMute()
        {
            if (_cmbTvIp != null && !string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
            {
                _config.SamsungTvIp = _cmbTvIp.Text.Trim();
            }

            bool curMuted = _lastTv != null && _lastTv.IsMuted;
            SamsungTvClient.ToggleMuteAsync(_config, curMuted, delegate(bool ok, string msg)
            {
                SafeUi(delegate
                {
                    SetStatus(msg);
                    if (ok)
                    {
                        if (_lastTv != null) _lastTv.IsMuted = !curMuted;
                        UpdateSamsungTvUi();
                        RefreshSamsungTvAsync();
                    }
                });
            });
        }

        private void ToggleTvPower()
        {
            if (_cmbTvIp != null && !string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
            {
                _config.SamsungTvIp = _cmbTvIp.Text.Trim();
            }

            string curState = _lastTv != null ? _lastTv.PowerState : "";
            SamsungTvClient.TogglePowerAsync(_config, curState, delegate(bool ok, string msg)
            {
                SafeUi(delegate
                {
                    SetStatus(msg);
                    if (ok)
                    {
                        RefreshSamsungTvAsync();
                    }
                });
            });
        }

        private void ForceTvPowerOnQuick()
        {
            if (_cmbTvIp != null && !string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
            {
                _config.SamsungTvIp = _cmbTvIp.Text.Trim();
            }

            SetStatus("Sending TV Turn ON (Wake-on-LAN)...");
            SamsungTvClient.PowerOnAsync(_config, delegate(bool ok, string msg)
            {
                SafeUi(delegate
                {
                    SetStatus(msg);
                    if (ok)
                    {
                        RefreshSamsungTvAsync();
                    }
                });
            });
        }

        private void ForceTvPowerOffQuick()
        {
            if (_cmbTvIp != null && !string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
            {
                _config.SamsungTvIp = _cmbTvIp.Text.Trim();
            }

            SetStatus("Sending TV Turn OFF...");
            SamsungTvClient.PowerOffAsync(_config, delegate(bool ok, string msg)
            {
                SafeUi(delegate
                {
                    SetStatus(msg);
                    if (ok)
                    {
                        RefreshSamsungTvAsync();
                    }
                });
            });
        }

        private void ApplyTvSelectedSource()
        {
            string sel = _cmbTvSource != null ? Convert.ToString(_cmbTvSource.SelectedItem) : "Cycle HDMI (Sky / FireTV / ARC)";
            if (string.IsNullOrEmpty(sel)) sel = "Cycle HDMI (Sky / FireTV / ARC)";
            SendTvActionQuick(sel);
        }

        private void SendTvActionQuick(string actionName)
        {
            if (_cmbTvIp != null && !string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
            {
                _config.SamsungTvIp = _cmbTvIp.Text.Trim();
            }

            SetStatus("TV: " + actionName + "...");
            SamsungTvClient.ApplyAudioOrInputSourceAsync(_config, actionName, delegate(bool ok, string msg)
            {
                SafeUi(delegate
                {
                    SetStatus(msg);
                    RefreshAudioAndHardware();
                    RefreshSamsungTvAsync();
                });
            });
        }

        private void SendTvKeyQuick(string keyCode, string friendlyLabel)
        {
            if (_cmbTvIp != null && !string.IsNullOrEmpty(_cmbTvIp.Text.Trim()))
            {
                _config.SamsungTvIp = _cmbTvIp.Text.Trim();
            }

            SamsungTvClient.SendKeyAsync(_config, keyCode, friendlyLabel, delegate(bool ok, string msg)
            {
                SafeUi(delegate { SetStatus(msg); });
            });
        }

        private void RefreshPcRgbState()
        {
            _pcRgbProfiles = PcRgbManager.ReadPcRgbProfiles();

            if (string.Equals(_config.PcRgbSource, "Custom", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(_config.PcRgbColorHex))
            {
                int cr, cg, cb;
                if (PcRgbManager.TryParseHexColor(_config.PcRgbColorHex, out cr, out cg, out cb))
                {
                    _activePcRgb = PcRgbManager.FromRgb("Custom", cr, cg, cb, 100);
                    UpdatePcRgbUi();
                    return;
                }
            }

            if (_pcRgbProfiles != null && _pcRgbProfiles.Count > 0)
            {
                int matchIdx = 0;
                if (!string.IsNullOrEmpty(_config.PcRgbSource))
                {
                    for (int i = 0; i < _pcRgbProfiles.Count; i++)
                    {
                        if (string.Equals(_pcRgbProfiles[i].SourceName, _config.PcRgbSource, StringComparison.OrdinalIgnoreCase))
                        {
                            matchIdx = i;
                            break;
                        }
                    }
                }
                _pcRgbIndex = matchIdx;
                _activePcRgb = _pcRgbProfiles[matchIdx];
                _config.PcRgbSource = _activePcRgb.SourceName;
                _config.PcRgbColorHex = _activePcRgb.ColorHex;
            }
            else if (_activePcRgb == null)
            {
                _activePcRgb = PcRgbManager.FromRgb("Default", 0, 240, 255, 100);
            }

            UpdatePcRgbUi();
        }

        private void UpdatePcRgbUi()
        {
            if (_btnPcRgbSwatch == null || _activePcRgb == null)
            {
                return;
            }

            _btnPcRgbSwatch.Text = "PC -> NL " + _activePcRgb.ColorHex;
            Color swatch = Color.FromArgb(_activePcRgb.R, _activePcRgb.G, _activePcRgb.B);
            _btnPcRgbSwatch.BackColor = swatch;

            double lum = 0.299 * _activePcRgb.R + 0.587 * _activePcRgb.G + 0.114 * _activePcRgb.B;
            Color contrast = lum > 150.0 ? Color.FromArgb(13, 17, 23) : Color.White;
            _btnPcRgbSwatch.ForeColor = contrast;

            if (_btnApplyRgbUi != null)
            {
                Color tintColor = swatch;
                if (LightingSyncService.IsRunning && _lastLightingSync != null && _lastLightingSync.NanoleafReachable)
                {
                    tintColor = _lastLightingSync.CurrentColor;
                }
                double tLum = 0.299 * tintColor.R + 0.587 * tintColor.G + 0.114 * tintColor.B;
                Color tContrast = tLum > 150.0 ? Color.FromArgb(13, 17, 23) : Color.White;
                _btnApplyRgbUi.BackColor = _uiTintedByPcRgb ? tintColor : Color.FromArgb(33, 38, 45);
                _btnApplyRgbUi.ForeColor = _uiTintedByPcRgb ? tContrast : TextPrimary;
            }
        }

        private void ToggleNanoleafMasterSync()
        {
            SetNanoleafMasterSync(!LightingSyncService.IsRunning);
        }

        private void SetNanoleafMasterSync(bool enable)
        {
            _config.NanoleafMasterSyncEnabled = enable;
            ConfigManager.Save(_config);

            if (enable)
            {
                LightingSyncService.Start(_config, OnLightingSyncStatusChanged);
                SetStatus("Nanoleaf Master -> OpenRGB smooth gradient sync ENABLED.");
            }
            else
            {
                LightingSyncService.Stop();
                SetStatus("Nanoleaf Master -> OpenRGB sync stopped.");
            }

            UpdateLightingSyncUi();
            if (_uiTintedByPcRgb)
            {
                UpdateProfileVisuals();
            }
        }

        private void RescanOpenRgbDevices()
        {
            if (!LightingSyncService.IsRunning)
            {
                SetNanoleafMasterSync(true);
                return;
            }

            LightingSyncService.ForceDeviceRescan();
            LightingSyncService.TriggerImmediatePoll();
            SetStatus("Rescanning OpenRGB devices & Nanoleaf theme...");
        }

        private void OnLightingSyncStatusChanged(LightingSyncStatusSnapshot snap)
        {
            SafeUi(delegate
            {
                _lastLightingSync = snap ?? new LightingSyncStatusSnapshot();
                UpdateLightingSyncUi();
                if (_uiTintedByPcRgb && _lastLightingSync.Enabled && _lastLightingSync.NanoleafReachable)
                {
                    UpdateProfileVisuals();
                    UpdatePcRgbUi();
                }
            });
        }

        private void UpdateLightingSyncUi()
        {
            if (_btnNanoToPcSync == null || _btnNanoToPcSync.IsDisposed)
            {
                return;
            }

            LightingSyncStatusSnapshot st = _lastLightingSync ?? LightingSyncService.GetSnapshot();
            if (!st.Enabled)
            {
                _btnNanoToPcSync.Text = "NL -> PC Sync: OFF";
                _btnNanoToPcSync.BackColor = Color.FromArgb(24, 42, 52);
                _btnNanoToPcSync.ForeColor = AccentCyan;
                _btnNanoToPcSync.FlatAppearance.BorderColor = AccentCyan;
                return;
            }

            if (st.OpenRgbConnected && st.NanoleafReachable)
            {
                Color live = st.CurrentColor;
                if (live.R + live.G + live.B < 24)
                {
                    live = Color.FromArgb(24, 34, 44);
                }
                double lum = 0.299 * live.R + 0.587 * live.G + 0.114 * live.B;
                Color fg = lum > 150.0 ? Color.FromArgb(13, 17, 23) : Color.White;

                string shortTheme = st.ActiveThemeName ?? "Nanoleaf";
                if (shortTheme.Length > 13) shortTheme = shortTheme.Substring(0, 12) + "…";
                _btnNanoToPcSync.Text = string.Format("NL->PC: {0} ({1}d)", shortTheme, st.SyncedDeviceCount);
                _btnNanoToPcSync.BackColor = live;
                _btnNanoToPcSync.ForeColor = fg;
                _btnNanoToPcSync.FlatAppearance.BorderColor = AccentGreen;

                if (_ttNanoSync != null)
                {
                    string devList = (st.SyncedDeviceNames != null && st.SyncedDeviceNames.Count > 0)
                        ? string.Join(", ", st.SyncedDeviceNames.ToArray())
                        : "None detected";
                    _ttNanoSync.SetToolTip(_btnNanoToPcSync, string.Format(
                        "Nanoleaf Master -> OpenRGB Sync ACTIVE\nTheme: {0} ({1} colors)\nDevices ({2}): {3}\nLeft-click: Stop | Right-click: Rescan OpenRGB",
                        st.ActiveThemeName,
                        st.ActivePalette != null ? st.ActivePalette.Count : 0,
                        st.SyncedDeviceCount,
                        devList));
                }
            }
            else
            {
                _btnNanoToPcSync.Text = st.Summary.Length > 28 ? st.Summary.Substring(0, 27) + "…" : st.Summary;
                _btnNanoToPcSync.BackColor = Color.FromArgb(48, 36, 18);
                _btnNanoToPcSync.ForeColor = AccentAmber;
                _btnNanoToPcSync.FlatAppearance.BorderColor = AccentAmber;
            }
        }

        private void CyclePcRgbSource()
        {
            _pcRgbProfiles = PcRgbManager.ReadPcRgbProfiles();
            if (_pcRgbProfiles == null || _pcRgbProfiles.Count == 0)
            {
                SetStatus("No GCC/Aura RGB profile detected; right-click swatch for custom color.");
                return;
            }

            _pcRgbIndex = (_pcRgbIndex + 1) % _pcRgbProfiles.Count;
            _activePcRgb = _pcRgbProfiles[_pcRgbIndex];
            _config.PcRgbSource = _activePcRgb.SourceName;
            _config.PcRgbColorHex = _activePcRgb.ColorHex;
            ConfigManager.Save(_config);
            UpdatePcRgbUi();
            if (_uiTintedByPcRgb)
            {
                UpdateProfileVisuals();
            }
            SetStatus(string.Format("PC RGB source -> {0} ({1}).", _activePcRgb.SourceName, _activePcRgb.ColorHex));
        }

        private void PickCustomPcRgbColor()
        {
            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true;
                if (_activePcRgb != null)
                {
                    cd.Color = Color.FromArgb(_activePcRgb.R, _activePcRgb.G, _activePcRgb.B);
                }
                if (cd.ShowDialog(this) == DialogResult.OK)
                {
                    _activePcRgb = PcRgbManager.FromRgb("Custom", cd.Color.R, cd.Color.G, cd.Color.B, 100);
                    _config.PcRgbSource = "Custom";
                    _config.PcRgbColorHex = _activePcRgb.ColorHex;
                    ConfigManager.Save(_config);
                    UpdatePcRgbUi();
                    if (_uiTintedByPcRgb)
                    {
                        UpdateProfileVisuals();
                    }
                    SetStatus("Selected custom PC RGB color " + _activePcRgb.ColorHex + ".");
                }
            }
        }

        private void SyncPcRgbToNanoleaf()
        {
            if (_activePcRgb == null)
            {
                RefreshPcRgbState();
            }
            if (_activePcRgb == null)
            {
                return;
            }

            _uiTintedByPcRgb = true;
            UpdateProfileVisuals();
            UpdatePcRgbUi();

            if (!NanoleafClient.IsConfigured(_config))
            {
                SetStatus("Tinted UI to " + _activePcRgb.ColorHex + " (pair Nanoleaf to sync panels).");
                return;
            }

            string hex = _activePcRgb.ColorHex;
            string src = _activePcRgb.SourceName;
            NanoleafClient.SetColorHsvAsync(_config, _activePcRgb.Hue, _activePcRgb.Sat, delegate(bool ok, string msg)
            {
                SafeUi(delegate
                {
                    if (ok)
                    {
                        _lastNanoleaf.IsOn = true;
                        UpdateNanoleafUi();
                        SetStatus(string.Format("Synced {0} ({1}) -> Nanoleaf & UI.", hex, src));
                    }
                    else
                    {
                        SetStatus("Nanoleaf RGB sync: " + msg);
                    }
                });
            });
        }

        private void ExecuteDeckButton(int index)
        {
            List<DeckButtonConfig> list = GetActiveDeckButtons();
            if (index < 0 || index >= list.Count)
            {
                return;
            }

            DeckButtonConfig btn = list[index];
            if (string.Equals(btn.ActionType, "internal", StringComparison.OrdinalIgnoreCase))
            {
                string cmd = (btn.Command ?? "").Trim().ToLowerInvariant();
                if (cmd == "profile:main") ActivateMasterProfile(ConfigManager.ProfileMain);
                else if (cmd == "profile:f1") ActivateMasterProfile(ConfigManager.ProfileF1);
                else if (cmd == "profile:galactic") ActivateMasterProfile(ConfigManager.ProfileGalactic);
                else if (cmd == "audio:main") SwitchAudioManual(ConfigManager.ProfileMain);
                else if (cmd == "audio:f1") SwitchAudioManual(ConfigManager.ProfileF1);
                else if (cmd == "audio:atmos") ToggleAtmosQuick();
                else if (cmd == "audio:wake") WakeStage360Quick();
                else if (cmd == "mic:ugreen:toggle") ToggleUgreenMicQuick();
                else if (cmd == "mic:tonor:toggle") ToggleTonorMicQuick();
                else if (cmd == "nanoleaf:toggle") ToggleNanoleafPower();
                else if (cmd == "nanoleaf:syncrgb") SyncPcRgbToNanoleaf();
                else if (cmd == "tv:volup") StepTvVolume(true);
                else if (cmd == "tv:voldown") StepTvVolume(false);
                else if (cmd == "tv:mute") ToggleTvMute();
                else if (cmd == "tv:power") ToggleTvPower();
                else if (cmd == "tv:on") ForceTvPowerOnQuick();
                else if (cmd == "tv:off") ForceTvPowerOffQuick();
                else if (cmd == "tv:source") SendTvActionQuick("Source Menu Bar");
                else if (cmd == "tv:arc")
                {
                    if (_cmbTvSource != null && _cmbTvSource.Items.Contains("Cycle HDMI (Sky / FireTV / ARC)"))
                    {
                        _cmbTvSource.SelectedItem = "Cycle HDMI (Sky / FireTV / ARC)";
                    }
                    SendTvActionQuick("Cycle HDMI (Sky / FireTV / ARC)");
                }
                else if (cmd == "sim:simhub") { SetStatus(HardwareAndProcessManager.ToggleSimApp("simhub", _config)); RefreshAudioAndHardware(); }
                else if (cmd == "sim:fanatec") { SetStatus(HardwareAndProcessManager.ToggleSimApp("fanatec", _config)); RefreshAudioAndHardware(); }
                else if (cmd == "sim:crewchief") { SetStatus(HardwareAndProcessManager.ToggleSimApp("crewchief", _config)); RefreshAudioAndHardware(); }
                else if (cmd == "sim:arcade") { ToggleArcadeBridgeQuick(); }
            }
            else
            {
                if (_config.ArcadeBridgeAutoStart &&
                    !string.IsNullOrEmpty(btn.Command) &&
                    btn.Command.IndexOf("4078430", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // If launching Galactic Racer, automatically switch profile to Galactic Racer
                    if (!string.Equals(_config.ActiveProfile, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase))
                    {
                        ActivateMasterProfile(ConfigManager.ProfileGalactic);
                    }
                    else if (!ArcadeWheelBridge.IsRunning)
                    {
                        string bridgeMsg;
                        if (ArcadeWheelBridge.Start(_config, out bridgeMsg))
                        {
                            RefreshAudioAndHardware();
                        }
                    }
                }
                if (!string.IsNullOrEmpty(btn.Command) &&
                    btn.Command.IndexOf("youtube.com", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    MediaManager.LaunchOrFocusYouTube(btn.Command);
                    SetStatus("Opening " + btn.Label);
                }
                else
                {
                    HardwareAndProcessManager.LaunchShellTarget(btn.Command);
                    SetStatus(ArcadeWheelBridge.IsRunning && !string.IsNullOrEmpty(btn.Command) && btn.Command.IndexOf("4078430", StringComparison.OrdinalIgnoreCase) >= 0
                        ? "Launched " + btn.Label + " (Fanatec Wheel->Pad + Shaker Active)"
                        : "Launched " + btn.Label);
                }
            }
        }

        private void ToggleArcadeBridgeQuick()
        {
            if (ArcadeWheelBridge.IsRunning)
            {
                ArcadeWheelBridge.Stop();
                SetStatus("Stopped Galactic Wheel -> Xbox 360 + Shaker Bridge.");
            }
            else
            {
                string msg;
                ArcadeWheelBridge.Start(_config, out msg);
                SetStatus(msg);
            }
            RefreshAudioAndHardware();
        }

        private void OpenArcadeWheelDialog()
        {
            using (ArcadeWheelDialog dlg = new ArcadeWheelDialog(_config))
            {
                dlg.ShowDialog(this);
                _suppressEvents = true;
                if (_chkAutoWheelBridge != null) _chkAutoWheelBridge.Checked = _config.ArcadeBridgeAutoStart;
                _suppressEvents = false;
                RefreshAudioAndHardware();
                SetStatus(ArcadeWheelBridge.IsRunning
                    ? ArcadeWheelBridge.StatusText
                    : "Saved Galactic Wheel & Shaker settings.");
            }
        }

        private void EditDeckButton(int index)
        {
            List<DeckButtonConfig> list = GetActiveDeckButtons();
            if (index < 0 || index >= list.Count)
            {
                return;
            }

            using (EditMacroDialog dlg = new EditMacroDialog(list[index]))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    ConfigManager.Save(_config);
                    UpdateProfileVisuals();
                    SetStatus("Updated macro '" + list[index].Label + "'.");
                }
            }
        }

        private List<DeckButtonConfig> GetActiveDeckButtons()
        {
            bool isF1 = string.Equals(_config.ActiveProfile, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase);
            return isF1 ? _config.F1DeckButtons : _config.MainDeckButtons;
        }

        private void RefreshLiveState(bool includeNanoleaf)
        {
            try
            {
                _lastMonitors = DisplayManager.GetConnectedMonitors();
            }
            catch
            {
            }

            RefreshAudioAndHardware();
            RefreshPcRgbState();
            UpdateMonitorBadges();

            if (includeNanoleaf && NanoleafClient.IsConfigured(_config))
            {
                RefreshNanoleafAsync();
            }
            else
            {
                UpdateNanoleafUi();
            }

            if (includeNanoleaf && SamsungTvClient.IsConfigured(_config))
            {
                RefreshSamsungTvAsync();
            }
            else
            {
                UpdateSamsungTvUi();
            }
        }

        private void RefreshAudioAndHardware()
        {
            _lastAudio = AudioManager.GetPlaybackDevices(_config);
            _lastHardware = HardwareAndProcessManager.ScanStatus(_config, _lastAudio);

            string activeName = "None";
            for (int i = 0; i < _lastAudio.Count; i++)
            {
                AudioEndpointInfo ep = _lastAudio[i];
                if (ep.IsDefault)
                {
                    activeName = ep.FriendlyName;
                    break;
                }
            }

            _lblActiveAudio.Text = "Default: " + activeName;

            bool isMainAudioActive = AudioManager.MatchesAnyToken(activeName, _config.MainAudioPattern);
            bool isF1AudioActive = AudioManager.MatchesAnyToken(activeName, _config.F1AudioPattern);

            _btnAudioMain.BackColor = isMainAudioActive ? Color.FromArgb(0, 80, 100) : Color.FromArgb(33, 38, 45);
            _btnAudioMain.ForeColor = isMainAudioActive ? AccentCyan : TextPrimary;

            _btnAudioF1.BackColor = isF1AudioActive ? Color.FromArgb(100, 24, 16) : Color.FromArgb(33, 38, 45);
            _btnAudioF1.ForeColor = isF1AudioActive ? Color.White : TextPrimary;

            bool hadStereoSnap = _config.Stage360StereoProperties != null && _config.Stage360StereoProperties.Count > 0;
            bool hadAtmosSnap = AudioManager.IsHomeTheaterAtmosSnapshot(_config.Stage360AtmosProperties);
            string stageFmt;
            bool isAtmos;
            bool stageFound = AudioManager.InspectStage360Format(_config, out stageFmt, out isAtmos);
            if ((isAtmos && !hadAtmosSnap) || (!isAtmos && stageFound && !hadStereoSnap))
            {
                ConfigManager.Save(_config);
            }

            if (!stageFound || !isMainAudioActive)
            {
                _btnAtmos.Enabled = false;
                _btnAtmos.Text = "Atmos: N/A";
                _btnAtmos.BackColor = Color.FromArgb(24, 28, 34);
                _btnAtmos.ForeColor = TextMuted;
            }
            else if (isAtmos)
            {
                _btnAtmos.Enabled = true;
                _btnAtmos.Text = "Atmos: ON";
                _btnAtmos.BackColor = Color.FromArgb(65, 36, 120);
                _btnAtmos.ForeColor = AccentCyan;
            }
            else
            {
                _btnAtmos.Enabled = true;
                _btnAtmos.Text = "Atmos: OFF";
                _btnAtmos.BackColor = Color.FromArgb(33, 38, 45);
                _btnAtmos.ForeColor = TextPrimary;
            }

            List<AudioEndpointInfo> mics = AudioManager.GetRecordingDevices();
            AudioEndpointInfo tonor = AudioManager.FindFirstMatching(mics, _config.DefaultMicPattern);
            AudioEndpointInfo ugreen = AudioManager.FindFirstMatching(mics, _config.WebcamMicPattern);

            if (tonor == null)
            {
                _btnTonorMic.Text = "Tonor Mic: N/A";
                _btnTonorMic.BackColor = Color.FromArgb(33, 38, 45);
                _btnTonorMic.ForeColor = TextMuted;
            }
            else if (tonor.IsMuted)
            {
                _btnTonorMic.Text = "Tonor Mic: MUTED";
                _btnTonorMic.BackColor = Color.FromArgb(72, 24, 28);
                _btnTonorMic.ForeColor = Color.FromArgb(255, 130, 130);
            }
            else
            {
                _btnTonorMic.Text = "Tonor Mic: LIVE" + (tonor.IsDefault ? " *" : "");
                _btnTonorMic.BackColor = Color.FromArgb(18, 46, 32);
                _btnTonorMic.ForeColor = AccentGreen;
            }

            if (ugreen == null)
            {
                _btnUgreenMic.Text = "UGREEN Mic: N/A";
                _btnUgreenMic.BackColor = Color.FromArgb(33, 38, 45);
                _btnUgreenMic.ForeColor = TextMuted;
            }
            else if (ugreen.IsMuted)
            {
                _btnUgreenMic.Text = "UGREEN Mic: OFF";
                _btnUgreenMic.BackColor = Color.FromArgb(33, 38, 45);
                _btnUgreenMic.ForeColor = TextMuted;
            }
            else
            {
                _btnUgreenMic.Text = "UGREEN Mic: ON" + (ugreen.IsDefault ? " *" : "");
                _btnUgreenMic.BackColor = Color.FromArgb(18, 46, 32);
                _btnUgreenMic.ForeColor = AccentGreen;
            }

            _lastActiveAudioName = activeName;
            _lastIsMainAudioActive = isMainAudioActive;
            _lastIsF1AudioActive = isF1AudioActive;
            _lastStageFound = stageFound;
            _lastIsAtmos = isAtmos;
            _lastTonorAvailable = (tonor != null);
            _lastTonorMuted = (tonor != null && tonor.IsMuted);
            _lastUgreenAvailable = (ugreen != null);
            _lastUgreenMuted = (ugreen != null && ugreen.IsMuted);

            if (_lastHardware.BassShakerConnected)
            {
                _lblShakerPill.Text = "  SHAKER USB2.0: READY (LOCKED FOR SIMHUB)";
                _lblShakerPill.BackColor = Color.FromArgb(18, 46, 32);
                _lblShakerPill.ForeColor = AccentGreen;
            }
            else
            {
                _lblShakerPill.Text = "  SHAKER USB2.0: NOT DETECTED";
                _lblShakerPill.BackColor = Color.FromArgb(36, 30, 20);
                _lblShakerPill.ForeColor = AccentAmber;
            }

            if (_lastHardware.FanatecConnected)
            {
                _lblFanatecPill.Text = "FANATEC: CONNECTED";
                _lblFanatecPill.BackColor = Color.FromArgb(18, 46, 32);
                _lblFanatecPill.ForeColor = AccentGreen;
            }
            else
            {
                _lblFanatecPill.Text = "FANATEC: OFFLINE";
                _lblFanatecPill.BackColor = Color.FromArgb(46, 20, 20);
                _lblFanatecPill.ForeColor = Color.FromArgb(255, 110, 110);
            }

            StyleSimAppButton(_btnSimHub, _lastHardware.SimHubRunning);
            StyleSimAppButton(_btnFanatecApp, _lastHardware.FanatecAppRunning);
            StyleSimAppButton(_btnCrewChief, _lastHardware.CrewChiefRunning);
            if (_btnArcadeBridge != null)
            {
                bool active = ArcadeWheelBridge.IsRunning;
                _btnArcadeBridge.Text = active ? "Xbox 360: ON" : "Xbox 360 Emu";
                _btnArcadeBridge.BackColor = active ? Color.FromArgb(18, 46, 32) : Color.FromArgb(24, 42, 52);
                _btnArcadeBridge.ForeColor = active ? AccentGreen : AccentCyan;
                _btnArcadeBridge.FlatAppearance.BorderColor = active ? AccentGreen : AccentCyan;
            }

            UpdateIflagButtonState();
        }

        private void UpdateIflagButtonState()
        {
            if (_btnIflagFix == null || _btnIflagFix.IsDisposed) return;
            int found, disabled;
            IflagControllerStatus st = HardwareAndProcessManager.GetIflagControllerStatus(out found, out disabled);

            Action apply = delegate
            {
                if (_btnIflagFix == null || _btnIflagFix.IsDisposed) return;
                if (st == IflagControllerStatus.Fixed)
                {
                    _btnIflagFix.Text = "iFlag: OK";
                    _btnIflagFix.ForeColor = AccentGreen;
                    _btnIflagFix.FlatAppearance.BorderSize = 1;
                    _btnIflagFix.FlatAppearance.BorderColor = Color.FromArgb(40, 160, 80);
                }
                else if (st == IflagControllerStatus.NeedsFix)
                {
                    _btnIflagFix.Text = "Fix iFlags";
                    _btnIflagFix.ForeColor = AccentAmber;
                    _btnIflagFix.FlatAppearance.BorderSize = 1;
                    _btnIflagFix.FlatAppearance.BorderColor = AccentAmber;
                }
                else
                {
                    _btnIflagFix.Text = "iFlag Fix";
                    _btnIflagFix.ForeColor = TextMuted;
                    _btnIflagFix.FlatAppearance.BorderSize = 1;
                    _btnIflagFix.FlatAppearance.BorderColor = BorderDark;
                }
            };

            if (InvokeRequired)
            {
                if (IsHandleCreated && !IsDisposed)
                {
                    try { BeginInvoke(apply); } catch { }
                }
            }
            else
            {
                apply();
            }
        }

        private void UpdateMonitorBadges()
        {
            ApplyMonState(_lblMon34, FindMonitorState("LC34G55"));
            ApplyMonState(_lblMon49, FindMonitorState("C49RG9"));
            ApplyMonState(_lblMonDell, FindMonitorState("P2422"));
            ApplyMonState(_lblMonStage, FindMonitorState("STAGE 360"));
        }

        private int FindMonitorState(string token)
        {
            if (_lastMonitors == null) return 0;
            string up = token.ToUpperInvariant();
            for (int i = 0; i < _lastMonitors.Count; i++)
            {
                MonitorTargetInfo m = _lastMonitors[i];
                if ((m.FriendlyName ?? "").ToUpperInvariant().Contains(up))
                {
                    if (m.IsActive) return 2;
                    if (m.TargetAvailable) return 1;
                }
            }
            return 0;
        }

        private static void ApplyMonState(Label lbl, int state)
        {
            if (state == 2)
            {
                lbl.BackColor = Color.FromArgb(18, 46, 32);
                lbl.ForeColor = AccentGreen;
            }
            else if (state == 1)
            {
                lbl.BackColor = Color.FromArgb(33, 38, 45);
                lbl.ForeColor = TextPrimary;
            }
            else
            {
                lbl.BackColor = Color.FromArgb(22, 24, 28);
                lbl.ForeColor = TextMuted;
            }
        }

        private void RefreshNanoleafAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                NanoleafStatus st = NanoleafClient.GetStatus(_config);
                SafeUi(delegate
                {
                    _lastNanoleaf = st;
                    UpdateNanoleafUi();
                });
            });
        }

        private void UpdateNanoleafUi()
        {
            if (_nanoleafScanning)
            {
                _lblNanoleafStatus.Text = "Scanning...";
                _lblNanoleafStatus.ForeColor = AccentCyan;
                return;
            }

            if (!NanoleafClient.IsConfigured(_config))
            {
                _lblNanoleafStatus.Text = string.IsNullOrEmpty(_config.NanoleafIp) ? "Click Search" : "Click Pair";
                _lblNanoleafStatus.ForeColor = TextMuted;
                _btnNanoleafPower.Text = "Power: --";
                return;
            }

            if (_lastNanoleaf.Reachable)
            {
                _lblNanoleafStatus.Text = "Online";
                _lblNanoleafStatus.ForeColor = AccentGreen;
                _btnNanoleafPower.Text = _lastNanoleaf.IsOn ? "Power: ON" : "Power: OFF";
                _btnNanoleafPower.BackColor = _lastNanoleaf.IsOn ? Color.FromArgb(0, 90, 60) : Color.FromArgb(33, 38, 45);
                _trackBrightness.Value = Math.Max(0, Math.Min(100, _lastNanoleaf.Brightness));

                if (_lastNanoleaf.Effects.Count > 0)
                {
                    _cmbNanoleafScene.Items.Clear();
                    for (int i = 0; i < _lastNanoleaf.Effects.Count; i++)
                    {
                        _cmbNanoleafScene.Items.Add(_lastNanoleaf.Effects[i]);
                    }
                    if (!string.IsNullOrEmpty(_lastNanoleaf.SelectedEffect))
                    {
                        _cmbNanoleafScene.SelectedItem = _lastNanoleaf.SelectedEffect;
                    }
                }
            }
            else
            {
                _lblNanoleafStatus.Text = "Offline";
                _lblNanoleafStatus.ForeColor = AccentAmber;
                _btnNanoleafPower.Text = "Power: --";
            }
        }

        private void UpdateProfileVisuals()
        {
            bool isMain = string.Equals(_config.ActiveProfile, ConfigManager.ProfileMain, StringComparison.OrdinalIgnoreCase);
            bool isF1 = string.Equals(_config.ActiveProfile, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase);
            bool isGalactic = string.Equals(_config.ActiveProfile, ConfigManager.ProfileGalactic, StringComparison.OrdinalIgnoreCase);

            Color activeAccent = isGalactic ? Color.FromArgb(255, 232, 31) : (isF1 ? AccentF1Red : AccentCyan);
            if (_uiTintedByPcRgb)
            {
                if (LightingSyncService.IsRunning && _lastLightingSync != null && _lastLightingSync.NanoleafReachable)
                {
                    Color nl = _lastLightingSync.CurrentColor;
                    if (nl.R + nl.G + nl.B >= 24)
                    {
                        activeAccent = nl;
                    }
                }
                else if (_activePcRgb != null)
                {
                    activeAccent = Color.FromArgb(_activePcRgb.R, _activePcRgb.G, _activePcRgb.B);
                }
            }

            _lblActiveBadge.Text = "MODE: " + (_config.ActiveProfile ?? ConfigManager.ProfileMain).ToUpperInvariant();
            _lblActiveBadge.ForeColor = activeAccent;

            _cardMainStripe.BackColor = isMain ? activeAccent : BorderDark;
            _cardMain.BackColor = isMain ? Color.FromArgb(18, 32, 42) : CardDark;
            _btnSaveMainSnap.Text = (_config.SavedMonitorSnapshots != null && _config.SavedMonitorSnapshots.ContainsKey(ConfigManager.ProfileMain)) ? "Saved" : "Save";

            _cardF1Stripe.BackColor = isF1 ? activeAccent : BorderDark;
            _cardF1.BackColor = isF1 ? Color.FromArgb(42, 20, 20) : CardDark;
            _btnSaveF1Snap.Text = (_config.SavedMonitorSnapshots != null && _config.SavedMonitorSnapshots.ContainsKey(ConfigManager.ProfileF1)) ? "Saved" : "Save";

            if (_cardGalactic != null)
            {
                _cardGalacticStripe.BackColor = isGalactic ? activeAccent : BorderDark;
                _cardGalactic.BackColor = isGalactic ? Color.FromArgb(44, 38, 16) : CardDark;
                _btnSaveGalacticSnap.Text = (_config.SavedMonitorSnapshots != null && _config.SavedMonitorSnapshots.ContainsKey(ConfigManager.ProfileGalactic)) ? "Saved" : "Save";
            }

            _lblDeckModeTag.Text = isMain ? "DESK DECK" : (isGalactic ? "GALACTIC DECK" : "F1 RIG DECK");
            _lblDeckModeTag.ForeColor = activeAccent;

            List<DeckButtonConfig> buttons = GetActiveDeckButtons();
            for (int i = 0; i < _deckButtons.Length; i++)
            {
                if (i < buttons.Count)
                {
                    _deckButtons[i].Visible = true;
                    DeckButtonConfig cfg = buttons[i];
                    Color borderCol = ParseColor(cfg.AccentHex, isF1 ? AccentF1Red : AccentCyan);
                    _deckButtons[i].FlatAppearance.BorderColor = borderCol;

                    Image oldImg = _deckButtons[i].BackgroundImage;
                    _deckButtons[i].BackgroundImage = null;
                    if (oldImg != null)
                    {
                        oldImg.Dispose();
                    }

                    string artPath = PcRgbManager.ResolveGameArtworkPath(cfg);
                    Bitmap artBmp = !string.IsNullOrEmpty(artPath)
                        ? PcRgbManager.RenderGameButtonBackground(artPath, _deckButtons[i].Width, _deckButtons[i].Height, cfg.Label, borderCol)
                        : null;
                    if (artBmp != null)
                    {
                        _deckButtons[i].BackgroundImage = artBmp;
                        _deckButtons[i].BackgroundImageLayout = ImageLayout.Stretch;
                        _deckButtons[i].Text = "";
                    }
                    else
                    {
                        _deckButtons[i].Text = cfg.Label;
                    }
                }
                else
                {
                    _deckButtons[i].Visible = false;
                }
            }
        }

        private object BuildLightingSyncStatusObj()
        {
            LightingSyncStatusSnapshot st = LightingSyncService.GetSnapshot();
            List<string> palHex = new List<string>();
            if (st.ActivePalette != null)
            {
                for (int i = 0; i < st.ActivePalette.Count; i++)
                {
                    Color c = st.ActivePalette[i];
                    palHex.Add(PcRgbManager.FormatHex(c.R, c.G, c.B));
                }
            }
            return new
            {
                enabled = st.Enabled,
                openRgbConnected = st.OpenRgbConnected,
                syncedDeviceCount = st.SyncedDeviceCount,
                syncedDeviceNames = st.SyncedDeviceNames ?? new List<string>(),
                activeTheme = st.ActiveThemeName ?? "",
                currentHex = PcRgbManager.FormatHex(st.CurrentColor.R, st.CurrentColor.G, st.CurrentColor.B),
                paletteHexes = palHex,
                summary = st.Summary ?? ""
            };
        }

        private string GetRichStatusJson()
        {
            List<DeckButtonConfig> deckList = GetActiveDeckButtons();
            List<object> deckBtns = new List<object>();
            for (int i = 0; i < deckList.Count; i++)
            {
                DeckButtonConfig d = deckList[i];
                string artPath = PcRgbManager.ResolveGameArtworkPath(d);
                bool hasArt = !string.IsNullOrEmpty(artPath) && File.Exists(artPath);
                deckBtns.Add(new
                {
                    index = i,
                    label = d.Label ?? "",
                    actionType = d.ActionType ?? "",
                    command = d.Command ?? "",
                    accentHex = d.AccentHex ?? "#00F0FF",
                    hasImage = hasArt,
                    imageUrl = hasArt ? ("/deck/image?index=" + i) : ""
                });
            }

            float masterVol = 1.0f;
            try { masterVol = AudioManager.GetMasterVolume(); } catch { }

            return StreamDeckBridge.SerializeJson(new
            {
                ok = true,
                activeProfile = _config.ActiveProfile ?? "",
                statusText = (_lblStatusBar != null ? _lblStatusBar.Text : ""),
                audio = new
                {
                    active = _lastActiveAudioName ?? "None",
                    isMainActive = _lastIsMainAudioActive,
                    isF1Active = _lastIsF1AudioActive,
                    stageFound = _lastStageFound,
                    isAtmos = _lastIsAtmos,
                    masterVolume = (int)Math.Round(masterVol * 100f),
                    tonor = new
                    {
                        available = _lastTonorAvailable,
                        muted = _lastTonorMuted,
                        label = (_btnTonorMic != null ? _btnTonorMic.Text : "")
                    },
                    ugreen = new
                    {
                        available = _lastUgreenAvailable,
                        muted = _lastUgreenMuted,
                        label = (_btnUgreenMic != null ? _btnUgreenMic.Text : "")
                    },
                    bassShakerConnected = (_lastHardware != null && _lastHardware.BassShakerConnected)
                },
                tv = new
                {
                    configured = SamsungTvClient.IsConfigured(_config),
                    reachable = (_lastTv != null && _lastTv.Reachable),
                    powerState = (_lastTv != null ? _lastTv.PowerState : ""),
                    volume = (_lastTv != null ? _lastTv.Volume : 0),
                    isMuted = (_lastTv != null && _lastTv.IsMuted),
                    activeSource = (_lastTv != null ? _lastTv.ActiveSource : ""),
                    statusText = (_lblTvStatus != null ? _lblTvStatus.Text : "")
                },
                nanoleaf = new
                {
                    configured = NanoleafClient.IsConfigured(_config),
                    reachable = (_lastNanoleaf != null && _lastNanoleaf.Reachable),
                    isOn = (_lastNanoleaf != null && _lastNanoleaf.IsOn),
                    selectedEffect = (_lastNanoleaf != null ? _lastNanoleaf.SelectedEffect : ""),
                    effects = (_lastNanoleaf != null && _lastNanoleaf.Effects != null) ? _lastNanoleaf.Effects : new List<string>(),
                    brightness = (_lastNanoleaf != null ? _lastNanoleaf.Brightness : 100),
                    pcRgbHex = (_config != null ? _config.PcRgbColorHex : "")
                },
                lightingSync = BuildLightingSyncStatusObj(),
                hardware = new
                {
                    fanatecConnected = (_lastHardware != null && _lastHardware.FanatecConnected),
                    fanatecDetail = (_lastHardware != null ? _lastHardware.FanatecDetail : ""),
                    bassShakerConnected = (_lastHardware != null && _lastHardware.BassShakerConnected),
                    simhubRunning = (_lastHardware != null && _lastHardware.SimHubRunning),
                    fanatecAppRunning = (_lastHardware != null && _lastHardware.FanatecAppRunning),
                    crewChiefRunning = (_lastHardware != null && _lastHardware.CrewChiefRunning),
                    arcadeBridgeRunning = ArcadeWheelBridge.IsRunning
                },
                pcWindows = new
                {
                    controllerVisible = Visible && WindowState != FormWindowState.Minimized,
                    wheelHudOpen = GalacticWheelHudForm.IsOpen
                },
                wheel = new
                {
                    activeProfile = _config.GetActiveWheelProfile(),
                    bridgeRunning = ArcadeWheelBridge.IsRunning,
                    steer = ArcadeWheelBridge.GetSnapshot() != null ? ArcadeWheelBridge.GetSnapshot().SteerOut : 0,
                    throttle = ArcadeWheelBridge.GetSnapshot() != null ? ArcadeWheelBridge.GetSnapshot().ThrottleOut : 0,
                    brake = ArcadeWheelBridge.GetSnapshot() != null ? ArcadeWheelBridge.GetSnapshot().BrakeOut : 0,
                    shaker = ArcadeWheelBridge.GetSnapshot() != null ? Math.Max((int)ArcadeWheelBridge.GetSnapshot().LargeMotor, (int)ArcadeWheelBridge.GetSnapshot().SmallMotor) : 0,
                    fanatecFound = ArcadeWheelBridge.GetSnapshot() != null ? ArcadeWheelBridge.GetSnapshot().FanatecFound : false,
                    rawButtons = ArcadeWheelBridge.GetSnapshot() != null ? ArcadeWheelBridge.GetSnapshot().RawButtons : 0
                },
                media = MediaManager.GetStatusJsonObj(),
                youtube = MediaManager.GetYouTubeStatusJsonObj(),
                deckButtons = deckBtns
            });
        }

        private string HandleBridgeRoute(string rawRoute)
        {
            string raw = (rawRoute ?? "").Trim();
            string path = raw;
            string query = "";
            int qIdx = raw.IndexOf('?');
            if (qIdx >= 0)
            {
                path = raw.Substring(0, qIdx).Trim().ToLowerInvariant();
                query = raw.Substring(qIdx + 1);
            }
            else
            {
                path = raw.ToLowerInvariant();
            }

            if (path == "/status")
            {
                return GetRichStatusJson();
            }

            if (path == "/deck/run" || path.StartsWith("/deck/run/"))
            {
                int deckIdx = -1;
                if (path.StartsWith("/deck/run/"))
                {
                    int.TryParse(path.Substring("/deck/run/".Length), out deckIdx);
                }
                else
                {
                    string[] qParts = query.Split('&');
                    foreach (string qp in qParts)
                    {
                        if (qp.StartsWith("index=", StringComparison.OrdinalIgnoreCase))
                        {
                            int.TryParse(qp.Substring(6), out deckIdx);
                        }
                    }
                }

                if (deckIdx >= 0)
                {
                    SafeUi(delegate { ExecuteDeckButton(deckIdx); });
                    return "{\"ok\":true,\"executed\":" + deckIdx + "}";
                }
            }

            if (path == "/audio/volup")
            {
                SafeUi(delegate
                {
                    float v = AudioManager.GetMasterVolume();
                    AudioManager.SetMasterVolume(Math.Min(1.0f, v + 0.04f));
                });
                return "{\"ok\":true,\"action\":\"volup\"}";
            }

            if (path == "/audio/voldown")
            {
                SafeUi(delegate
                {
                    float v = AudioManager.GetMasterVolume();
                    AudioManager.SetMasterVolume(Math.Max(0.0f, v - 0.04f));
                });
                return "{\"ok\":true,\"action\":\"voldown\"}";
            }

            if (path == "/audio/setvol")
            {
                int targetPercent = -1;
                string[] qParts = query.Split('&');
                foreach (string qp in qParts)
                {
                    if (qp.StartsWith("level=", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(qp.Substring(6), out targetPercent);
                    }
                }
                if (targetPercent >= 0 && targetPercent <= 100)
                {
                    SafeUi(delegate { AudioManager.SetMasterVolume(targetPercent / 100f); });
                    return "{\"ok\":true,\"level\":" + targetPercent + "}";
                }
            }

            if (path == "/nanoleaf/scene" || path == "/nanoleaf/setscene")
            {
                string targetScene = "";
                string[] qParts = query.Split('&');
                foreach (string qp in qParts)
                {
                    if (qp.StartsWith("name=", StringComparison.OrdinalIgnoreCase))
                    {
                        targetScene = Uri.UnescapeDataString(qp.Substring(5));
                    }
                }
                if (!string.IsNullOrEmpty(targetScene))
                {
                    NanoleafClient.SetEffectAsync(_config, targetScene, delegate(bool ok, string msg)
                    {
                        if (ok) LightingSyncService.TriggerImmediatePoll();
                        SafeUi(delegate
                        {
                            SetStatus(ok ? "Nanoleaf scene: " + targetScene : "Nanoleaf: " + msg);
                            RefreshNanoleafAsync();
                        });
                    });
                    return "{\"ok\":true,\"scene\":\"" + targetScene + "\"}";
                }
            }

            if (path == "/nanoleaf/brightness" || path == "/nanoleaf/setbrightness")
            {
                int targetBri = -1;
                string[] qParts = query.Split('&');
                foreach (string qp in qParts)
                {
                    if (qp.StartsWith("level=", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(qp.Substring(6), out targetBri);
                    }
                    else if (qp.StartsWith("val=", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(qp.Substring(4), out targetBri);
                    }
                }
                if (targetBri >= 0 && targetBri <= 100)
                {
                    NanoleafClient.SetBrightnessAsync(_config, targetBri, delegate(bool ok, string msg)
                    {
                        if (ok) LightingSyncService.TriggerImmediatePoll();
                        SafeUi(delegate
                        {
                            if (ok && _lastNanoleaf != null) _lastNanoleaf.Brightness = targetBri;
                            SetStatus(ok ? string.Format("Nanoleaf brightness: {0}%", targetBri) : "Nanoleaf: " + msg);
                            RefreshNanoleafAsync();
                        });
                    });
                    return "{\"ok\":true,\"brightness\":" + targetBri + "}";
                }
            }

            if (path == "/nanoleaf/color" || path == "/nanoleaf/setcolor")
            {
                string hexRaw = "";
                string[] qParts = query.Split('&');
                foreach (string qp in qParts)
                {
                    if (qp.StartsWith("hex=", StringComparison.OrdinalIgnoreCase))
                    {
                        hexRaw = Uri.UnescapeDataString(qp.Substring(4)).Trim();
                    }
                }
                if (!string.IsNullOrEmpty(hexRaw))
                {
                    if (!hexRaw.StartsWith("#")) hexRaw = "#" + hexRaw;
                    try
                    {
                        Color col = ColorTranslator.FromHtml(hexRaw);
                        int h, s, v;
                        PcRgbManager.RgbToHsv(col.R, col.G, col.B, out h, out s, out v);
                        string normHex = string.Format("#{0:X2}{1:X2}{2:X2}", col.R, col.G, col.B);
                        NanoleafClient.SetColorHsvAsync(_config, h, s, delegate(bool ok, string msg)
                        {
                            if (ok) LightingSyncService.TriggerImmediatePoll();
                            SafeUi(delegate
                            {
                                if (ok)
                                {
                                    _config.PcRgbColorHex = normHex;
                                    ConfigManager.Save(_config);
                                    SetStatus("Nanoleaf color -> " + normHex);
                                    RefreshNanoleafAsync();
                                }
                                else
                                {
                                    SetStatus("Nanoleaf color: " + msg);
                                }
                            });
                        });
                        return StreamDeckBridge.SerializeJson(new { ok = true, hex = normHex, hue = h, sat = s });
                    }
                    catch
                    {
                        return "{\"ok\":false,\"error\":\"Invalid hex color\"}";
                    }
                }
            }

            string route = path;
            SafeUi(delegate
            {
                if (route == "/profile/main") ActivateMasterProfile(ConfigManager.ProfileMain);
                else if (route == "/profile/f1") ActivateMasterProfile(ConfigManager.ProfileF1);
                else if (route == "/profile/galactic") ActivateMasterProfile(ConfigManager.ProfileGalactic);
                else if (route == "/profile/toggle")
                {
                    bool isMain = string.Equals(_config.ActiveProfile, ConfigManager.ProfileMain, StringComparison.OrdinalIgnoreCase);
                    ActivateMasterProfile(isMain ? ConfigManager.ProfileGalactic : ConfigManager.ProfileMain);
                }
                else if (route == "/audio/toggle") ToggleAudioQuick();
                else if (route == "/audio/main") SwitchAudioManual(ConfigManager.ProfileMain);
                else if (route == "/audio/f1") SwitchAudioManual(ConfigManager.ProfileF1);
                else if (route == "/audio/atmos") ToggleAtmosQuick();
                else if (route == "/audio/wake") WakeStage360Quick();
                else if (route == "/mic/ugreen/toggle") ToggleUgreenMicQuick();
                else if (route == "/mic/tonor/toggle") ToggleTonorMicQuick();
                else if (route == "/nanoleaf/toggle") ToggleNanoleafPower();
                else if (route == "/nanoleaf/syncrgb") SyncPcRgbToNanoleaf();
                else if (route == "/nanoleaf/syncpc/toggle") ToggleNanoleafMasterSync();
                else if (route == "/nanoleaf/syncpc/on") SetNanoleafMasterSync(true);
                else if (route == "/nanoleaf/syncpc/off") SetNanoleafMasterSync(false);
                else if (route == "/nanoleaf/syncpc/rescan") RescanOpenRgbDevices();
                else if (route == "/nanoleaf/app") SetStatus(HardwareAndProcessManager.LaunchOrFocusSimApp("nanoleaf", _config));
                else if (route == "/tv/volup") StepTvVolume(true);
                else if (route == "/tv/voldown") StepTvVolume(false);
                else if (route == "/tv/mute") ToggleTvMute();
                else if (route == "/tv/power") ToggleTvPower();
                else if (route == "/tv/on") ForceTvPowerOnQuick();
                else if (route == "/tv/off") ForceTvPowerOffQuick();
                else if (route == "/sim/arcade") ToggleArcadeBridgeQuick();
                else if (route == "/sim/simhub" || route == "/sim/simhub/launch" || route == "/sim/simhub/show")
                {
                    SetStatus(HardwareAndProcessManager.LaunchOrFocusSimApp("simhub", _config));
                    RefreshAudioAndHardware();
                }
                else if (route == "/sim/simhub/toggle")
                {
                    SetStatus(HardwareAndProcessManager.ToggleSimApp("simhub", _config));
                    RefreshAudioAndHardware();
                }
                else if (route == "/sim/fanatec")
                {
                    SetStatus(HardwareAndProcessManager.LaunchOrFocusSimApp("fanatec", _config));
                    RefreshAudioAndHardware();
                }
                else if (route == "/sim/crewchief")
                {
                    SetStatus(HardwareAndProcessManager.LaunchOrFocusSimApp("crewchief", _config));
                    RefreshAudioAndHardware();
                }
                else if (route == "/tv/source") SendTvActionQuick("Source Menu Bar");
                else if (route == "/tv/arc")
                {
                    if (_cmbTvSource != null && _cmbTvSource.Items.Contains("Cycle HDMI (Sky / FireTV / ARC)"))
                    {
                        _cmbTvSource.SelectedItem = "Cycle HDMI (Sky / FireTV / ARC)";
                    }
                    SendTvActionQuick("Cycle HDMI (Sky / FireTV / ARC)");
                }
                else if (route == "/hud/toggle") ToggleHudVisibility();
                else if (route == "/hud/show")
                {
                    Show();
                    WindowState = FormWindowState.Normal;
                    Activate();
                }
                else if (route == "/hud/hide")
                {
                    MinimizeToTray();
                }
                else if (route == "/hud/wheel")
                {
                    GalacticWheelHudForm.ShowHud(_config, this);
                }
                else if (route == "/hud/wheel/close" || route == "/hud/wheel/hide")
                {
                    GalacticWheelHudForm.CloseHud();
                }
                else if (route == "/hud/wheel/toggle")
                {
                    GalacticWheelHudForm.ToggleHud(_config, this);
                }
                else if (route == "/wheel/profile/toggle")
                {
                    string currentWheel = _config.GetActiveWheelProfile();
                    string nextWheel = string.Equals(currentWheel, AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase)
                        ? AppConfig.WHEEL_FORMULA_V25
                        : AppConfig.WHEEL_CSL_GT3;
                    _config.SetActiveWheelProfile(nextWheel);
                    ConfigManager.Save(_config);
                    SetStatus("Switched active wheel to " + nextWheel);
                }
                else if (route == "/wheel/profile/gt3")
                {
                    _config.SetActiveWheelProfile(AppConfig.WHEEL_CSL_GT3);
                    ConfigManager.Save(_config);
                    SetStatus("Switched active wheel to " + AppConfig.WHEEL_CSL_GT3);
                }
                else if (route == "/wheel/profile/formula")
                {
                    _config.SetActiveWheelProfile(AppConfig.WHEEL_FORMULA_V25);
                    ConfigManager.Save(_config);
                    SetStatus("Switched active wheel to " + AppConfig.WHEEL_FORMULA_V25);
                }
                else if (route == "/media/playpause" || route == "/spotify/playpause")
                {
                    MediaManager.TogglePlayPause();
                    SetStatus("Media: Play/Pause toggled");
                }
                else if (route == "/media/next" || route == "/spotify/next")
                {
                    MediaManager.NextTrack();
                    SetStatus("Media: Next track");
                }
                else if (route == "/media/prev" || route == "/spotify/prev")
                {
                    MediaManager.PreviousTrack();
                    SetStatus("Media: Previous track");
                }
                else if (route == "/media/launch" || route == "/spotify/launch")
                {
                    MediaManager.LaunchOrFocusSpotify();
                    SetStatus("Opening Spotify");
                }
                else if (route == "/youtube/playpause")
                {
                    MediaManager.YouTubeTogglePlayPause();
                    SetStatus("YouTube: Play/Pause toggled");
                }
                else if (route == "/youtube/next")
                {
                    MediaManager.YouTubeNext();
                    SetStatus("YouTube: Next video");
                }
                else if (route == "/youtube/prev")
                {
                    MediaManager.YouTubePrevious();
                    SetStatus("YouTube: Previous video");
                }
                else if (route == "/youtube/rewind")
                {
                    MediaManager.YouTubeSeekRelative(-10);
                    SetStatus("YouTube: Rewind 10s");
                }
                else if (route == "/youtube/forward")
                {
                    MediaManager.YouTubeSeekRelative(10);
                    SetStatus("YouTube: Forward 10s");
                }
                else if (route == "/youtube/launch")
                {
                    MediaManager.LaunchOrFocusYouTube("https://www.youtube.com");
                    SetStatus("Opening YouTube");
                }
                else if (route == "/tablet/wake")
                {
                    TabletManager.WakeTablet();
                    SetStatus("Tablet: Wake command sent");
                }
                else if (route == "/tablet/sleep")
                {
                    TabletManager.SleepTablet();
                    SetStatus("Tablet: Sleep command sent");
                }
                else if (route == "/tablet/toggle")
                {
                    TabletManager.ToggleTabletScreen();
                    SetStatus("Tablet: Screen toggle command sent");
                }
                else if (route == "/exit")
                {
                    Close();
                }
            });

            return "{\"ok\":true,\"route\":\"" + route + "\"}";
        }

        private byte[] HandleBridgeImageRoute(string rawPath, out string contentType)
        {
            contentType = "image/jpeg";
            try
            {
                string raw = (rawPath ?? "").Trim();
                string query = "";
                int qIdx = raw.IndexOf('?');
                if (qIdx >= 0)
                {
                    query = raw.Substring(qIdx + 1);
                }

                int index = -1;
                string[] parts = query.Split('&');
                foreach (string p in parts)
                {
                    if (p.StartsWith("index=", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(p.Substring(6), out index);
                    }
                }

                if (index >= 0)
                {
                    List<DeckButtonConfig> buttons = GetActiveDeckButtons();
                    if (index < buttons.Count)
                    {
                        DeckButtonConfig btn = buttons[index];
                        string artPath = PcRgbManager.ResolveGameArtworkPath(btn);
                        if (!string.IsNullOrEmpty(artPath) && File.Exists(artPath))
                        {
                            if (artPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                            {
                                contentType = "image/png";
                            }
                            return File.ReadAllBytes(artPath);
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_TOGGLE_HUD)
                {
                    ToggleHudVisibility();
                }
                else if (id == HOTKEY_SWAP_PROFILE)
                {
                    bool isF1 = string.Equals(_config.ActiveProfile, ConfigManager.ProfileF1, StringComparison.OrdinalIgnoreCase);
                    ActivateMasterProfile(isF1 ? ConfigManager.ProfileMain : ConfigManager.ProfileF1);
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                _config.WindowX = Location.X;
                _config.WindowY = Location.Y;
                ConfigManager.Save(_config);
            }
            catch
            {
            }

            try
            {
                UnregisterHotKey(Handle, HOTKEY_TOGGLE_HUD);
                UnregisterHotKey(Handle, HOTKEY_SWAP_PROFILE);
            }
            catch
            {
            }

            if (_refreshTimer != null) _refreshTimer.Stop();
            if (_cursorGuardTimer != null) _cursorGuardTimer.Stop();
            if (_bridge != null) _bridge.Dispose();
            LightingSyncService.Stop();
            TabletManager.Shutdown();
            MediaManager.Stop();
            if (_trayIcon != null) _trayIcon.Visible = false;
            ArcadeWheelBridge.Stop();
            if (_deckButtons != null)
            {
                for (int i = 0; i < _deckButtons.Length; i++)
                {
                    if (_deckButtons[i] != null && _deckButtons[i].BackgroundImage != null)
                    {
                        Image img = _deckButtons[i].BackgroundImage;
                        _deckButtons[i].BackgroundImage = null;
                        img.Dispose();
                    }
                }
            }
            StreamDeckBridge.StopHelpers();

            base.OnFormClosing(e);
        }

        private void MinimizeToTray()
        {
            Hide();
            if (_trayIcon != null)
            {
                try
                {
                    _trayIcon.ShowBalloonTip(2000, "Gaming Rig Controller", "Minimized to System Tray. Click tray icon or press Ctrl+Alt+F12 to reopen.", ToolTipIcon.Info);
                }
                catch
                {
                }
            }
        }

        private void ToggleHudVisibility()
        {
            if (Visible)
            {
                Hide();
            }
            else
            {
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
                RefreshLiveState(true);
            }
        }

        private void SafeUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            try
            {
                BeginInvoke(action);
            }
            catch
            {
            }
        }

        private void SetStatus(string text)
        {
            if (_lblStatusBar != null)
            {
                _lblStatusBar.Text = text ?? "";
            }
        }

        private void DragWindowMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
                _config.WindowX = Location.X;
                _config.WindowY = Location.Y;
                ConfigManager.Save(_config);
            }
        }

        private static Font UiFont(float pointSize, FontStyle style = FontStyle.Regular)
        {
            return new Font("Segoe UI", pointSize * 1.33f, style, GraphicsUnit.Pixel);
        }

        private Panel CreateSectionPanel(string title, int x, int y, int w, int h)
        {
            Panel section = new Panel();
            section.Location = new Point(x, y);
            section.Size = new Size(w, h);
            section.BackColor = Color.FromArgb(16, 20, 27);
            section.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen borderPen = new Pen(BorderDark, 1f))
                {
                    e.Graphics.DrawRectangle(borderPen, 0, 0, section.Width - 1, section.Height - 1);
                    e.Graphics.DrawLine(borderPen, 0, 24, section.Width - 1, 24);
                }
                using (SolidBrush headerBg = new SolidBrush(Color.FromArgb(26, 33, 44)))
                {
                    e.Graphics.FillRectangle(headerBg, 1, 1, section.Width - 2, 23);
                }
                using (SolidBrush accentBar = new SolidBrush(AccentCyan))
                {
                    e.Graphics.FillRectangle(accentBar, 1, 1, 3, 23);
                }
            };

            Label lbl = new Label();
            lbl.Text = title;
            lbl.Font = UiFont(7.8f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(235, 240, 246);
            lbl.BackColor = Color.FromArgb(26, 33, 44);
            lbl.UseMnemonic = false;
            lbl.Location = new Point(10, 4);
            lbl.Size = new Size(w - 20, 17);
            section.Controls.Add(lbl);

            Controls.Add(section);
            return section;
        }

        private static Button MakeFlatButton(string text, int x, int y, int w, int h, Color bg)
        {
            Button b = new Button();
            b.Text = text;
            b.UseMnemonic = false;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.BackColor = bg;
            b.ForeColor = TextPrimary;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Cursor = Cursors.Hand;
            return b;
        }

        private static Label MakeMonitorBadge(string text, int x, int y, int w)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = UiFont(7.5f, FontStyle.Bold);
            lbl.TextAlign = ContentAlignment.MiddleCenter;
            lbl.UseMnemonic = false;
            lbl.Location = new Point(x, y);
            lbl.Size = new Size(w, 24);
            lbl.BackColor = Color.FromArgb(33, 38, 45);
            lbl.ForeColor = TextMuted;
            return lbl;
        }

        private static void StyleSimAppButton(Button btn, bool running)
        {
            btn.BackColor = running ? Color.FromArgb(18, 46, 32) : Color.FromArgb(33, 38, 45);
            btn.ForeColor = running ? AccentGreen : TextPrimary;
        }

        private static Color ParseColor(string hex, Color fallback)
        {
            try
            {
                if (!string.IsNullOrEmpty(hex))
                {
                    return ColorTranslator.FromHtml(hex);
                }
            }
            catch
            {
            }
            return fallback;
        }

        private static Icon CreateRigTrayIcon()
        {
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null)
                {
                    return exeIcon;
                }
            }
            catch
            {
            }

            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (Brush bg = new SolidBrush(Color.FromArgb(13, 17, 23)))
                {
                    g.FillEllipse(bg, 1, 1, 30, 30);
                }
                using (Pen cyanPen = new Pen(AccentCyan, 3f))
                {
                    g.DrawArc(cyanPen, 4, 4, 24, 24, 140, 130);
                }
                using (Pen redPen = new Pen(AccentF1Red, 3f))
                {
                    g.DrawArc(redPen, 4, 4, 24, 24, 280, 120);
                }
                using (Brush center = new SolidBrush(Color.White))
                {
                    g.FillEllipse(center, 12, 12, 8, 8);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
