using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace GamingRigController
{
    public class GalacticWheelHudForm : Form
    {
        private static GalacticWheelHudForm _instance;
        private readonly AppConfig _cfg;
        private readonly Timer _liveTimer;
        private bool _isDragging;
        private Point _dragStart;

        private Button _btnSnapDell;
        private Button _btnAlwaysOnTop;
        private Button _btnMapMode;
        private Button _btnSwitchWheel;
        private Button _btnOpenConfig;
        private Button _btnClose;

        private bool _isMapMode;
        private int _mapDetectedBtn;
        private HudControlNode _selectedNodeForMapping;
        private string _mapBannerMessage = "Press any wheel button or pedal to detect...";
        private Color _mapBannerColor = Color.FromArgb(0, 240, 255);

        private static Image _wheelFormulaImage;
        private static Image _wheelGt3Image;
        private static readonly object _imgLock = new object();

        // Bounding boxes in the 1024x682 transparent source PNGs
        private static readonly RectangleF WheelSrcBoundsFormula = new RectangleF(220f, 160f, 584f, 370f);
        private static readonly RectangleF WheelSrcBoundsGt3 = new RectangleF(215f, 172f, 592f, 337f);

        private RectangleF GetCurrentWheelSrcBounds()
        {
            return string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase)
                ? WheelSrcBoundsGt3
                : WheelSrcBoundsFormula;
        }

        private string GetWheelButtonLabel()
        {
            return string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase)
                ? "🏎 GT3 Rim ▾"
                : "🏎 Formula ▾";
        }

        private int _lastActiveBtn = -1;
        private DateTime _lastActiveTime = DateTime.MinValue;

        public static bool IsOpen
        {
            get { return _instance != null && !_instance.IsDisposed && _instance.Visible; }
        }

        public static void CloseHud()
        {
            if (_instance != null && !_instance.IsDisposed)
            {
                try { _instance.Close(); } catch { }
                _instance = null;
            }
        }

        public static void ToggleHud(AppConfig cfg, IWin32Window owner = null)
        {
            if (IsOpen)
            {
                CloseHud();
            }
            else
            {
                ShowHud(cfg, owner);
            }
        }

        public static void ShowHud(AppConfig cfg, IWin32Window owner = null)
        {
            if (_instance == null || _instance.IsDisposed)
            {
                _instance = new GalacticWheelHudForm(cfg);
                _instance.Show();
            }
            else
            {
                if (_instance.WindowState == FormWindowState.Minimized)
                {
                    _instance.WindowState = FormWindowState.Normal;
                }
                _instance.PositionOnDellHudOrCenter();
                _instance.BringToFront();
                _instance.Activate();
            }
        }

        public GalacticWheelHudForm(AppConfig cfg)
        {
            _cfg = cfg;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);

            Text = "Galactic Racer - Fanatec Cockpit HUD";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(1300, 800);
            MinimumSize = new Size(1060, 680);
            BackColor = Color.FromArgb(10, 14, 22);
            ForeColor = Color.FromArgb(230, 237, 243);
            TopMost = true;
            ShowInTaskbar = true;

            EnsureWheelImagesLoaded();

            PositionOnDellHudOrCenter();
            InitHeaderButtons();

            _liveTimer = new Timer();
            _liveTimer.Interval = 25; // 40 FPS double-buffered smooth render
            _liveTimer.Tick += delegate { Invalidate(); };
            _liveTimer.Start();

            MouseDown += Form_MouseDown;
            MouseMove += Form_MouseMove;
            MouseUp += Form_MouseUp;
        }

        private static void EnsureWheelImagesLoaded()
        {
            if (_wheelFormulaImage != null && _wheelGt3Image != null) return;
            lock (_imgLock)
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;

                if (_wheelFormulaImage == null)
                {
                    try
                    {
                        using (Stream stream = asm.GetManifestResourceStream("formula_v25.png"))
                        {
                            if (stream != null) _wheelFormulaImage = Image.FromStream(stream);
                        }
                    }
                    catch { }
                    if (_wheelFormulaImage == null)
                    {
                        string srcPath = Path.Combine(baseDir, "src", "formula_v25.png");
                        string localPath = Path.Combine(baseDir, "formula_v25.png");
                        if (File.Exists(srcPath)) _wheelFormulaImage = Image.FromFile(srcPath);
                        else if (File.Exists(localPath)) _wheelFormulaImage = Image.FromFile(localPath);
                    }
                }

                if (_wheelGt3Image == null)
                {
                    try
                    {
                        using (Stream stream = asm.GetManifestResourceStream("csl_gt3.png"))
                        {
                            if (stream != null) _wheelGt3Image = Image.FromStream(stream);
                        }
                    }
                    catch { }
                    if (_wheelGt3Image == null)
                    {
                        string srcPath = Path.Combine(baseDir, "src", "csl_gt3.png");
                        string localPath = Path.Combine(baseDir, "csl_gt3.png");
                        if (File.Exists(srcPath)) _wheelGt3Image = Image.FromFile(srcPath);
                        else if (File.Exists(localPath)) _wheelGt3Image = Image.FromFile(localPath);
                    }
                }
            }
        }

        private Image GetActiveWheelImage()
        {
            EnsureWheelImagesLoaded();
            return string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase)
                ? (_wheelGt3Image ?? _wheelFormulaImage)
                : (_wheelFormulaImage ?? _wheelGt3Image);
        }

        private void InitHeaderButtons()
        {
            _btnSnapDell = CreateHeaderButton("⛶ Snap HUD", 96);
            _btnSnapDell.Click += delegate { SnapToDellHud(); };

            _btnAlwaysOnTop = CreateHeaderButton("📌 Top: ON", 76);
            _btnAlwaysOnTop.Click += delegate
            {
                TopMost = !TopMost;
                _btnAlwaysOnTop.Text = TopMost ? "📌 Top: ON" : "📌 Top: OFF";
                _btnAlwaysOnTop.ForeColor = TopMost ? Color.FromArgb(0, 240, 255) : Color.FromArgb(139, 148, 158);
            };

            _btnMapMode = CreateHeaderButton("🎯 Remap", 86);
            _btnMapMode.Click += delegate
            {
                _isMapMode = !_isMapMode;
                if (_isMapMode)
                {
                    _btnMapMode.Text = "🎯 Mapping";
                    _btnMapMode.BackColor = Color.FromArgb(40, 32, 10);
                    _btnMapMode.ForeColor = Color.FromArgb(255, 232, 31);
                    _btnMapMode.FlatAppearance.BorderColor = Color.FromArgb(255, 232, 31);
                    _mapBannerMessage = "🎯 MAPPING MODE: Press any wheel button to detect, then click its circle or badge to bind!";
                    _mapBannerColor = Color.FromArgb(255, 232, 31);
                    _mapDetectedBtn = 0;
                    _selectedNodeForMapping = null;
                }
                else
                {
                    _btnMapMode.Text = "🎯 Remap";
                    _btnMapMode.BackColor = Color.FromArgb(18, 24, 34);
                    _btnMapMode.ForeColor = Color.FromArgb(0, 240, 255);
                    _btnMapMode.FlatAppearance.BorderColor = Color.FromArgb(36, 50, 70);
                    _selectedNodeForMapping = null;
                    _mapDetectedBtn = 0;
                }
                Invalidate();
            };

            _btnSwitchWheel = CreateHeaderButton(GetWheelButtonLabel(), 112);
            _btnSwitchWheel.BackColor = Color.FromArgb(20, 32, 48);
            _btnSwitchWheel.ForeColor = Color.FromArgb(0, 240, 255);
            _btnSwitchWheel.FlatAppearance.BorderColor = Color.FromArgb(0, 180, 255);
            _btnSwitchWheel.Click += delegate
            {
                ContextMenuStrip cms = new ContextMenuStrip();
                cms.BackColor = Color.FromArgb(18, 24, 34);
                cms.ForeColor = Color.FromArgb(230, 237, 243);

                ToolStripMenuItem itemGt3 = new ToolStripMenuItem("Fanatec CSL Steering Wheel GT3 (McLaren GT3 V2)");
                itemGt3.Checked = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase);
                itemGt3.Click += delegate
                {
                    _cfg.SetActiveWheelProfile(AppConfig.WHEEL_CSL_GT3);
                    ConfigManager.Save(_cfg);
                    _btnSwitchWheel.Text = GetWheelButtonLabel();
                    Invalidate();
                };
                cms.Items.Add(itemGt3);

                ToolStripMenuItem itemFormula = new ToolStripMenuItem("Fanatec ClubSport Formula V2.5 (+ Podium APM)");
                itemFormula.Checked = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_FORMULA_V25, StringComparison.OrdinalIgnoreCase);
                itemFormula.Click += delegate
                {
                    _cfg.SetActiveWheelProfile(AppConfig.WHEEL_FORMULA_V25);
                    ConfigManager.Save(_cfg);
                    _btnSwitchWheel.Text = GetWheelButtonLabel();
                    Invalidate();
                };
                cms.Items.Add(itemFormula);

                cms.Show(_btnSwitchWheel, new Point(0, _btnSwitchWheel.Height + 2));
            };

            _btnOpenConfig = CreateHeaderButton("⚙ Config", 82);
            _btnOpenConfig.Click += delegate
            {
                using (ArcadeWheelDialog dlg = new ArcadeWheelDialog(_cfg))
                {
                    dlg.ShowDialog(this);
                }
                _btnSwitchWheel.Text = GetWheelButtonLabel();
                Invalidate();
            };

            _btnClose = CreateHeaderButton("✕", 34);
            _btnClose.ForeColor = Color.FromArgb(255, 90, 90);
            _btnClose.Click += delegate { Close(); };

            Controls.AddRange(new Control[] { _btnSnapDell, _btnAlwaysOnTop, _btnMapMode, _btnSwitchWheel, _btnOpenConfig, _btnClose });
            LayoutHeaderButtons();
            Resize += delegate { LayoutHeaderButtons(); };
        }

        private Button CreateHeaderButton(string text, int width)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Size = new Size(width, 24);
            btn.FlatStyle = FlatStyle.Flat;
            btn.Font = new Font("Segoe UI", 7.8f, FontStyle.Bold);
            btn.BackColor = Color.FromArgb(18, 24, 34);
            btn.ForeColor = Color.FromArgb(0, 240, 255);
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(36, 50, 70);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private void LayoutHeaderButtons()
        {
            int right = ClientSize.Width - 10;
            if (_btnClose != null)
            {
                _btnClose.Location = new Point(right - _btnClose.Width, 8);
                right -= _btnClose.Width + 6;
            }
            if (_btnOpenConfig != null)
            {
                _btnOpenConfig.Location = new Point(right - _btnOpenConfig.Width, 8);
                right -= _btnOpenConfig.Width + 6;
            }
            if (_btnSwitchWheel != null)
            {
                _btnSwitchWheel.Location = new Point(right - _btnSwitchWheel.Width, 8);
                right -= _btnSwitchWheel.Width + 6;
            }
            if (_btnMapMode != null)
            {
                _btnMapMode.Location = new Point(right - _btnMapMode.Width, 8);
                right -= _btnMapMode.Width + 6;
            }
            if (_btnAlwaysOnTop != null)
            {
                _btnAlwaysOnTop.Location = new Point(right - _btnAlwaysOnTop.Width, 8);
                right -= _btnAlwaysOnTop.Width + 6;
            }
            if (_btnSnapDell != null)
            {
                _btnSnapDell.Location = new Point(right - _btnSnapDell.Width, 8);
            }
        }

        private void PositionOnDellHudOrCenter()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int x = wa.Left + Math.Max(10, (wa.Width - Width) / 2);
            int y = wa.Top + Math.Max(10, (wa.Height - Height) / 2);
            Location = new Point(x, y);

            Screen dell = FindDellHudScreen();
            if (_btnSnapDell != null)
            {
                _btnSnapDell.Text = (dell != null) ? "⛶ Snap HUD" : "⛶ Center";
            }
        }

        public void SnapToDellHud()
        {
            Screen dell = FindDellHudScreen();
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;

            // If currently on Dell screen (Y < 0), toggle to Primary screen center
            if (dell != null && Location.Y < 0)
            {
                ClientSize = new Size(1300, 800);
                int px = wa.Left + Math.Max(10, (wa.Width - Width) / 2);
                int py = wa.Top + Math.Max(10, (wa.Height - Height) / 2);
                Location = new Point(px, py);
                if (_btnSnapDell != null) _btnSnapDell.Text = "⛶ Snap HUD";
                return;
            }

            // If currently on Primary screen, snap to Dell screen
            if (dell != null)
            {
                ClientSize = new Size(1280, 720);
                Location = new Point(dell.Bounds.X, dell.Bounds.Y);
                if (_btnSnapDell != null) _btnSnapDell.Text = "⛶ Main Screen";
            }
            else
            {
                ClientSize = new Size(1300, 800);
                int x = wa.Left + Math.Max(10, (wa.Width - Width) / 2);
                int y = wa.Top + Math.Max(10, (wa.Height - Height) / 2);
                Location = new Point(x, y);
                MessageBox.Show(this,
                    "Dell 24\" HUD monitor is not currently active.\n\nWindow has been centered on your Primary display.",
                    "Galactic Wheel HUD",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        public static Screen FindDellHudScreen()
        {
            foreach (Screen s in Screen.AllScreens)
            {
                if (!s.Primary && s.Bounds.Y < 0)
                {
                    return s;
                }
            }
            return null;
        }

        private static float GetBadgeY(int index, int totalCount, int formH)
        {
            float badgeH = 38f;
            float startY = 66f;
            float endY = formH - 64f - badgeH;
            if (totalCount <= 1) return startY;
            float step = (endY - startY) / (totalCount - 1);
            return startY + index * step;
        }

        private RectangleF GetWheelDstRect()
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            RectangleF srcBounds = GetCurrentWheelSrcBounds();
            float scale = Math.Min((w - 560f) / srcBounds.Width, (h - 130f) / srcBounds.Height);
            if (scale < 0.65f) scale = 0.65f;
            if (scale > 1.35f) scale = 1.35f;

            float dstW = srcBounds.Width * scale;
            float dstH = srcBounds.Height * scale;
            float dstX = (w - dstW) / 2f;
            float dstY = (h - dstH) / 2f + 8f;
            return new RectangleF(dstX, dstY, dstW, dstH);
        }

        private void Form_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (e.Y <= 36)
                {
                    _isDragging = true;
                    _dragStart = e.Location;
                    return;
                }

                HudControlNode clickedNode = FindClickedNode(e.Location);
                if (clickedNode != null)
                {
                    if (_isMapMode)
                    {
                        HandleNodeClickedInMapMode(clickedNode);
                    }
                    else
                    {
                        int effectiveBtn = clickedNode.GetEffectiveBtnNum(_cfg);
                        using (ArcadeWheelDialog dlg = new ArcadeWheelDialog(_cfg, effectiveBtn > 0 ? effectiveBtn : 1))
                        {
                            dlg.ShowDialog(this);
                        }
                    }
                    Invalidate();
                }
            }
        }

        private void HandleNodeClickedInMapMode(HudControlNode clickedNode)
        {
            if (clickedNode == null) return;

            if (_mapDetectedBtn > 0)
            {
                // Flow A: Button was pressed on wheel, user clicked dot/badge to bind it
                if (_cfg.ArcadeLocationMap == null) _cfg.ArcadeLocationMap = new Dictionary<string, int>();
                List<string> toRemove = new List<string>();
                foreach (var kvp in _cfg.ArcadeLocationMap)
                {
                    if (kvp.Value == _mapDetectedBtn && kvp.Key != clickedNode.Name) toRemove.Add(kvp.Key);
                }
                for (int i = 0; i < toRemove.Count; i++) _cfg.ArcadeLocationMap.Remove(toRemove[i]);

                _cfg.ArcadeLocationMap[clickedNode.Name] = _mapDetectedBtn;
                ConfigManager.Save(_cfg);
                _mapBannerMessage = string.Format("✅ SUCCESS: Bound Button #{0} ➜ [{1}]! Saved to config.", _mapDetectedBtn, clickedNode.Name);
                _mapBannerColor = Color.FromArgb(0, 255, 140);
                _mapDetectedBtn = 0;
                _selectedNodeForMapping = null;
            }
            else
            {
                // Flow B: User clicked location dot/badge first, now waiting for wheel button press
                _selectedNodeForMapping = clickedNode;
                _mapBannerMessage = string.Format("🎯 SELECTED [{0}]. Press the physical button on your wheel now!", clickedNode.Name);
                _mapBannerColor = Color.FromArgb(255, 232, 31);
            }
            Invalidate();
        }

        private HudControlNode FindClickedNode(Point pt)
        {
            float badgeW = 230f;
            float badgeH = 38f;
            int formW = ClientSize.Width;
            int formH = ClientSize.Height;
            RectangleF dstRect = GetWheelDstRect();
            HudControlNode[] leftNodes = GetActiveLeftNodes();
            HudControlNode[] rightNodes = GetActiveRightNodes();

            // Check Left nodes (badge card or physical wheel dot)
            float leftX = 18f;
            for (int i = 0; i < leftNodes.Length; i++)
            {
                HudControlNode node = leftNodes[i];
                float badgeY = GetBadgeY(i, leftNodes.Length, formH);
                RectangleF r = new RectangleF(leftX, badgeY, badgeW, badgeH);
                if (r.Contains(pt)) return node;

                float sx = MapCoordX(node.Px, dstRect);
                float sy = MapCoordY(node.Py, dstRect);
                float dx = pt.X - sx;
                float dy = pt.Y - sy;
                if ((dx * dx + dy * dy) <= 24f * 24f) return node;
            }

            // Check Right nodes (badge card or physical wheel dot)
            float rightX = formW - badgeW - 18f;
            for (int i = 0; i < rightNodes.Length; i++)
            {
                HudControlNode node = rightNodes[i];
                float badgeY = GetBadgeY(i, rightNodes.Length, formH);
                RectangleF r = new RectangleF(rightX, badgeY, badgeW, badgeH);
                if (r.Contains(pt)) return node;

                float sx = MapCoordX(node.Px, dstRect);
                float sy = MapCoordY(node.Py, dstRect);
                float dx = pt.X - sx;
                float dy = pt.Y - sy;
                if ((dx * dx + dy * dy) <= 24f * 24f) return node;
            }

            return null;
        }

        private void Form_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging)
            {
                Point diff = new Point(e.X - _dragStart.X, e.Y - _dragStart.Y);
                Location = new Point(Location.X + diff.X, Location.Y + diff.Y);
            }
        }

        private void Form_MouseUp(object sender, MouseEventArgs e)
        {
            _isDragging = false;
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            const int HTCLIENT = 1;
            const int HTLEFT = 10;
            const int HTRIGHT = 11;
            const int HTTOP = 12;
            const int HTTOPLEFT = 13;
            const int HTTOPRIGHT = 14;
            const int HTBOTTOM = 15;
            const int HTBOTTOMLEFT = 16;
            const int HTBOTTOMRIGHT = 17;

            base.WndProc(ref m);

            if (m.Msg == WM_NCHITTEST && (int)m.Result == HTCLIENT)
            {
                int rawX = (short)(m.LParam.ToInt32() & 0xFFFF);
                int rawY = (short)((m.LParam.ToInt32() >> 16) & 0xFFFF);
                Point pt = PointToClient(new Point(rawX, rawY));
                const int grip = 7;

                bool left = pt.X <= grip;
                bool right = pt.X >= ClientSize.Width - grip;
                bool top = pt.Y <= grip;
                bool bottom = pt.Y >= ClientSize.Height - grip;

                if (top && left) m.Result = (IntPtr)HTTOPLEFT;
                else if (top && right) m.Result = (IntPtr)HTTOPRIGHT;
                else if (bottom && left) m.Result = (IntPtr)HTBOTTOMLEFT;
                else if (bottom && right) m.Result = (IntPtr)HTBOTTOMRIGHT;
                else if (left) m.Result = (IntPtr)HTLEFT;
                else if (right) m.Result = (IntPtr)HTRIGHT;
                else if (top) m.Result = (IntPtr)HTTOP;
                else if (bottom) m.Result = (IntPtr)HTBOTTOM;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (_liveTimer != null)
            {
                _liveTimer.Stop();
                _liveTimer.Dispose();
            }
            if (_instance == this)
            {
                _instance = null;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int w = ClientSize.Width;
            int h = ClientSize.Height;

            // 1. Sci-Fi Background Gradient & Grid
            DrawSciFiBackground(g, w, h);

            // 2. Sci-Fi Frame & Telemetry Header
            DrawSciFiFrameAndHeader(g, w, h);

            if (_isMapMode)
            {
                DrawMapModeBanner(g, w, h);
            }

            // 3. Live Bridge Telemetry Snapshot
            ArcadeBridgeSnapshot snap = ArcadeWheelBridge.GetSnapshot();
            uint rawBtns = (uint)snap.RawButtons;
            short steer = (short)snap.SteerOut;
            byte trigR = (byte)snap.ThrottleOut;
            byte trigL = (byte)snap.BrakeOut;

            // Track most recently pressed button for HUD banner
            int currentPressedBtn = 0;
            for (int b = 0; b < 32; b++)
            {
                if ((rawBtns & (1u << b)) != 0)
                {
                    _lastActiveBtn = b + 1;
                    _lastActiveTime = DateTime.UtcNow;
                    currentPressedBtn = b + 1;
                    break;
                }
            }

            if (_isMapMode && currentPressedBtn > 0)
            {
                if (_selectedNodeForMapping != null)
                {
                    // Flow B: User selected a node first, now pressed a wheel button!
                    if (_cfg.ArcadeLocationMap == null) _cfg.ArcadeLocationMap = new Dictionary<string, int>();
                    List<string> toRemove = new List<string>();
                    foreach (var kvp in _cfg.ArcadeLocationMap)
                    {
                        if (kvp.Value == currentPressedBtn && kvp.Key != _selectedNodeForMapping.Name) toRemove.Add(kvp.Key);
                    }
                    for (int i = 0; i < toRemove.Count; i++) _cfg.ArcadeLocationMap.Remove(toRemove[i]);

                    _cfg.ArcadeLocationMap[_selectedNodeForMapping.Name] = currentPressedBtn;
                    ConfigManager.Save(_cfg);
                    _mapBannerMessage = string.Format("✅ BOUND Button #{0} ➜ [{1}]! Saved to config.", currentPressedBtn, _selectedNodeForMapping.Name);
                    _mapBannerColor = Color.FromArgb(0, 255, 140);
                    _selectedNodeForMapping = null;
                    _mapDetectedBtn = 0;
                }
                else
                {
                    // Flow A: Button pressed first!
                    _mapDetectedBtn = currentPressedBtn;
                    string locName = FindNodeNameForBtn(currentPressedBtn);
                    _mapBannerMessage = !string.IsNullOrEmpty(locName)
                        ? string.Format("🎯 BUTTON #{0} DETECTED (Current: {1})! Click circle or badge to re-bind.", currentPressedBtn, locName)
                        : string.Format("🎯 BUTTON #{0} DETECTED! Click circle or badge on screen to bind location.", currentPressedBtn);
                    _mapBannerColor = Color.FromArgb(0, 255, 140);
                }
            }
            else if (_isMapMode && currentPressedBtn == 0 && _selectedNodeForMapping == null && _mapDetectedBtn == 0)
            {
                if (trigR > 25)
                {
                    _mapBannerMessage = string.Format("⚡ GAS PEDAL PRESSED ({0}% RT)! Gas pedal is permanently mapped to Xbox RT.", trigR * 100 / 255);
                    _mapBannerColor = Color.FromArgb(0, 255, 140);
                }
                else if (trigL > 25)
                {
                    _mapBannerMessage = string.Format("⚡ BRAKE PEDAL PRESSED ({0}% LT)! Brake pedal is permanently mapped to Xbox LT.", trigL * 100 / 255);
                    _mapBannerColor = Color.FromArgb(232, 17, 35);
                }
            }

            // 4. Calculate Wheel Destination Rectangle
            RectangleF dstRect = GetWheelDstRect();

            // 5. Render Authentic Wheel Image (Formula V2.5 or CSL GT3)
            Image activeImg = GetActiveWheelImage();
            RectangleF srcBounds = GetCurrentWheelSrcBounds();
            if (activeImg != null)
            {
                g.DrawImage(activeImg, dstRect, srcBounds, GraphicsUnit.Pixel);
            }
            else
            {
                // Fallback procedural rim if image not yet loaded
                DrawProceduralWheelFallback(g, dstRect);
            }

            // 6. Draw Live Interactive Overlays (OLED, RevLEDs, Rotary Indicators)
            DrawLiveWheelOverlays(g, dstRect, steer, trigR, rawBtns);

            // 7. Draw Button Callouts & Xbox Badges (Completely Non-Overlapping Layout)
            DrawButtonMappingOverlay(g, w, h, dstRect, rawBtns, trigL, trigR);

            // 8. Footer Gauges (Brake, Steer Angle, Throttle, and Live Button Banner)
            DrawFooterGauges(g, w, h, steer, trigL, trigR, snap.FanatecFound, snap.StatusText);
        }

        private void DrawSciFiBackground(Graphics g, int w, int h)
        {
            using (LinearGradientBrush bg = new LinearGradientBrush(
                new Point(0, 0), new Point(0, h),
                Color.FromArgb(10, 14, 22),
                Color.FromArgb(15, 22, 34)))
            {
                g.FillRectangle(bg, 0, 0, w, h);
            }

            // Subtle telemetry grid lines
            using (Pen gridPen = new Pen(Color.FromArgb(18, 28, 44), 1f))
            {
                for (int x = 40; x < w; x += 40)
                {
                    g.DrawLine(gridPen, x, 40, x, h - 50);
                }
                for (int y = 40; y < h - 40; y += 40)
                {
                    g.DrawLine(gridPen, 20, y, w - 20, y);
                }
            }
        }

        private void DrawSciFiFrameAndHeader(Graphics g, int w, int h)
        {
            Color gold = Color.FromArgb(255, 232, 31);
            Color cyan = Color.FromArgb(0, 240, 255);

            // Outer sci-fi border with cut corners
            using (Pen borderPen = new Pen(Color.FromArgb(36, 52, 74), 1.5f))
            {
                DrawChamferedRect(g, borderPen, 4, 4, w - 8, h - 8, 12);
            }

            // Corner tech accents
            using (Pen accentPen = new Pen(gold, 2.5f))
            {
                // Top-Left corner
                g.DrawLine(accentPen, 4, 28, 4, 16);
                g.DrawLine(accentPen, 4, 16, 16, 4);
                g.DrawLine(accentPen, 16, 4, 38, 4);

                // Top-Right corner
                g.DrawLine(accentPen, w - 38, 4, w - 16, 4);
                g.DrawLine(accentPen, w - 16, 4, w - 4, 16);
                g.DrawLine(accentPen, w - 4, 16, w - 4, 28);

                // Bottom-Left
                g.DrawLine(accentPen, 4, h - 28, 4, h - 16);
                g.DrawLine(accentPen, 4, h - 16, 16, h - 4);
                g.DrawLine(accentPen, 16, h - 4, 38, h - 4);

                // Bottom-Right
                g.DrawLine(accentPen, w - 38, h - 4, w - 16, h - 4);
                g.DrawLine(accentPen, w - 16, h - 4, w - 4, h - 16);
                g.DrawLine(accentPen, w - 4, h - 16, w - 4, h - 28);
            }

            // Top Header Bar
            using (Font titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (Brush goldBrush = new SolidBrush(gold))
            using (Font subFont = new Font("Segoe UI", 7.6f, FontStyle.Bold))
            using (Brush cyanBrush = new SolidBrush(cyan))
            {
                g.DrawString("⚡ GALACTIC RACER", titleFont, goldBrush, 16, 10);
                bool isGt3 = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase);
                string subtitle = isGt3
                    ? "// COCKPIT HUD: FANATEC CSL STEERING WHEEL GT3 (MCLAREN GT3 V2)"
                    : "// COCKPIT HUD: FANATEC FORMULA V2.5 + PODIUM APM (6 PADDLES)";

                int buttonsLeft = _btnSnapDell != null ? _btnSnapDell.Left : w - 510;
                float maxSubW = Math.Max(60f, buttonsLeft - 180f);
                RectangleF subRect = new RectangleF(172f, 11f, maxSubW, 20f);
                using (StringFormat sfSub = new StringFormat
                {
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap,
                    LineAlignment = StringAlignment.Center
                })
                {
                    g.DrawString(subtitle, subFont, cyanBrush, subRect, sfSub);
                }
            }

            // Header horizontal separator
            using (Pen sepPen = new Pen(Color.FromArgb(36, 50, 70), 1f))
            {
                g.DrawLine(sepPen, 16, 36, w - 16, 36);
            }
        }

        private void DrawMapModeBanner(Graphics g, int w, int h)
        {
            float by = 38f;
            float bh = 24f;
            float bx = 16f;
            float bw = w - 32f;

            using (SolidBrush bBg = new SolidBrush(Color.FromArgb(220, 16, 24, 38)))
            using (Pen bPen = new Pen(_mapBannerColor, 1.5f))
            {
                g.FillRectangle(bBg, bx, by, bw, bh);
                g.DrawRectangle(bPen, bx, by, bw, bh);
            }

            using (Font f = new Font("Segoe UI", 8.2f, FontStyle.Bold))
            using (Brush bText = new SolidBrush(_mapBannerColor))
            {
                StringFormat sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(_mapBannerMessage, f, bText, new RectangleF(bx, by, bw, bh), sf);
            }
        }

        private static void DrawChamferedRect(Graphics g, Pen pen, float x, float y, float w, float h, float c)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddLine(x + c, y, x + w - c, y);
                path.AddLine(x + w - c, y, x + w, y + c);
                path.AddLine(x + w, y + c, x + w, y + h - c);
                path.AddLine(x + w, y + h - c, x + w - c, y + h);
                path.AddLine(x + w - c, y + h, x + c, y + h);
                path.AddLine(x + c, y + h, x, y + h - c);
                path.AddLine(x, y + h - c, x, y + c);
                path.AddLine(x, y + c, x + c, y);
                path.CloseFigure();
                g.DrawPath(pen, path);
            }
        }

        private float MapCoordX(float px, RectangleF dstRect)
        {
            RectangleF srcBounds = GetCurrentWheelSrcBounds();
            return dstRect.X + (px - srcBounds.X) * (dstRect.Width / srcBounds.Width);
        }

        private float MapCoordY(float py, RectangleF dstRect)
        {
            RectangleF srcBounds = GetCurrentWheelSrcBounds();
            return dstRect.Y + (py - srcBounds.Y) * (dstRect.Height / srcBounds.Height);
        }

        private void DrawLiveWheelOverlays(Graphics g, RectangleF dstRect, short steer, byte throttle, uint rawBtns)
        {
            bool isGt3 = string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase);
            RectangleF srcBounds = GetCurrentWheelSrcBounds();

            // Center 1" OLED Telemetry Display Overlay
            float oledCx = MapCoordX(512f, dstRect);
            float oledCy = MapCoordY(isGt3 ? 275f : 234f, dstRect);
            float oledW = (isGt3 ? 50f : 54f) * (dstRect.Width / srcBounds.Width);
            float oledH = (isGt3 ? 24f : 26f) * (dstRect.Height / srcBounds.Height);
            RectangleF oledRect = new RectangleF(oledCx - oledW / 2f, oledCy - oledH / 2f, oledW, oledH);

            using (SolidBrush oledBg = new SolidBrush(Color.FromArgb(220, 10, 16, 24)))
            using (Pen oledBorder = new Pen(Color.FromArgb(0, 240, 255), 1.2f))
            {
                g.FillRectangle(oledBg, oledRect);
                g.DrawRectangle(oledBorder, oledRect.X, oledRect.Y, oledRect.Width, oledRect.Height);
            }

            int steerPct = (int)Math.Round((steer / 32767.0) * 100);
            string steerTxt = string.Format("{0:+0;-0;0}%", steerPct);

            using (Font fOledTitle = new Font("Segoe UI", 6f, FontStyle.Bold))
            using (Font fOledVal = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            using (Brush bWhite = new SolidBrush(Color.FromArgb(230, 240, 255)))
            using (Brush bCyan = new SolidBrush(Color.FromArgb(0, 240, 255)))
            {
                StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("STEER", fOledTitle, bWhite, oledCx, oledCy - 6f, sf);
                g.DrawString(steerTxt, fOledVal, bCyan, oledCx, oledCy + 5f, sf);
            }

            // RevLEDs row across Top Rim (Only on Formula V2.5 rim)
            if (!isGt3)
            {
                float revStartX = MapCoordX(480f, dstRect);
                float revEndX = MapCoordX(544f, dstRect);
                float revY = MapCoordY(198f, dstRect);
                float revStep = (revEndX - revStartX) / 8f;

                int activeLeds = (int)Math.Round((throttle / 255.0) * 9);
                for (int i = 0; i < 9; i++)
                {
                    float rx = revStartX + i * revStep;
                    bool lit = i < activeLeds;

                    Color ledCol;
                    if (i < 3) ledCol = lit ? Color.FromArgb(0, 180, 255) : Color.FromArgb(20, 40, 70); // Blue
                    else if (i < 6) ledCol = lit ? Color.FromArgb(255, 230, 0) : Color.FromArgb(70, 60, 20); // Yellow
                    else ledCol = lit ? Color.FromArgb(255, 40, 40) : Color.FromArgb(70, 20, 20); // Red

                    using (SolidBrush b = new SolidBrush(ledCol))
                    {
                        g.FillEllipse(b, rx - 3.5f, revY - 3.5f, 7f, 7f);
                    }
                    if (lit)
                    {
                        using (Pen glowPen = new Pen(Color.FromArgb(160, ledCol.R, ledCol.G, ledCol.B), 1.5f))
                        {
                            g.DrawEllipse(glowPen, rx - 4.5f, revY - 4.5f, 9f, 9f);
                        }
                    }
                }
            }
        }

        // Full roster of Formula V2.5 + Podium APM controls with pixel coordinates
        private static readonly HudControlNode[] LeftNodes_Formula = new HudControlNode[]
        {
            new HudControlNode("TOP-L INNER",   14, 378f, 210f, 65f,  "None", "UNASSIGNED"),
            new HudControlNode("TOP-L MID",     3,  335f, 209f, 125f, "X",    "WEAPON / DRS"),
            new HudControlNode("TOP-L OUTER",   13, 289f, 216f, 185f, "None", "CUSTOM / AUX"),
            new HudControlNode("APM UPPER L",   29, 244f, 228f, 245f, "None", "AUXILIARY L"),
            new HudControlNode("APM SHIFTER L", 6,  236f, 310f, 305f, "LB",   "SHIFT DOWN"),
            new HudControlNode("MID-L (VIEW)",  7,  410f, 298f, 365f, "Back", "VIEW / RESTART"),
            new HudControlNode("JOYSTICK (LS)", 9,  366f, 336f, 425f, "LS",   "STEER / LOOK"),
            new HudControlNode("APM CLUTCH L",  0,  244f, 400f, 485f, "LT",   "BRAKE / CLUTCH"),
            new HudControlNode("LOWER-L BTN",   11, 468f, 419f, 545f, "None", "CUSTOM / KERS")
        };

        private static readonly HudControlNode[] RightNodes_Formula = new HudControlNode[]
        {
            new HudControlNode("TOP-R INNER",   1,  646f, 203f, 65f,  "A",     "ACCEL / CONFIRM"),
            new HudControlNode("TOP-R MID",     4,  689f, 208f, 125f, "Y",     "VIEW / REPAIR"),
            new HudControlNode("TOP-R OUTER",   2,  730f, 214f, 185f, "B",     "BRAKE / DRIFT"),
            new HudControlNode("APM UPPER R",   30, 780f, 228f, 245f, "None",  "AUXILIARY R"),
            new HudControlNode("APM SHIFTER R", 5,  788f, 310f, 305f, "RB",    "SHIFT UP"),
            new HudControlNode("MID-R (MENU)",  8,  611f, 298f, 365f, "Start", "PAUSE / MENU"),
            new HudControlNode("FUNKYSWITCH (RS)", 10, 656f, 336f, 425f, "RS", "ARM RAMJET"),
            new HudControlNode("APM CLUTCH R",  0,  780f, 400f, 485f, "RT",    "GAS / BITE PT"),
            new HudControlNode("LOWER-R BTN",   12, 542f, 419f, 545f, "None",  "CUSTOM / PIT")
        };

        // Full roster of CSL Steering Wheel GT3 (McLaren GT3 V2) controls with pixel coordinates
        private static readonly HudControlNode[] LeftNodes_GT3 = new HudControlNode[]
        {
            new HudControlNode("BTN N (VIEW)",    9,  352f, 215f, 65f,  "Back", "MAP / RESTART"),
            new HudControlNode("TOGGLE L (UP)",   7,  315f, 196f, 125f, "None", "AUX UP / DRS"),
            new HudControlNode("TOGGLE L (DN)",   12, 315f, 215f, 185f, "None", "AUX DOWN / KERS"),
            new HudControlNode("ROTARY L (MPS)",  0,  448f, 260f, 245f, "None", "MULTI-POS L"),
            new HudControlNode("BTN Y",           4,  369f, 287f, 305f, "Y",    "VIEW / REPAIR"),
            new HudControlNode("BTN X",           1,  373f, 342f, 365f, "X",    "WEAPON / DRS"),
            new HudControlNode("SHIFTER L",       10, 248f, 330f, 425f, "LB",   "SHIFT DOWN"),
            new HudControlNode("ANALOG PADDLE L", 0,  320f, 395f, 485f, "LT",   "BRAKE / CLUTCH"),
            new HudControlNode("FUNKYSWITCH (LS)", 5, 356f, 452f, 545f, "LS",   "STEER / LOOK")
        };

        private static readonly HudControlNode[] RightNodes_GT3 = new HudControlNode[]
        {
            new HudControlNode("BTN P (MENU)",    11, 667f, 215f, 65f,  "Start", "PAUSE / MENU"),
            new HudControlNode("TOGGLE R (UP)",   6,  704f, 196f, 125f, "None",  "AUX UP / DISPLAY"),
            new HudControlNode("TOGGLE R (DN)",   6,  704f, 215f, 185f, "None",  "AUX DOWN / PIT"),
            new HudControlNode("ROTARY R (MPS)",  0,  568f, 260f, 245f, "None",  "MULTI-POS R"),
            new HudControlNode("BTN B",           3,  650f, 291f, 305f, "B",     "BRAKE / DRIFT"),
            new HudControlNode("BTN A",           2,  654f, 335f, 365f, "A",     "ACCEL / BOOST"),
            new HudControlNode("SHIFTER R",       8,  765f, 330f, 425f, "RB",    "SHIFT UP"),
            new HudControlNode("ANALOG PADDLE R", 0,  690f, 395f, 485f, "RT",    "GAS / HANDBRAKE"),
            new HudControlNode("XBOX GUIDE",      25, 665f, 437f, 545f, "None",  "XBOX HOME")
        };

        private HudControlNode[] GetActiveLeftNodes()
        {
            return string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase)
                ? LeftNodes_GT3
                : LeftNodes_Formula;
        }

        private HudControlNode[] GetActiveRightNodes()
        {
            return string.Equals(_cfg.GetActiveWheelProfile(), AppConfig.WHEEL_CSL_GT3, StringComparison.OrdinalIgnoreCase)
                ? RightNodes_GT3
                : RightNodes_Formula;
        }

        private string FindNodeNameForBtn(int btnNum)
        {
            if (btnNum <= 0) return null;
            if (_cfg != null && _cfg.ArcadeLocationMap != null)
            {
                foreach (var kvp in _cfg.ArcadeLocationMap)
                {
                    if (kvp.Value == btnNum) return kvp.Key;
                }
            }
            HudControlNode[] leftNodes = GetActiveLeftNodes();
            for (int i = 0; i < leftNodes.Length; i++)
            {
                if (leftNodes[i].GetEffectiveBtnNum(_cfg) == btnNum) return leftNodes[i].Name;
            }
            HudControlNode[] rightNodes = GetActiveRightNodes();
            for (int i = 0; i < rightNodes.Length; i++)
            {
                if (rightNodes[i].GetEffectiveBtnNum(_cfg) == btnNum) return rightNodes[i].Name;
            }
            return null;
        }

        private void DrawButtonMappingOverlay(Graphics g, int formW, int formH, RectangleF dstRect, uint rawBtns, byte trigL, byte trigR)
        {
            float badgeW = 230f;
            float badgeH = 38f;
            HudControlNode[] leftNodes = GetActiveLeftNodes();
            HudControlNode[] rightNodes = GetActiveRightNodes();

            // Draw Left Column Badges
            for (int i = 0; i < leftNodes.Length; i++)
            {
                HudControlNode node = leftNodes[i];
                int effectiveBtn = node.GetEffectiveBtnNum(_cfg);
                bool isPressed = false;
                float analogPull = 0f;

                if (effectiveBtn > 0)
                {
                    isPressed = (rawBtns & (1u << (effectiveBtn - 1))) != 0;
                }
                else if (node.Name.Contains("CLUTCH L") || node.Name.Contains("BRAKE"))
                {
                    analogPull = trigL / 255f;
                    isPressed = analogPull > 0.05f;
                }

                string effectiveTarget = GetEffectiveTarget(node, effectiveBtn);
                string effectiveDesc = GetActionDescription(effectiveTarget, node.DefaultDesc);

                float sx = MapCoordX(node.Px, dstRect);
                float sy = MapCoordY(node.Py, dstRect);
                float badgeX = 18f;
                float badgeY = GetBadgeY(i, leftNodes.Length, formH);

                bool isSelected = _isMapMode && _selectedNodeForMapping == node;

                // 1. Target indicator circle on the physical wheel
                DrawWheelTargetDot(g, sx, sy, isPressed, effectiveBtn, isSelected);

                // 2. Tech circuit beam connecting button to badge
                DrawCalloutBeam(g, sx, sy, badgeX + badgeW, badgeY + badgeH / 2f, true, isPressed);

                // 3. Crisp non-overlapping badge card with button number
                string badgeLabel = effectiveBtn > 0 ? string.Format("{0}  [B{1}]", node.Name, effectiveBtn) : node.Name;
                DrawBadgeCard(g, badgeX, badgeY, badgeW, badgeH, badgeLabel, effectiveTarget, effectiveDesc, isPressed, analogPull, isSelected);
            }

            // Draw Right Column Badges
            for (int i = 0; i < rightNodes.Length; i++)
            {
                HudControlNode node = rightNodes[i];
                int effectiveBtn = node.GetEffectiveBtnNum(_cfg);
                bool isPressed = false;
                float analogPull = 0f;

                if (effectiveBtn > 0)
                {
                    isPressed = (rawBtns & (1u << (effectiveBtn - 1))) != 0;
                }
                else if (node.Name.Contains("CLUTCH R") || node.Name.Contains("GAS"))
                {
                    analogPull = trigR / 255f;
                    isPressed = analogPull > 0.05f;
                }

                string effectiveTarget = GetEffectiveTarget(node, effectiveBtn);
                string effectiveDesc = GetActionDescription(effectiveTarget, node.DefaultDesc);

                float sx = MapCoordX(node.Px, dstRect);
                float sy = MapCoordY(node.Py, dstRect);
                float badgeX = formW - badgeW - 18f;
                float badgeY = GetBadgeY(i, rightNodes.Length, formH);

                bool isSelected = _isMapMode && _selectedNodeForMapping == node;

                // 1. Target indicator circle on the physical wheel
                DrawWheelTargetDot(g, sx, sy, isPressed, effectiveBtn, isSelected);

                // 2. Tech circuit beam connecting button to badge
                DrawCalloutBeam(g, sx, sy, badgeX, badgeY + badgeH / 2f, false, isPressed);

                // 3. Crisp non-overlapping badge card with button number
                string badgeLabel = effectiveBtn > 0 ? string.Format("{0}  [B{1}]", node.Name, effectiveBtn) : node.Name;
                DrawBadgeCard(g, badgeX, badgeY, badgeW, badgeH, badgeLabel, effectiveTarget, effectiveDesc, isPressed, analogPull, isSelected);
            }
        }

        private string GetEffectiveTarget(HudControlNode node, int effectiveBtn)
        {
            if (effectiveBtn > 0 && _cfg != null && _cfg.ArcadeButtonMap != null)
            {
                string key = effectiveBtn.ToString();
                if (_cfg.ArcadeButtonMap.ContainsKey(key))
                {
                    string mapped = _cfg.ArcadeButtonMap[key];
                    if (!string.IsNullOrEmpty(mapped)) return mapped;
                }
            }
            return node.DefaultTarget;
        }

        private static string GetActionDescription(string target, string fallbackDesc)
        {
            if (string.IsNullOrEmpty(target) || string.Equals(target, "None", StringComparison.OrdinalIgnoreCase))
            {
                return fallbackDesc;
            }

            switch (target.ToUpperInvariant())
            {
                case "A": return "ACCEL / BOOST";
                case "B": return "BRAKE / DRIFT";
                case "X": return "WEAPON / DRS";
                case "Y": return "VIEW / REPAIR";
                case "LB": return "SHIFT DOWN";
                case "RB": return "SHIFT UP";
                case "LT": return "FULL BRAKE";
                case "RT": return "FULL GAS";
                case "START": return "PAUSE / MENU";
                case "BACK": return "MAP / RESTART";
                case "LS": return "HORN / LOOK";
                case "RS": return "ARM RAMJET";
                case "DPADUP": return "MENU UP";
                case "DPADDOWN": return "MENU DOWN";
                case "DPADLEFT": return "MENU LEFT";
                case "DPADRIGHT": return "MENU RIGHT";
                default: return fallbackDesc;
            }
        }

        private static void DrawWheelTargetDot(Graphics g, float sx, float sy, bool isPressed, int btnNum, bool isSelected = false)
        {
            float r = isPressed ? 7f : 5f;
            Color dotCol = isSelected ? Color.FromArgb(255, 232, 31) : (isPressed ? Color.FromArgb(0, 255, 140) : Color.FromArgb(0, 240, 255));

            if (isSelected)
            {
                using (SolidBrush haloBrush = new SolidBrush(Color.FromArgb(90, 255, 232, 31)))
                {
                    g.FillEllipse(haloBrush, sx - 13f, sy - 13f, 26f, 26f);
                }
            }
            else if (isPressed)
            {
                // Vibrant neon pulse halo over physical button
                using (SolidBrush haloBrush = new SolidBrush(Color.FromArgb(90, 0, 255, 140)))
                {
                    g.FillEllipse(haloBrush, sx - 13f, sy - 13f, 26f, 26f);
                }
            }

            using (SolidBrush b = new SolidBrush(isSelected ? Color.FromArgb(40, 35, 10) : (isPressed ? Color.FromArgb(0, 255, 140) : Color.FromArgb(16, 24, 36))))
            using (Pen p = new Pen(dotCol, (isPressed || isSelected) ? 2.5f : 1.5f))
            {
                g.FillEllipse(b, sx - r, sy - r, r * 2f, r * 2f);
                g.DrawEllipse(p, sx - r, sy - r, r * 2f, r * 2f);
            }
        }

        private static void DrawCalloutBeam(Graphics g, float sx, float sy, float tx, float ty, bool isLeft, bool isPressed)
        {
            Color lineCol = isPressed ? Color.FromArgb(0, 255, 140) : Color.FromArgb(36, 60, 85);
            float lineWidth = isPressed ? 2.2f : 1.2f;

            using (Pen p = new Pen(lineCol, lineWidth))
            {
                // Chamfered bend route: from physical button -> horizontal knee -> badge edge
                float kneeX = isLeft ? tx + 16f : tx - 16f;
                g.DrawLine(p, sx, sy, kneeX, ty);
                g.DrawLine(p, kneeX, ty, tx, ty);
            }
        }

        private static void DrawBadgeCard(Graphics g, float bx, float by, float bw, float bh,
            string btnName, string target, string desc, bool isPressed, float analogPull, bool isSelected = false)
        {
            // 1. Badge Outer Card
            Color cardBg = isSelected ? Color.FromArgb(38, 34, 16) : (isPressed ? Color.FromArgb(22, 50, 40) : Color.FromArgb(18, 25, 36));
            Color cardBorder = isSelected ? Color.FromArgb(255, 232, 31) : (isPressed ? Color.FromArgb(0, 255, 140) : Color.FromArgb(44, 62, 88));

            RectangleF cardRect = new RectangleF(bx, by, bw, bh);
            using (SolidBrush b = new SolidBrush(cardBg))
            using (Pen p = new Pen(cardBorder, (isPressed || isSelected) ? 2f : 1.2f))
            {
                g.FillRectangle(b, cardRect);

                // Analog fill bar for LT / RT paddles
                if (analogPull > 0.02f)
                {
                    float fillW = bw * Math.Min(1f, analogPull);
                    Color fillCol = string.Equals(target, "RT", StringComparison.OrdinalIgnoreCase)
                        ? Color.FromArgb(80, 16, 180, 50)
                        : Color.FromArgb(80, 232, 17, 35);
                    using (SolidBrush bFill = new SolidBrush(fillCol))
                    {
                        g.FillRectangle(bFill, bx, by, fillW, bh);
                    }
                }

                g.DrawRectangle(p, cardRect.X, cardRect.Y, cardRect.Width, cardRect.Height);
            }

            // 2. Left Sub-Region: Xbox Button Icon Pill (bx + 4, by + 4, 48 x bh - 8)
            RectangleF iconRect = new RectangleF(bx + 4f, by + 4f, 48f, bh - 8f);
            Color iconBg = Color.FromArgb(30, 40, 55);
            Color iconTextCol = Color.White;
            string displaySymbol = "--";

            string cleanTarget = string.IsNullOrEmpty(target) ? "NONE" : target.Trim().ToUpperInvariant();

            switch (cleanTarget)
            {
                case "A":
                    displaySymbol = "A";
                    iconBg = Color.FromArgb(16, 130, 16); // Xbox Green
                    break;
                case "B":
                    displaySymbol = "B";
                    iconBg = Color.FromArgb(210, 20, 35); // Xbox Red
                    break;
                case "X":
                    displaySymbol = "X";
                    iconBg = Color.FromArgb(0, 115, 215); // Xbox Blue
                    break;
                case "Y":
                    displaySymbol = "Y";
                    iconBg = Color.FromArgb(255, 185, 0); // Xbox Yellow
                    iconTextCol = Color.Black;
                    break;
                case "LB":
                    displaySymbol = "LB";
                    iconBg = Color.FromArgb(0, 150, 199); // Bumper Cyan
                    break;
                case "RB":
                    displaySymbol = "RB";
                    iconBg = Color.FromArgb(0, 150, 199); // Bumper Cyan
                    break;
                case "LT":
                    displaySymbol = "LT";
                    iconBg = Color.FromArgb(210, 20, 35);
                    break;
                case "RT":
                    displaySymbol = "RT";
                    iconBg = Color.FromArgb(16, 170, 50);
                    break;
                case "START":
                    displaySymbol = "START";
                    iconBg = Color.FromArgb(60, 72, 88); // Menu Gray
                    break;
                case "BACK":
                    displaySymbol = "BACK";
                    iconBg = Color.FromArgb(60, 72, 88); // Menu Gray
                    break;
                case "LS":
                    displaySymbol = "LS";
                    iconBg = Color.FromArgb(114, 46, 165); // Stick Purple
                    break;
                case "RS":
                    displaySymbol = "RS";
                    iconBg = Color.FromArgb(114, 46, 165); // Stick Purple
                    break;
                case "DPADUP":
                    displaySymbol = "▲ UP";
                    iconBg = Color.FromArgb(36, 54, 76);
                    break;
                case "DPADDOWN":
                    displaySymbol = "▼ DN";
                    iconBg = Color.FromArgb(36, 54, 76);
                    break;
                case "DPADLEFT":
                    displaySymbol = "◄ LF";
                    iconBg = Color.FromArgb(36, 54, 76);
                    break;
                case "DPADRIGHT":
                    displaySymbol = "► RT";
                    iconBg = Color.FromArgb(36, 54, 76);
                    break;
                case "XBOX":
                case "GUIDE":
                    displaySymbol = "XBOX";
                    iconBg = Color.FromArgb(16, 120, 50);
                    break;
                case "NONE":
                    displaySymbol = "--";
                    iconBg = Color.FromArgb(25, 32, 44);
                    iconTextCol = Color.FromArgb(110, 125, 145);
                    break;
                default:
                    displaySymbol = cleanTarget.Length > 5 ? cleanTarget.Substring(0, 5) : cleanTarget;
                    iconBg = Color.FromArgb(30, 40, 55);
                    break;
            }

            if (isPressed)
            {
                iconBg = Color.FromArgb(0, 255, 140);
                iconTextCol = Color.Black;
            }

            float fontSize = 8.5f;
            if (displaySymbol.Length >= 4) fontSize = 7.0f;
            else if (displaySymbol.Length == 3) fontSize = 7.8f;

            using (SolidBrush bIcon = new SolidBrush(iconBg))
            using (Font fIcon = new Font("Segoe UI", fontSize, FontStyle.Bold))
            using (Brush bIconText = new SolidBrush(iconTextCol))
            {
                g.FillRectangle(bIcon, iconRect);
                StringFormat sfIcon = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap
                };
                g.DrawString(displaySymbol, fIcon, bIconText, iconRect, sfIcon);
            }

            // 3. Right Sub-Region: Button Name & Action Description
            using (Font fBtnName = new Font("Segoe UI", 7.8f, FontStyle.Bold))
            using (Font fDesc = new Font("Segoe UI", 7.0f, FontStyle.Regular))
            using (Brush bCyan = new SolidBrush(isPressed ? Color.FromArgb(0, 255, 140) : Color.FromArgb(0, 240, 255)))
            using (Brush bGray = new SolidBrush(isPressed ? Color.White : Color.FromArgb(140, 160, 180)))
            {
                float textLeft = bx + 56f;
                float textWidth = bw - 60f;

                RectangleF nameRect = new RectangleF(textLeft, by + 4f, textWidth, 15f);
                RectangleF descRect = new RectangleF(textLeft, by + 19f, textWidth, 15f);

                StringFormat sfText = new StringFormat
                {
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap,
                    LineAlignment = StringAlignment.Center
                };

                g.DrawString(btnName, fBtnName, bCyan, nameRect, sfText);
                g.DrawString(desc, fDesc, bGray, descRect, sfText);
            }
        }

        private static void DrawProceduralWheelFallback(Graphics g, RectangleF dstRect)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(18, 22, 28)))
            using (Pen p = new Pen(Color.FromArgb(0, 240, 255), 2f))
            {
                g.FillRectangle(b, dstRect);
                g.DrawRectangle(p, dstRect.X, dstRect.Y, dstRect.Width, dstRect.Height);
            }
        }

        private void DrawFooterGauges(Graphics g, int w, int h, short steer, byte trigL, byte trigR, bool wheelConnected, string statusText)
        {
            float fy = h - 44f;

            // Background bar
            using (SolidBrush b = new SolidBrush(Color.FromArgb(14, 18, 26)))
            using (Pen p = new Pen(Color.FromArgb(36, 50, 70), 1f))
            {
                g.FillRectangle(b, 16, fy, w - 32, 34);
                g.DrawRectangle(p, 16, fy, w - 32, 34);
            }

            // Left: Brake (LT) Gauge
            DrawBarGauge(g, 26, fy + 8, 130, 18, "BRAKE [LT]", trigL / 255f, Color.FromArgb(232, 17, 35));

            // Right: Throttle (RT) Gauge
            DrawBarGauge(g, w - 176, fy + 8, 130, 18, "GAS [RT]", trigR / 255f, Color.FromArgb(16, 180, 50));

            // Center: Steering Angle Gauge & Live Button Event
            float centerX = w / 2f;
            float steerPct = (float)(steer / 32767.0);

            // Draw center steering bar
            float steerBarW = 180f;
            float steerBarX = centerX - steerBarW / 2f;
            float steerBarY = fy + 6f;

            using (SolidBrush barBg = new SolidBrush(Color.FromArgb(22, 28, 38)))
            using (Pen barPen = new Pen(Color.FromArgb(50, 68, 92), 1f))
            {
                g.FillRectangle(barBg, steerBarX, steerBarY, steerBarW, 10f);
                g.DrawRectangle(barPen, steerBarX, steerBarY, steerBarW, 10f);

                // Center zero notch
                using (Pen notchPen = new Pen(Color.FromArgb(140, 160, 180), 1f))
                {
                    g.DrawLine(notchPen, centerX, steerBarY - 2, centerX, steerBarY + 12);
                }

                // Active steer fill
                float fillW = (steerBarW / 2f) * Math.Abs(steerPct);
                if (fillW > 1f)
                {
                    float fx = steerPct < 0 ? centerX - fillW : centerX;
                    using (SolidBrush fillB = new SolidBrush(Color.FromArgb(0, 240, 255)))
                    {
                        g.FillRectangle(fillB, fx, steerBarY + 1, fillW, 8f);
                    }
                }
            }

            // Center Text: If button recently pressed, highlight it!
            bool showRecentBtn = _lastActiveBtn > 0 && (DateTime.UtcNow - _lastActiveTime).TotalSeconds < 2.5;
            bool showPedals = !showRecentBtn && (trigR > 15 || trigL > 15);

            using (Font fCenter = new Font("Segoe UI", 7.2f, FontStyle.Bold))
            {
                StringFormat sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                if (showRecentBtn)
                {
                    string target = "None";
                    if (_cfg != null && _cfg.ArcadeButtonMap != null && _cfg.ArcadeButtonMap.ContainsKey(_lastActiveBtn.ToString()))
                    {
                        target = _cfg.ArcadeButtonMap[_lastActiveBtn.ToString()];
                    }

                    string nodeName = FindNodeNameForBtn(_lastActiveBtn);
                    string banner = !string.IsNullOrEmpty(nodeName)
                        ? string.Format("⚡ LIVE INPUT: WHEEL BUTTON #{0} ({1})  ➜  VIRTUAL XBOX [{2}]", _lastActiveBtn, nodeName, target)
                        : string.Format("⚡ LIVE INPUT: WHEEL BUTTON #{0}  ➜  VIRTUAL XBOX [{1}]", _lastActiveBtn, target);

                    using (Brush bBanner = new SolidBrush(Color.FromArgb(0, 255, 140)))
                    {
                        g.DrawString(banner, fCenter, bBanner, centerX, fy + 18f, sfCenter);
                    }
                }
                else if (showPedals)
                {
                    int gasPct = trigR * 100 / 255;
                    int brakePct = trigL * 100 / 255;
                    string banner = string.Format("⚡ LIVE PEDALS: GAS [RT] {0}%  |  BRAKE [LT] {1}%  ➜  VIRTUAL XBOX 360", gasPct, brakePct);
                    using (Brush bBanner = new SolidBrush(Color.FromArgb(0, 240, 255)))
                    {
                        g.DrawString(banner, fCenter, bBanner, centerX, fy + 18f, sfCenter);
                    }
                }
                else
                {
                    int deg = (int)Math.Round(steerPct * 100);
                    string banner = string.Format("STEERING: {0:+0;-0;0}%   //   FANATEC DIRECTINPUT ➜ VIRTUAL XBOX 360", deg);
                    using (Brush bBanner = new SolidBrush(Color.FromArgb(140, 160, 180)))
                    {
                        g.DrawString(banner, fCenter, bBanner, centerX, fy + 18f, sfCenter);
                    }
                }
            }
        }

        private static void DrawBarGauge(Graphics g, float gx, float gy, float gw, float gh, string label, float pct, Color col)
        {
            using (SolidBrush bgB = new SolidBrush(Color.FromArgb(22, 28, 38)))
            using (Pen borderP = new Pen(Color.FromArgb(50, 68, 92), 1f))
            {
                g.FillRectangle(bgB, gx, gy, gw, gh);

                float fillW = gw * Math.Max(0f, Math.Min(1f, pct));
                if (fillW > 1f)
                {
                    using (SolidBrush fillB = new SolidBrush(col))
                    {
                        g.FillRectangle(fillB, gx, gy, fillW, gh);
                    }
                }

                g.DrawRectangle(borderP, gx, gy, gw, gh);
            }

            using (Font f = new Font("Segoe UI", 6.8f, FontStyle.Bold))
            using (Brush bText = new SolidBrush(Color.White))
            {
                StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                string text = string.Format("{0} {1:0}%", label, pct * 100f);
                g.DrawString(text, f, bText, new RectangleF(gx, gy, gw, gh), sf);
            }
        }

        private class HudControlNode
        {
            public string Name { get; private set; }
            public int BtnNum { get; private set; }
            public float Px { get; private set; }
            public float Py { get; private set; }
            public float BadgeY { get; private set; }
            public string DefaultTarget { get; private set; }
            public string DefaultDesc { get; private set; }

            public HudControlNode(string name, int btnNum, float px, float py, float badgeY, string defTarget, string defDesc)
            {
                Name = name;
                BtnNum = btnNum;
                Px = px;
                Py = py;
                BadgeY = badgeY;
                DefaultTarget = defTarget;
                DefaultDesc = defDesc;
            }

            public int GetEffectiveBtnNum(AppConfig cfg)
            {
                if (cfg != null && cfg.ArcadeLocationMap != null && cfg.ArcadeLocationMap.ContainsKey(Name))
                {
                    return cfg.ArcadeLocationMap[Name];
                }
                return BtnNum;
            }
        }
    }
}
