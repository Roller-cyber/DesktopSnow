using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace DesktopSnow
{
    internal sealed class SettingsForm : Form
    {
        private sealed class SnowmanPreviewPanel : Panel
        {
            public SnowmanPreviewPanel()
            {
                DoubleBuffered = true;
            }
        }

        private readonly SnowSettings _working;
        private readonly Action<SnowSettings> _onApply;
        private readonly Action _onSpawnSnowman;
        private readonly Func<TelemetryInfo> _getTelemetry;
        private readonly Action _onExitApp;

        private readonly Timer _uiAnimTimer;
        private readonly Timer _saveDebounceTimer;
        private bool _suppressEvents;
        private float _previewAnimTime;
        private bool _previewLightBg;

        // Navigation & pages
        private Button _btnTabSnow;
        private Button _btnTabPerf;
        private Button _btnTabGarland;
        private Button _btnTabSnowman;
        private Button _btnTabCursor;
        private Button _btnTabUpdates;
        private Panel _pageSnow;
        private Panel _pagePerf;
        private Panel _pageGarland;
        private Panel _pageSnowman;
        private Panel _pageCursor;
        private Panel _pageUpdates;

        // Tab 1: Snow & Physics
        private ModernSlider _tbDensity;
        private NumericUpDown _numDensity;
        private ModernSlider _tbSize;
        private Label _lblSizeVal;
        private ModernSlider _tbSpeed;
        private Label _lblSpeedVal;
        private ModernSlider _tbWind;
        private Label _lblWindVal;
        private ModernSlider _tbTurb;
        private Label _lblTurbVal;
        private ModernSlider _tbWinPile;
        private Label _lblWinPileVal;
        private ModernSlider _tbTaskPile;
        private Label _lblTaskPileVal;
        private CheckBox _chkSettleWindows;
        private CheckBox _chkSettleTaskbar;
        private CheckBox _chkMouseSwirl;
        private CheckBox _chkFullscreenPause;

        // Tab 2: Performance (FPS & RAM)
        private NumericUpDown _numFps;
        private CheckBox _chkUncappedFps;
        private NumericUpDown _numMemBudget;
        private ModernSlider _tbMemBudget;
        private Label _lblMemVal;
        private Label _lblMemDetails;
        private Label _lblTelemetry;

        // Tab 3: Garland
        private SnowmanPreviewPanel _garlandPreviewBox;
        private CheckBox _chkGarlandEnabled;
        private ModernDropdown _cbGarlandEffectMode;
        private ModernDropdown _cbGarlandColorMode;
        private Button _btnGarlandColor;
        private ModernSlider _tbGarlandBright;
        private Label _lblGarlandBrightVal;
        private CheckBox _chkGarlandAutoRes;
        private ModernDropdown _cbGarlandResPreset;
        private NumericUpDown _numGarlandW;
        private NumericUpDown _numGarlandH;
        private Label _lblGarlandResInfo;

        // Tab 4: Snowman Editor
        private SnowmanPreviewPanel _previewBox;
        private CheckBox _chkSnowman;
        private ModernDropdown _cbHatMode;
        private CheckBox _chkSnowmanRandomColors;
        private Button _btnHatColor;
        private Button _btnScarfColor;
        private Button _btnStripeColor;
        private NumericUpDown _numMinSec;
        private NumericUpDown _numMaxSec;

        // Tab 5: Cursor & Trail
        private readonly Random _uiRng = new Random();
        private readonly List<Control> _handCursorControls = new List<Control>();
        private Cursor _activeFormHandCursor;
        private IntPtr _activeFormHandHandle;
        private string _activeFormHandKey = "";
        private SnowmanPreviewPanel _cursorPreviewBox;
        private Bitmap _cursorPreviewTrailBmp;
        private int[] _cursorPreviewBuf;
        private bool _cursorPreviewHover;
        private Point _cursorPreviewMouse;
        private readonly PointF[] _previewTrailPts = new PointF[16];
        private readonly int[] _previewTrailKinds = new int[16];
        private readonly int[] _previewTrailSeq = new int[16];
        private readonly int[] _previewRandomOrderSample = { 0, 2, 2, 1, 3, 1, 0, 3 };
        private int _previewSeqCounter;
        private int _previewTrailHead;
        private float _previewStepAccum;
        private CheckBox _chkCursorThemeEnabled;
        private CheckBox _chkCursorReplaceHand;
        private CheckBox _chkCursorRandom;
        private ModernDropdown _cbCursorKind;
        private Label _lblCursorThemeLbl;
        private ModernDropdown _cbCursorTheme;
        private Button _btnCursorCustomToggle;
        private Panel _pnlCursorThemeInfo;
        private Label _lblCursorThemeTitle;
        private Label _lblCursorThemeDecor;
        private Panel[] _cursorThemeSwatches;
        private Panel _pnlCursorCreator;
        private ModernDropdown _cbCursorDecor;
        private Button _btnCursorPrimary;
        private Button _btnCursorAccent;
        private Panel _pnlCursorFile;
        private Label _lblCursorFileName;
        private ModernDropdown _cbCursorHotspot;
        private ModernSlider _tbCursorSize;
        private Label _lblCursorSizeVal;
        private CheckBox _chkTrailEnabled;
        private CheckBox _chkTrailRandomStyleColors;
        private CheckBox _chkTrailRandomOrder;
        private ModernDropdown _cbTrailStyle;
        private ModernDropdown _cbTrailTheme;
        private Button _btnTrailCustomToggle;
        private Panel _pnlTrailThemeInfo;
        private Label _lblTrailThemeTitle;
        private Panel[] _trailThemeSwatches;
        private Panel[] _trailThemeOrderBoxes;
        private Panel _pnlTrailCustomColors;
        private Button[] _btnTrailColors;
        private Panel[] _trailCustomOrderBoxes;
        private ModernSlider _tbTrailSize;
        private Label _lblTrailSizeVal;
        private ModernSlider _tbTrailLength;
        private Label _lblTrailLengthVal;
        private ModernSlider _tbTrailDensity;
        private Label _lblTrailDensityVal;

        // Tab 6: Updates
        private CheckBox _chkAutoCheckUpdates;
        private CheckBox _chkAutoInstallUpdates;
        private TextBox _txtUpdateSource;
        private Label _lblUpdateStatus;
        private ProgressBar _pbUpdate;
        private Button _btnCheckUpdate;
        private Button _btnInstallUpdate;
        private UpdateInfo _pendingUpdateInfo;
        private readonly Action _onRestartForUpdate;

        private bool _dirtyRecovered;
        private Button _btnToggleSnow;
        private Label _lblSnowStatus;

        private NumericUpDown _numLifeSec;

        public SettingsForm(
            SnowSettings current,
            Action<SnowSettings> onApply,
            Action onSpawnSnowman,
            Func<TelemetryInfo> getTelemetry,
            Action onExitApp = null,
            Icon appIcon = null,
            Action onRestartForUpdate = null,
            bool dirtyRecovered = false)
        {
            _working = current.Clone();
            _dirtyRecovered = dirtyRecovered;
            _onApply = onApply;
            _onSpawnSnowman = onSpawnSnowman;
            _getTelemetry = getTelemetry;
            _onExitApp = onExitApp;
            _onRestartForUpdate = onRestartForUpdate;
            if (appIcon != null)
                Icon = appIcon;

            _saveDebounceTimer = new Timer { Interval = 350 };
            _saveDebounceTimer.Tick += (s, e) =>
            {
                _saveDebounceTimer.Stop();
                _working.Save();
            };

            _uiAnimTimer = new Timer { Interval = 40 };
            _uiAnimTimer.Tick += OnUiAnimTick;

            BuildUi();
            CollectHandControls(this);
            LoadValues(_working);
            SelectTab(0);
            _uiAnimTimer.Start();
        }

        private void BuildUi()
        {
            Text = "Настройки — DesktopSnow";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(620, 640);
            BackColor = Color.FromArgb(22, 28, 38);
            ForeColor = Color.FromArgb(236, 242, 250);
            Font = new Font("Segoe UI", 9.5f);

            // Top tab bar
            var tabBar = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(ClientSize.Width, 46),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _btnTabSnow = CreateTabButton("Снег и физика", 12, 114, 0);
            _btnTabPerf = CreateTabButton("FPS и память", 131, 104, 1);
            _btnTabGarland = CreateTabButton("Гирлянда", 240, 84, 2);
            _btnTabSnowman = CreateTabButton("Снеговик", 329, 86, 3);
            _btnTabCursor = CreateTabButton("Курсор", 420, 82, 4);
            _btnTabUpdates = CreateTabButton("Обновления", 507, 101, 5);
            tabBar.Controls.Add(_btnTabSnow);
            tabBar.Controls.Add(_btnTabPerf);
            tabBar.Controls.Add(_btnTabGarland);
            tabBar.Controls.Add(_btnTabSnowman);
            tabBar.Controls.Add(_btnTabCursor);
            tabBar.Controls.Add(_btnTabUpdates);
            Controls.Add(tabBar);

            // Global Snow Start/Pause strip (always visible across all tabs)
            var snowBar = new Panel
            {
                Location = new Point(0, 46),
                Size = new Size(ClientSize.Width, 40),
                BackColor = Color.FromArgb(19, 25, 36)
            };
            _btnToggleSnow = CreateButton("", 14, 5, 168);
            _btnToggleSnow.Size = new Size(168, 30);
            _btnToggleSnow.Font = new Font("Segoe UI", 9.0f, FontStyle.Bold);
            _btnToggleSnow.Click += (s, e) =>
            {
                _dirtyRecovered = false;
                _working.Enabled = !_working.Enabled;
                UpdateSnowToggleBanner();
                ApplyLive(immediateSave: true);
            };
            _lblSnowStatus = new Label
            {
                Location = new Point(192, 5),
                Size = new Size(414, 30),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 8.6f)
            };
            var sep = new Panel
            {
                Location = new Point(0, 39),
                Size = new Size(ClientSize.Width, 1),
                BackColor = Color.FromArgb(38, 48, 66)
            };
            snowBar.Controls.Add(_btnToggleSnow);
            snowBar.Controls.Add(_lblSnowStatus);
            snowBar.Controls.Add(sep);
            Controls.Add(snowBar);

            var pageBounds = new Rectangle(0, 88, ClientSize.Width, 496);
            _pageSnow = new Panel { Bounds = pageBounds, BackColor = BackColor };
            _pagePerf = new Panel { Bounds = pageBounds, BackColor = BackColor };
            _pageGarland = new Panel { Bounds = pageBounds, BackColor = BackColor };
            _pageSnowman = new Panel { Bounds = pageBounds, BackColor = BackColor };
            _pageCursor = new Panel { Bounds = pageBounds, BackColor = BackColor };
            _pageUpdates = new Panel { Bounds = pageBounds, BackColor = BackColor };

            BuildSnowPage(_pageSnow);
            BuildPerfPage(_pagePerf);
            BuildGarlandPage(_pageGarland);
            BuildSnowmanPage(_pageSnowman);
            BuildCursorPage(_pageCursor);
            BuildUpdatesPage(_pageUpdates);

            Controls.Add(_pageSnow);
            Controls.Add(_pagePerf);
            Controls.Add(_pageGarland);
            Controls.Add(_pageSnowman);
            Controls.Add(_pageCursor);
            Controls.Add(_pageUpdates);

            // Bottom footer bar (always visible)
            var footer = new Panel
            {
                Location = new Point(0, 586),
                Size = new Size(ClientSize.Width, 54),
                BackColor = Color.FromArgb(18, 23, 33)
            };

            var btnExit = CreateButton("Выйти из программы", 14, 11, 148);
            btnExit.BackColor = Color.FromArgb(88, 36, 46);
            btnExit.FlatAppearance.BorderColor = Color.FromArgb(132, 58, 70);
            btnExit.Font = new Font("Segoe UI", 8.8f);
            btnExit.Visible = _onExitApp != null;
            btnExit.Click += (s, e) =>
            {
                _saveDebounceTimer.Stop();
                _working.Save();
                if (_onExitApp != null) _onExitApp();
            };

            var lblLiveHint = new Label
            {
                Text = "Применяется сразу.\nСнег идёт и без окна",
                Location = new Point(174, 12),
                Size = new Size(216, 32),
                AutoSize = false,
                ForeColor = Color.FromArgb(135, 175, 215),
                Font = new Font("Segoe UI", 8.0f)
            };

            var btnReset = CreateButton("Сбросить", 402, 11, 96);
            btnReset.Click += (s, e) =>
            {
                bool keepEnabled = _working.Enabled;
                _working.ResetDefaults();
                _working.Enabled = keepEnabled;
                LoadValues(_working);
                ApplyLive(immediateSave: true);
            };

            var btnClose = CreateButton("Закрыть", 506, 11, 100);
            btnClose.BackColor = Color.FromArgb(46, 124, 212);
            btnClose.Click += (s, e) =>
            {
                _saveDebounceTimer.Stop();
                _working.Save();
                Close();
            };

            footer.Controls.Add(btnExit);
            footer.Controls.Add(lblLiveHint);
            footer.Controls.Add(btnReset);
            footer.Controls.Add(btnClose);
            Controls.Add(footer);
        }

        private Button CreateTabButton(string text, int x, int w, int tabIndex)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, 8),
                Size = new Size(w, 31),
                FlatStyle = FlatStyle.Flat,
                ForeColor = ForeColor,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (s, e) => SelectTab(tabIndex);
            return b;
        }

        public void SelectTab(int idx)
        {
            _pageSnow.Visible = idx == 0;
            _pagePerf.Visible = idx == 1;
            _pageGarland.Visible = idx == 2;
            _pageSnowman.Visible = idx == 3;
            _pageCursor.Visible = idx == 4;
            _pageUpdates.Visible = idx == 5;

            StyleTab(_btnTabSnow, idx == 0);
            StyleTab(_btnTabPerf, idx == 1);
            StyleTab(_btnTabGarland, idx == 2);
            StyleTab(_btnTabSnowman, idx == 3);
            StyleTab(_btnTabCursor, idx == 4);
            StyleTab(_btnTabUpdates, idx == 5);
        }

        public void SetSnowEnabledExternal(bool enabled)
        {
            if (_working.Enabled == enabled) return;
            _dirtyRecovered = false;
            _working.Enabled = enabled;
            UpdateSnowToggleBanner();
        }

        private void UpdateSnowToggleBanner()
        {
            if (_btnToggleSnow == null || _lblSnowStatus == null) return;
            if (_working.Enabled)
            {
                _btnToggleSnow.Text = "Остановить снег";
                _btnToggleSnow.BackColor = Color.FromArgb(46, 86, 134);
                _btnToggleSnow.FlatAppearance.BorderColor = Color.FromArgb(74, 132, 198);
                _lblSnowStatus.Text = "Снег идёт поверх окон (пауза не мешает настройкам)";
                _lblSnowStatus.ForeColor = Color.FromArgb(145, 210, 250);
            }
            else if (_dirtyRecovered)
            {
                _btnToggleSnow.Text = "Включить снег";
                _btnToggleSnow.BackColor = Color.FromArgb(38, 128, 78);
                _btnToggleSnow.FlatAppearance.BorderColor = Color.FromArgb(60, 168, 108);
                _lblSnowStatus.Text = "Прошлый сеанс прервался — снег поставлен на паузу";
                _lblSnowStatus.ForeColor = Color.FromArgb(245, 195, 110);
            }
            else
            {
                _btnToggleSnow.Text = "Включить снег";
                _btnToggleSnow.BackColor = Color.FromArgb(38, 128, 78);
                _btnToggleSnow.FlatAppearance.BorderColor = Color.FromArgb(60, 168, 108);
                _lblSnowStatus.Text = "Снег выключен — настройте параметры и включите";
                _lblSnowStatus.ForeColor = Color.FromArgb(170, 192, 218);
            }
        }

        public void TriggerUpdateCheckFromMenu(UpdateInfo knownUpdate = null)
        {
            SelectTab(5);
            if (knownUpdate != null)
            {
                _pendingUpdateInfo = knownUpdate;
                _lblUpdateStatus.Text = string.Format("Доступна новая версия {0} (текущая {1})!\n{2}",
                    knownUpdate.Version, Updater.CurrentVersion, knownUpdate.ReleaseNotes ?? "");
                _btnInstallUpdate.Enabled = true;
            }
            else
            {
                StartUpdateCheck();
            }
        }

        private static void StyleTab(Button b, bool active)
        {
            b.BackColor = active ? Color.FromArgb(44, 106, 184) : Color.FromArgb(28, 35, 48);
            b.ForeColor = active ? Color.White : Color.FromArgb(185, 200, 222);
        }

        private void BuildSnowPage(Panel p)
        {
            int y = 12;
            AddSectionHeader(p, "Параметры снегопада", 18, ref y);

            // Density slider + unrestricted numeric up to 2000%
            var lblDen = new Label { Text = "Количество снежинок (%):", Location = new Point(18, y + 3), AutoSize = true };
            _tbDensity = new ModernSlider
            {
                Location = new Point(215, y - 1),
                Size = new Size(192, 36),
                Minimum = 10,
                Maximum = 500,
                SmallChange = 10,
                LargeChange = 50,
                MinLabel = "10%",
                MaxLabel = "500%",
                BackColor = BackColor
            };
            _numDensity = CreateNum(415, y + 1, 74, 10, 2000);
            _numDensity.Increment = 10;
            p.Controls.Add(lblDen);
            p.Controls.Add(_tbDensity);
            p.Controls.Add(_numDensity);
            _tbDensity.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _suppressEvents = true;
                _numDensity.Value = _tbDensity.Value;
                _suppressEvents = false;
                ReadSnowPageAndApply();
            };
            _numDensity.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _suppressEvents = true;
                int v = (int)_numDensity.Value;
                _tbDensity.Value = Math.Min(_tbDensity.Maximum, Math.Max(_tbDensity.Minimum, v));
                _suppressEvents = false;
                ReadSnowPageAndApply();
            };
            y += 40;

            _tbSize = AddSliderRow(p, "Размер падающего снега:", 4, 30, "0.4x", "3.0x", ref y, out _lblSizeVal, ReadSnowPageAndApply);
            _tbSpeed = AddSliderRow(p, "Скорость падения:", 3, 25, "0.3x", "2.5x", ref y, out _lblSpeedVal, ReadSnowPageAndApply);
            _tbWind = AddSliderRow(p, "Сила ветра:", 0, 30, "0.0x", "3.0x", ref y, out _lblWindVal, ReadSnowPageAndApply);
            _tbTurb = AddSliderRow(p, "Динамичность и порывы:", 0, 30, "0.0x", "3.0x", ref y, out _lblTurbVal, ReadSnowPageAndApply);
            _tbWinPile = AddSliderRow(p, "Макс. сугроб (окна):", 4, 32, "4 px", "32 px", ref y, out _lblWinPileVal, ReadSnowPageAndApply);
            _tbTaskPile = AddSliderRow(p, "Макс. сугроб (панель):", 6, 40, "6 px", "40 px", ref y, out _lblTaskPileVal, ReadSnowPageAndApply);

            y += 8;
            AddSectionHeader(p, "Взаимодействие", 18, ref y);

            _chkSettleWindows = AddCheck(p, "Снег остаётся на окнах и программах", ref y, ReadSnowPageAndApply);
            _chkSettleTaskbar = AddCheck(p, "Снег остаётся на панели задач", ref y, ReadSnowPageAndApply);
            _chkMouseSwirl = AddCheck(p, "Снежинки закручиваются от курсора", ref y, ReadSnowPageAndApply);
            _chkFullscreenPause = AddCheck(p, "Пауза в полноэкранных играх и видео", ref y, ReadSnowPageAndApply);
        }

        private void BuildPerfPage(Panel p)
        {
            int y = 16;
            AddSectionHeader(p, "Частота кадров (FPS)", 18, ref y);

            var lblFps = new Label { Text = "Целевой FPS:", Location = new Point(18, y + 4), AutoSize = true };
            _numFps = CreateNum(205, y, 88, 1, 9999);
            _numFps.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                ReadPerfPageAndApply(immediateSave: false);
            };
            p.Controls.Add(lblFps);
            p.Controls.Add(_numFps);

            // Quick FPS preset chips
            int[] presets = { 30, 60, 120, 144, 240 };
            int px = 302;
            foreach (int preset in presets)
            {
                int val = preset;
                var chip = new Button
                {
                    Text = val.ToString(),
                    Location = new Point(px, y),
                    Size = new Size(36, 25),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(36, 45, 60),
                    ForeColor = ForeColor,
                    Font = new Font("Segoe UI", 8.2f)
                };
                chip.FlatAppearance.BorderColor = Color.FromArgb(62, 78, 102);
                chip.Click += (s, e) =>
                {
                    _chkUncappedFps.Checked = false;
                    _numFps.Value = val;
                };
                p.Controls.Add(chip);
                px += 39;
            }
            y += 34;

            _chkUncappedFps = AddCheck(p, "Не ограничивать FPS (максимально возможная частота)", ref y, () =>
            {
                _numFps.Enabled = !_chkUncappedFps.Checked;
                ReadPerfPageAndApply(immediateSave: true);
            });

            var lblFpsNote = new Label
            {
                Text = "Можно ввести любое значение FPS или снять лимит полностью.",
                Location = new Point(20, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(145, 165, 192),
                Font = new Font("Segoe UI", 8.5f)
            };
            p.Controls.Add(lblFpsNote);
            y += 30;

            AddSectionHeader(p, "Оперативная память (RAM) и буферы", 18, ref y);

            var lblMem = new Label { Text = "Бюджет памяти (МБ):", Location = new Point(18, y + 4), AutoSize = true };
            _numMemBudget = CreateNum(205, y, 88, 64, 1024);
            _numMemBudget.Increment = 16;
            _numMemBudget.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _suppressEvents = true;
                int v = Math.Max(_tbMemBudget.Minimum, Math.Min(_tbMemBudget.Maximum, (int)_numMemBudget.Value));
                _tbMemBudget.Value = v;
                _suppressEvents = false;
                RefreshLabels();
                ReadPerfPageAndApply(immediateSave: false);
            };
            _numMemBudget.TextChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                int typed;
                if (int.TryParse(_numMemBudget.Text.Trim(), out typed) && typed >= 64 && typed <= 1024)
                {
                    _suppressEvents = true;
                    _tbMemBudget.Value = typed;
                    _suppressEvents = false;
                    RefreshLabels();
                    ReadPerfPageAndApply(immediateSave: false);
                }
            };
            p.Controls.Add(lblMem);
            p.Controls.Add(_numMemBudget);

            int[] memPresets = { 64, 128, 256, 512, 1024 };
            int mx = 302;
            foreach (int mp in memPresets)
            {
                int val = mp;
                int cw = val >= 1000 ? 44 : 37;
                var chip = new Button
                {
                    Text = val.ToString(),
                    Location = new Point(mx, y),
                    Size = new Size(cw, 25),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(36, 45, 60),
                    ForeColor = ForeColor,
                    Font = new Font("Segoe UI", 8.2f),
                    Cursor = Cursors.Hand
                };
                chip.FlatAppearance.BorderColor = Color.FromArgb(62, 78, 102);
                chip.Click += (s, e) => { _numMemBudget.Value = val; };
                p.Controls.Add(chip);
                mx += cw + 3;
            }
            y += 34;

            p.Controls.Add(new Label
            {
                Text = "Точная настройка:",
                Location = new Point(18, y + 4),
                AutoSize = true,
                ForeColor = Color.FromArgb(160, 182, 210)
            });
            _tbMemBudget = new ModernSlider
            {
                Location = new Point(205, y),
                Size = new Size(292, 34),
                Minimum = 64,
                Maximum = 1024,
                SmallChange = 16,
                LargeChange = 64,
                MinLabel = "64 МБ",
                MaxLabel = "1024 МБ",
                BackColor = BackColor
            };
            _tbMemBudget.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _suppressEvents = true;
                _numMemBudget.Value = Math.Max(_numMemBudget.Minimum, Math.Min(_numMemBudget.Maximum, _tbMemBudget.Value));
                _suppressEvents = false;
                RefreshLabels();
                ReadPerfPageAndApply(immediateSave: false);
            };
            _lblMemVal = new Label
            {
                Location = new Point(506, y + 4),
                Size = new Size(76, 20),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(180, 210, 245)
            };
            p.Controls.Add(_tbMemBudget);
            p.Controls.Add(_lblMemVal);
            y += 40;

            _lblMemDetails = new Label
            {
                Location = new Point(20, y),
                Size = new Size(560, 38),
                ForeColor = Color.FromArgb(162, 192, 224),
                Font = new Font("Segoe UI", 8.6f)
            };
            p.Controls.Add(_lblMemDetails);
            y += 48;

            AddSectionHeader(p, "Мониторинг в реальном времени", 18, ref y);

            var telBox = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(572, 66),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _lblTelemetry = new Label
            {
                Location = new Point(14, 12),
                Size = new Size(544, 44),
                ForeColor = Color.FromArgb(185, 225, 255),
                Font = new Font("Consolas", 9.5f)
            };
            telBox.Controls.Add(_lblTelemetry);
            p.Controls.Add(telBox);
        }

        private void BuildGarlandPage(Panel p)
        {
            int y = 14;
            AddSectionHeader(p, "Гирлянда наверху экрана", 18, ref y);

            _chkGarlandEnabled = AddCheck(p, "Показывать праздничную гирлянду наверху экрана", ref y, () => ReadGarlandPageAndApply(true));

            _garlandPreviewBox = new SnowmanPreviewPanel
            {
                Location = new Point(18, y),
                Size = new Size(524, 62),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _garlandPreviewBox.Paint += OnGarlandPreviewPaint;
            p.Controls.Add(_garlandPreviewBox);
            y += 74;

            p.Controls.Add(new Label { Text = "Режим свечения:", Location = new Point(18, y + 4), AutoSize = true });
            _cbGarlandEffectMode = new ModernDropdown
            {
                Location = new Point(222, y),
                Size = new Size(320, 26)
            };
            _cbGarlandEffectMode.Items.AddRange(new object[]
            {
                "Постоянное мягкое свечение",
                "Мягкое переливание",
                "Бегущие огоньки",
                "Волна яркости",
                "Искристое мерцание"
            });
            _cbGarlandEffectMode.SelectedIndexChanged += (s, e) => ReadGarlandPageAndApply(true);
            p.Controls.Add(_cbGarlandEffectMode);
            y += 32;

            p.Controls.Add(new Label { Text = "Цвет лампочек:", Location = new Point(18, y + 4), AutoSize = true });
            _cbGarlandColorMode = new ModernDropdown
            {
                Location = new Point(222, y),
                Size = new Size(320, 26)
            };
            _cbGarlandColorMode.Items.AddRange(new object[]
            {
                "Разноцветная (Классика)",
                "Тёплый белый (Уют)",
                "Холодная зима (Лёд)",
                "Праздничный неон",
                "Свой цвет"
            });
            _cbGarlandColorMode.SelectedIndexChanged += (s, e) => ReadGarlandPageAndApply(true);
            p.Controls.Add(_cbGarlandColorMode);
            y += 34;

            p.Controls.Add(new Label { Text = "Свой цвет (нажми):", Location = new Point(18, y + 5), AutoSize = true });
            _btnGarlandColor = new Button
            {
                Location = new Point(222, y),
                Size = new Size(64, 26),
                FlatStyle = FlatStyle.Flat,
                Text = "Выбрать",
                Font = new Font("Segoe UI", 8.2f),
                Cursor = Cursors.Hand
            };
            _btnGarlandColor.FlatAppearance.BorderColor = Color.FromArgb(120, 145, 175);
            _btnGarlandColor.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, Color = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GarlandCustomColorArgb))) })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _working.GarlandCustomColorArgb = dlg.Color.ToArgb();
                        _suppressEvents = true;
                        _working.GarlandColorMode = 4;
                        _cbGarlandColorMode.SelectedIndex = 4;
                        _suppressEvents = false;
                        UpdateColorSwatches();
                        ApplyLive(immediateSave: true);
                    }
                }
            };
            p.Controls.Add(_btnGarlandColor);

            int[] garlandSwatches = { unchecked((int)0xFFFFAA3B), unchecked((int)0xFFFF3B30), unchecked((int)0xFF28D458), unchecked((int)0xFF3A8EFF), unchecked((int)0xFFFF46B8) };
            int gx = 294;
            foreach (int argb in garlandSwatches)
            {
                int captured = argb;
                var sw = new Button
                {
                    Location = new Point(gx, y + 1),
                    Size = new Size(25, 24),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(captured),
                    Cursor = Cursors.Hand
                };
                sw.FlatAppearance.BorderColor = Color.FromArgb(120, 145, 175);
                sw.Click += (s, e) =>
                {
                    _working.GarlandCustomColorArgb = captured;
                    _suppressEvents = true;
                    _working.GarlandColorMode = 4;
                    _cbGarlandColorMode.SelectedIndex = 4;
                    _suppressEvents = false;
                    UpdateColorSwatches();
                    ApplyLive(immediateSave: true);
                };
                p.Controls.Add(sw);
                gx += 31;
            }
            y += 34;

            _tbGarlandBright = AddSliderRow(p, "Яркость свечения:", 30, 100, "30%", "100%", ref y, out _lblGarlandBrightVal, () => ReadGarlandPageAndApply(false));
            _tbGarlandBright.SmallChange = 5;
            _tbGarlandBright.LargeChange = 10;

            y += 2;
            AddSectionHeader(p, "Подстройка под разрешение экрана", 18, ref y);

            _chkGarlandAutoRes = AddCheck(p, "Автоматически подстраивать под разрешение монитора", ref y, () =>
            {
                if (_suppressEvents) return;
                bool auto = _chkGarlandAutoRes.Checked;
                _suppressEvents = true;
                if (auto)
                {
                    _cbGarlandResPreset.SelectedIndex = 0;
                    Rectangle scr = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.Bounds : new Rectangle(0, 0, 1920, 1080);
                    _numGarlandW.Value = Math.Max(_numGarlandW.Minimum, Math.Min(_numGarlandW.Maximum, scr.Width));
                    _numGarlandH.Value = Math.Max(_numGarlandH.Minimum, Math.Min(_numGarlandH.Maximum, scr.Height));
                }
                else
                {
                    SelectMatchingResPreset((int)_numGarlandW.Value, (int)_numGarlandH.Value);
                }
                _numGarlandW.Enabled = !auto;
                _numGarlandH.Enabled = !auto;
                _suppressEvents = false;
                ReadGarlandPageAndApply(true);
            });

            p.Controls.Add(new Label { Text = "Пресет разрешения:", Location = new Point(18, y + 4), AutoSize = true });
            _cbGarlandResPreset = new ModernDropdown
            {
                Location = new Point(222, y),
                Size = new Size(320, 26)
            };
            _cbGarlandResPreset.Items.AddRange(new object[]
            {
                "Авто (по монитору)",
                "1280 × 720 (HD)",
                "1366 × 768 (Ноутбук)",
                "1920 × 1080 (Full HD)",
                "2560 × 1440 (2K QHD)",
                "3840 × 2160 (4K UHD)",
                "Своё разрешение"
            });
            _cbGarlandResPreset.SelectedIndexChanged += (s, e) => OnGarlandPresetChanged();
            p.Controls.Add(_cbGarlandResPreset);
            y += 32;

            p.Controls.Add(new Label { Text = "Разрешение (Ш × В, px):", Location = new Point(18, y + 4), AutoSize = true });
            _numGarlandW = CreateNum(222, y, 78, 640, 7680);
            _numGarlandW.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _suppressEvents = true;
                _chkGarlandAutoRes.Checked = false;
                SelectMatchingResPreset((int)_numGarlandW.Value, (int)_numGarlandH.Value);
                _suppressEvents = false;
                ReadGarlandPageAndApply(false);
            };
            p.Controls.Add(_numGarlandW);

            p.Controls.Add(new Label { Text = "×", Location = new Point(305, y + 4), AutoSize = true });

            _numGarlandH = CreateNum(322, y, 78, 480, 4320);
            _numGarlandH.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _suppressEvents = true;
                _chkGarlandAutoRes.Checked = false;
                SelectMatchingResPreset((int)_numGarlandW.Value, (int)_numGarlandH.Value);
                _suppressEvents = false;
                ReadGarlandPageAndApply(false);
            };
            p.Controls.Add(_numGarlandH);
            y += 32;

            var infoBox = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(524, 42),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _lblGarlandResInfo = new Label
            {
                Location = new Point(12, 6),
                Size = new Size(500, 30),
                ForeColor = Color.FromArgb(162, 192, 224),
                Font = new Font("Segoe UI", 8.6f)
            };
            infoBox.Controls.Add(_lblGarlandResInfo);
            p.Controls.Add(infoBox);
        }

        private void BuildSnowmanPage(Panel p)
        {
            // Left: live animated preview panel
            var previewWrap = new Panel
            {
                Location = new Point(18, 16),
                Size = new Size(168, 256),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _previewBox = new SnowmanPreviewPanel
            {
                Location = new Point(8, 8),
                Size = new Size(152, 206),
                BackColor = Color.FromArgb(26, 33, 46)
            };
            _previewBox.Paint += OnPreviewPaint;

            var btnBgToggle = CreateButton("Фон: тёмный", 8, 220, 152);
            btnBgToggle.Height = 28;
            btnBgToggle.Font = new Font("Segoe UI", 8.5f);
            btnBgToggle.Click += (s, e) =>
            {
                _previewLightBg = !_previewLightBg;
                _previewBox.BackColor = _previewLightBg ? Color.FromArgb(245, 247, 250) : Color.FromArgb(26, 33, 46);
                btnBgToggle.Text = _previewLightBg ? "Фон: светлый" : "Фон: тёмный";
                _previewBox.Invalidate();
            };

            previewWrap.Controls.Add(_previewBox);
            previewWrap.Controls.Add(btnBgToggle);
            p.Controls.Add(previewWrap);

            // Right: customization controls
            int rx = 202;
            int y = 16;

            _chkSnowman = new CheckBox
            {
                Text = "Показывать случайного снеговика",
                Location = new Point(rx, y),
                AutoSize = true
            };
            _chkSnowman.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                ReadSnowmanPageAndApply(immediateSave: true);
            };
            p.Controls.Add(_chkSnowman);
            y += 30;

            var lblHatMode = new Label { Text = "Головной убор:", Location = new Point(rx, y + 4), AutoSize = true };
            _cbHatMode = new ModernDropdown
            {
                Location = new Point(rx + 122, y),
                Size = new Size(164, 26)
            };
            _cbHatMode.Items.AddRange(new object[] { "Случайный выбор", "Цилиндр", "Вязаная шапка" });
            _cbHatMode.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                ReadSnowmanPageAndApply(immediateSave: true);
            };
            p.Controls.Add(lblHatMode);
            p.Controls.Add(_cbHatMode);
            y += 34;

            _chkSnowmanRandomColors = new CheckBox
            {
                Text = "Случайная палитра при каждом появлении",
                Location = new Point(rx, y),
                AutoSize = true
            };
            _chkSnowmanRandomColors.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                ReadSnowmanPageAndApply(immediateSave: true);
            };
            p.Controls.Add(_chkSnowmanRandomColors);
            y += 32;

            // Hat color row + swatches
            _btnHatColor = AddColorRow(p, "Цвет цилиндра / шапки:", rx, ref y,
                new[] { Color.FromArgb(34, 38, 48), Color.FromArgb(30, 58, 110), Color.FromArgb(126, 31, 50), Color.FromArgb(31, 94, 75), Color.FromArgb(228, 236, 246) },
                c =>
                {
                    _working.SnowmanHatColorArgb = c.ToArgb();
                    _chkSnowmanRandomColors.Checked = false;
                    UpdateColorSwatches();
                    ApplyLive(immediateSave: true);
                });

            // Scarf color row + swatches
            _btnScarfColor = AddColorRow(p, "Цвет шарфа и ленты:", rx, ref y,
                new[] { Color.FromArgb(215, 48, 56), Color.FromArgb(32, 152, 162), Color.FromArgb(48, 108, 205), Color.FromArgb(216, 150, 36), Color.FromArgb(154, 62, 164) },
                c =>
                {
                    _working.SnowmanScarfColorArgb = c.ToArgb();
                    _chkSnowmanRandomColors.Checked = false;
                    UpdateColorSwatches();
                    ApplyLive(immediateSave: true);
                });

            // Scarf stripe color row + swatches
            _btnStripeColor = AddColorRow(p, "Цвет полос и отворота:", rx, ref y,
                new[] { Color.FromArgb(248, 225, 195), Color.FromArgb(255, 255, 255), Color.FromArgb(250, 212, 85), Color.FromArgb(165, 228, 250), Color.FromArgb(46, 54, 68) },
                c =>
                {
                    _working.SnowmanScarfStripeColorArgb = c.ToArgb();
                    _chkSnowmanRandomColors.Checked = false;
                    UpdateColorSwatches();
                    ApplyLive(immediateSave: true);
                });

            // Bottom timings & summon button
            int ty = 312;
            AddSectionHeader(p, "Появление на экране", 18, ref ty);

            var lblInt = new Label { Text = "Интервал появления (сек):", Location = new Point(20, ty + 4), AutoSize = true };
            _numMinSec = CreateNum(215, ty, 68, 5, 600);
            var lblDash = new Label { Text = "—", Location = new Point(289, ty + 4), AutoSize = true };
            _numMaxSec = CreateNum(309, ty, 68, 5, 1200);
            _numMinSec.ValueChanged += (s, e) => { if (!_suppressEvents) ReadSnowmanPageAndApply(false); };
            _numMaxSec.ValueChanged += (s, e) => { if (!_suppressEvents) ReadSnowmanPageAndApply(false); };
            p.Controls.Add(lblInt);
            p.Controls.Add(_numMinSec);
            p.Controls.Add(lblDash);
            p.Controls.Add(_numMaxSec);
            ty += 34;

            var lblLife = new Label { Text = "Время до таяния без клика (сек):", Location = new Point(20, ty + 4), AutoSize = true };
            _numLifeSec = CreateNum(245, ty, 74, 10, 600);
            _numLifeSec.ValueChanged += (s, e) => { if (!_suppressEvents) ReadSnowmanPageAndApply(false); };
            p.Controls.Add(lblLife);
            p.Controls.Add(_numLifeSec);
            ty += 42;

            var btnSummon = CreateButton("Позвать / обновить снеговика на экране", 18, ty, 310);
            btnSummon.BackColor = Color.FromArgb(40, 96, 158);
            btnSummon.Click += (s, e) =>
            {
                if (_onSpawnSnowman != null) _onSpawnSnowman();
            };
            p.Controls.Add(btnSummon);
        }

        private void BuildCursorPage(Panel p)
        {
            // Left column: Preview + Festive System Cursor (themed + per-shape custom + randomizer)
            int ly = 12;
            AddSectionHeader(p, "Новогодний курсор", 18, ref ly);

            _cursorPreviewBox = new SnowmanPreviewPanel
            {
                Location = new Point(18, ly),
                Size = new Size(248, 114),
                BackColor = Color.FromArgb(18, 24, 34)
            };
            _cursorPreviewTrailBmp = new Bitmap(248, 114, PixelFormat.Format32bppPArgb);
            _cursorPreviewBuf = new int[248 * 114];
            _previewAnimTime = 1.15f;
            for (int i = 0; i < _previewTrailPts.Length; i++)
            {
                float backT = (_previewAnimTime * 1.45f) - (_previewTrailPts.Length - 1 - i) * 0.16f;
                _previewTrailPts[i] = new PointF(
                    124f + (float)Math.Cos(backT) * 76f,
                    57f + (float)Math.Sin(backT * 2f) * 30f);
                int seq = _previewSeqCounter++;
                _previewTrailSeq[i] = seq;
                _previewTrailKinds[i] = PickPreviewTrailKind(_working.CursorTrailStyle, seq);
            }
            _previewTrailHead = _previewTrailPts.Length - 1;
            _cursorPreviewBox.Paint += OnCursorPreviewPaint;
            _cursorPreviewBox.MouseMove += (s, e) =>
            {
                _cursorPreviewHover = true;
                _cursorPreviewMouse = e.Location;
            };
            _cursorPreviewBox.MouseLeave += (s, e) => { _cursorPreviewHover = false; };
            p.Controls.Add(_cursorPreviewBox);
            ly += 120;

            _chkCursorThemeEnabled = new CheckBox
            {
                Text = "Заменить системный курсор",
                Location = new Point(18, ly),
                AutoSize = true
            };
            _chkCursorThemeEnabled.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_chkCursorThemeEnabled);
            ly += 22;

            _chkCursorReplaceHand = new CheckBox
            {
                Text = "Заменять также курсор «рука»",
                Location = new Point(18, ly),
                AutoSize = true
            };
            _chkCursorReplaceHand.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_chkCursorReplaceHand);
            ly += 22;

            _chkCursorRandom = new CheckBox
            {
                Text = "Случайный курсор и цвета",
                Location = new Point(18, ly),
                AutoSize = true
            };
            _chkCursorRandom.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CursorRandomEnabled = _chkCursorRandom.Checked;
                if (_chkCursorRandom.Checked)
                {
                    CursorEngine.RandomizeCursor(_uiRng, _working);
                    LoadValues(_working);
                }
                ApplyLive(immediateSave: true);
            };
            p.Controls.Add(_chkCursorRandom);
            ly += 26;

            p.Controls.Add(new Label { Text = "Вид:", Location = new Point(18, ly + 4), AutoSize = true });
            _cbCursorKind = new ModernDropdown
            {
                Location = new Point(66, ly),
                Size = new Size(200, 25)
            };
            _cbCursorKind.Items.AddRange(new object[]
            {
                "Хрустальная стрелка",
                "Новогодний колпак",
                "Волшебная палочка",
                "Карамельная трость",
                "Новогодняя ёлочка",
                "Зимняя варежка",
                "Свой файл (.cur / .ico / .png)"
            });
            _cbCursorKind.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CursorRandomEnabled = false;
                if (_chkCursorRandom != null)
                {
                    _suppressEvents = true;
                    _chkCursorRandom.Checked = false;
                    _suppressEvents = false;
                }
                if (_cbCursorKind.SelectedIndex >= 0)
                {
                    _working.CursorPreset = -1;
                    _working.CursorKind = _cbCursorKind.SelectedIndex;
                }
                RefreshCursorThemeDropdown();
                UpdateCursorModePanels();
                UpdateColorSwatches();
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_cbCursorKind);
            ly += 29;

            _lblCursorThemeLbl = new Label { Text = "Тема:", Location = new Point(18, ly + 4), AutoSize = true };
            p.Controls.Add(_lblCursorThemeLbl);
            _cbCursorTheme = new ModernDropdown
            {
                Location = new Point(66, ly),
                Size = new Size(200, 25)
            };
            _cbCursorTheme.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CursorRandomEnabled = false;
                if (_chkCursorRandom != null)
                {
                    _suppressEvents = true;
                    _chkCursorRandom.Checked = false;
                    _suppressEvents = false;
                }
                if (_cbCursorTheme.SelectedIndex >= 0)
                {
                    _working.CursorPreset = -1;
                    _working.SetActiveCursorTheme(_cbCursorTheme.SelectedIndex);
                    _working.SetActiveCursorUseCustom(false);
                }
                UpdateCursorModePanels();
                UpdateColorSwatches();
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_cbCursorTheme);
            ly += 29;

            _btnCursorCustomToggle = CreateActionButton("Сделать по-своему (свои цвета)...", 18, ly, 248, 26);
            _btnCursorCustomToggle.Click += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CursorPreset = -1;
                _working.SetActiveCursorUseCustom(!_working.GetActiveCursorUseCustom());
                UpdateCursorModePanels();
                UpdateColorSwatches();
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_btnCursorCustomToggle);
            ly += 30;

            // Dynamic panel 1: Cursor Theme Info & Preview Swatches
            _pnlCursorThemeInfo = new Panel
            {
                Location = new Point(18, ly),
                Size = new Size(248, 124),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _lblCursorThemeTitle = new Label
            {
                Location = new Point(10, 8),
                Size = new Size(228, 18),
                ForeColor = Color.FromArgb(198, 222, 248),
                Font = new Font("Segoe UI", 8.4f, FontStyle.Bold),
                AutoEllipsis = true,
                Text = "Палитра темы:"
            };
            _pnlCursorThemeInfo.Controls.Add(_lblCursorThemeTitle);

            _cursorThemeSwatches = new Panel[2];
            for (int i = 0; i < 2; i++)
            {
                var sw = CreateColorPreviewSquare(10 + i * 42, 32, 34, 22);
                _cursorThemeSwatches[i] = sw;
                _pnlCursorThemeInfo.Controls.Add(sw);
            }
            _lblCursorThemeDecor = new Label
            {
                Location = new Point(98, 30),
                Size = new Size(140, 28),
                ForeColor = Color.FromArgb(156, 186, 220),
                Font = new Font("Segoe UI", 8.0f),
                Text = "Декор: Снежинка"
            };
            _pnlCursorThemeInfo.Controls.Add(_lblCursorThemeDecor);
            _pnlCursorThemeInfo.Controls.Add(new Label
            {
                Location = new Point(10, 64),
                Size = new Size(228, 50),
                ForeColor = Color.FromArgb(136, 166, 200),
                Font = new Font("Segoe UI", 8.0f),
                Text = "У каждого курсора — свои темы.\nДля ручной настройки цветов и декора\nнажми кнопку выше."
            });
            p.Controls.Add(_pnlCursorThemeInfo);

            // Dynamic panel 2: Per-shape Custom Constructor (Decor + Primary + Accent + Quick chips)
            _pnlCursorCreator = new Panel
            {
                Location = new Point(18, ly),
                Size = new Size(248, 124),
                BackColor = BackColor,
                Visible = false
            };
            _pnlCursorCreator.Controls.Add(new Label { Text = "Декор:", Location = new Point(0, 4), AutoSize = true });
            _cbCursorDecor = new ModernDropdown { Location = new Point(58, 0), Size = new Size(190, 25) };
            _cbCursorDecor.Items.AddRange(new object[]
            {
                "Без декора",
                "Снежинка",
                "Золотая звезда",
                "Ёлочный шарик",
                "Колокольчик"
            });
            _cbCursorDecor.SelectedIndexChanged += (s, e) => { if (!_suppressEvents) ReadCursorPageAndApply(true); };
            _pnlCursorCreator.Controls.Add(_cbCursorDecor);

            _pnlCursorCreator.Controls.Add(new Label { Text = "Цвета:", Location = new Point(0, 36), AutoSize = true });
            _btnCursorPrimary = new Button
            {
                Text = "Основа",
                Location = new Point(58, 32),
                Size = new Size(92, 26),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.2f),
                Cursor = Cursors.Hand
            };
            _btnCursorPrimary.FlatAppearance.BorderColor = Color.FromArgb(140, 165, 195);
            _btnCursorPrimary.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, Color = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GetActiveCursorPrimaryArgb()))) })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _working.CursorPreset = -1;
                        _working.CursorRandomEnabled = false;
                        if (_chkCursorRandom != null) { _suppressEvents = true; _chkCursorRandom.Checked = false; _suppressEvents = false; }
                        _working.SetActiveCursorPrimaryArgb(dlg.Color.ToArgb());
                        _working.SetActiveCursorUseCustom(true);
                        UpdateCursorModePanels();
                        UpdateColorSwatches();
                        ApplyLive(immediateSave: true);
                    }
                }
            };
            _btnCursorAccent = new Button
            {
                Text = "Акцент",
                Location = new Point(156, 32),
                Size = new Size(92, 26),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.2f),
                Cursor = Cursors.Hand
            };
            _btnCursorAccent.FlatAppearance.BorderColor = Color.FromArgb(140, 165, 195);
            _btnCursorAccent.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, Color = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GetActiveCursorAccentArgb()))) })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _working.CursorPreset = -1;
                        _working.CursorRandomEnabled = false;
                        if (_chkCursorRandom != null) { _suppressEvents = true; _chkCursorRandom.Checked = false; _suppressEvents = false; }
                        _working.SetActiveCursorAccentArgb(dlg.Color.ToArgb());
                        _working.SetActiveCursorUseCustom(true);
                        UpdateCursorModePanels();
                        UpdateColorSwatches();
                        ApplyLive(immediateSave: true);
                    }
                }
            };
            _pnlCursorCreator.Controls.Add(_btnCursorPrimary);
            _pnlCursorCreator.Controls.Add(_btnCursorAccent);

            _pnlCursorCreator.Controls.Add(new Label { Text = "Быстро:", Location = new Point(0, 67), AutoSize = true });
            Color[] quickCols =
            {
                Color.FromArgb(66, 184, 255),
                Color.FromArgb(232, 46, 62),
                Color.FromArgb(34, 170, 86),
                Color.FromArgb(255, 198, 52),
                Color.FromArgb(172, 92, 245)
            };
            int qx = 58;
            foreach (Color qc in quickCols)
            {
                Color col = qc;
                var sw = new Button
                {
                    Location = new Point(qx, 64),
                    Size = new Size(24, 22),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = col,
                    Cursor = Cursors.Hand
                };
                sw.FlatAppearance.BorderColor = Color.FromArgb(120, 145, 175);
                sw.Click += (s, e) =>
                {
                    _working.CursorPreset = -1;
                    _working.CursorRandomEnabled = false;
                    if (_chkCursorRandom != null) { _suppressEvents = true; _chkCursorRandom.Checked = false; _suppressEvents = false; }
                    _working.SetActiveCursorPrimaryArgb(col.ToArgb());
                    _working.SetActiveCursorUseCustom(true);
                    UpdateCursorModePanels();
                    UpdateColorSwatches();
                    ApplyLive(immediateSave: true);
                };
                _pnlCursorCreator.Controls.Add(sw);
                qx += 28;
            }
            _pnlCursorCreator.Controls.Add(new Label
            {
                Location = new Point(0, 92),
                Size = new Size(248, 30),
                ForeColor = Color.FromArgb(140, 168, 200),
                Font = new Font("Segoe UI", 8.0f),
                Text = "Нажми «Основа» или «Акцент» сверху,\nчтобы задать любой свой цвет."
            });
            p.Controls.Add(_pnlCursorCreator);

            // Dynamic panel 3: Custom Cursor File (.cur / .ico / .png)
            _pnlCursorFile = new Panel
            {
                Location = new Point(18, 258),
                Size = new Size(248, 183),
                BackColor = BackColor,
                Visible = false
            };
            _pnlCursorFile.Controls.Add(new Label { Text = "Файл (.cur / .ico / .png):", Location = new Point(0, 4), AutoSize = true });
            _lblCursorFileName = new Label
            {
                Location = new Point(0, 26),
                Size = new Size(160, 26),
                BackColor = Color.FromArgb(32, 40, 54),
                ForeColor = Color.FromArgb(210, 226, 246),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0),
                Font = new Font("Segoe UI", 8.2f)
            };
            var btnBrowseCursor = CreateButton("Выбрать", 166, 25, 82);
            btnBrowseCursor.Height = 28;
            btnBrowseCursor.Font = new Font("Segoe UI", 8.5f);
            btnBrowseCursor.Click += (s, e) =>
            {
                using (var dlg = new OpenFileDialog
                {
                    Title = "Выберите файл курсора или картинки",
                    Filter = "Курсоры и картинки (*.cur;*.ico;*.png;*.jpg;*.bmp)|*.cur;*.ico;*.png;*.jpg;*.bmp|Все файлы (*.*)|*.*"
                })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _working.CursorPreset = -1;
                        _working.CursorCustomFilePath = dlg.FileName;
                        _working.CursorKind = 6;
                        LoadValues(_working);
                        ApplyLive(immediateSave: true);
                    }
                }
            };
            _pnlCursorFile.Controls.Add(_lblCursorFileName);
            _pnlCursorFile.Controls.Add(btnBrowseCursor);

            _pnlCursorFile.Controls.Add(new Label { Text = "Точка клика:", Location = new Point(0, 64), AutoSize = true });
            _cbCursorHotspot = new ModernDropdown { Location = new Point(92, 60), Size = new Size(156, 26) };
            _cbCursorHotspot.Items.AddRange(new object[] { "Левый верх", "Центр", "Верх-центр" });
            _cbCursorHotspot.SelectedIndexChanged += (s, e) => { if (!_suppressEvents) ReadCursorPageAndApply(true); };
            _pnlCursorFile.Controls.Add(_cbCursorHotspot);
            p.Controls.Add(_pnlCursorFile);

            int csy = 445;
            p.Controls.Add(new Label { Text = "Размер:", Location = new Point(18, csy + 4), AutoSize = true });
            _tbCursorSize = new ModernSlider
            {
                Location = new Point(74, csy),
                Size = new Size(144, 34),
                Minimum = 24,
                Maximum = 64,
                SmallChange = 2,
                LargeChange = 8,
                MinLabel = "24 px",
                MaxLabel = "64 px",
                BackColor = BackColor
            };
            _tbCursorSize.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                RefreshLabels();
                ReadCursorPageAndApply(false);
            };
            p.Controls.Add(_tbCursorSize);
            _lblCursorSizeVal = new Label
            {
                Location = new Point(218, csy + 4),
                Size = new Size(48, 18),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(180, 210, 245)
            };
            p.Controls.Add(_lblCursorSizeVal);

            // Right column: Festive Cursor Trail
            int rx = 284;
            int ry = 12;
            AddSectionHeader(p, "Новогодний след за курсором", rx, ref ry);

            _chkTrailEnabled = new CheckBox
            {
                Text = "Включить след от курсора",
                Location = new Point(rx, ry),
                AutoSize = true
            };
            _chkTrailEnabled.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_chkTrailEnabled);
            ry += 22;

            _chkTrailRandomStyleColors = new CheckBox
            {
                Text = "Случайный след (4 разных цвета)",
                Location = new Point(rx, ry),
                AutoSize = true
            };
            _chkTrailRandomStyleColors.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CursorTrailRandomEnabled = _chkTrailRandomStyleColors.Checked;
                if (_chkTrailRandomStyleColors.Checked)
                {
                    TrailSpriteCache.RandomizeTrailAndFourColors(_uiRng, _working);
                    LoadValues(_working);
                }
                ApplyLive(immediateSave: true);
            };
            p.Controls.Add(_chkTrailRandomStyleColors);
            ry += 22;

            _chkTrailRandomOrder = new CheckBox
            {
                Text = "Случайный порядок цветов",
                Location = new Point(rx, ry),
                AutoSize = true
            };
            _chkTrailRandomOrder.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CursorTrailRandomOrderEnabled = _chkTrailRandomOrder.Checked;
                if (_chkTrailRandomOrder.Checked)
                    RefreshRandomOrderSample();
                UpdateTrailModePanels();
                UpdateColorSwatches();
                if (_cursorPreviewBox != null) _cursorPreviewBox.Invalidate();
                ApplyLive(immediateSave: true);
            };
            p.Controls.Add(_chkTrailRandomOrder);
            ry += 25;

            p.Controls.Add(new Label { Text = "Вид следа:", Location = new Point(rx, ry + 4), AutoSize = true });
            _cbTrailStyle = new ModernDropdown
            {
                Location = new Point(rx + 88, ry),
                Size = new Size(230, 25)
            };
            _cbTrailStyle.Items.AddRange(new object[]
            {
                "Гирлянда (огоньки на проводе)",
                "Карамельные трости",
                "Имбирные печеньки",
                "Снежинки и кристаллы",
                "Бенгальские искры и звёзды",
                "Ёлочные шарики и игрушки",
                "Новогодний микс"
            });
            _cbTrailStyle.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CursorTrailRandomEnabled = false;
                if (_chkTrailRandomStyleColors != null) { _suppressEvents = true; _chkTrailRandomStyleColors.Checked = false; _suppressEvents = false; }
                if (_cbTrailStyle.SelectedIndex >= 0)
                    _working.CursorTrailStyle = _cbTrailStyle.SelectedIndex;
                for (int i = 0; i < _previewTrailKinds.Length; i++)
                    _previewTrailKinds[i] = PickPreviewTrailKind(_working.CursorTrailStyle, _previewTrailSeq[i]);
                RefreshTrailThemeDropdown();
                UpdateTrailModePanels();
                UpdateColorSwatches();
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_cbTrailStyle);
            ry += 28;

            p.Controls.Add(new Label { Text = "Тема следа:", Location = new Point(rx, ry + 4), AutoSize = true });
            _cbTrailTheme = new ModernDropdown
            {
                Location = new Point(rx + 88, ry),
                Size = new Size(230, 25)
            };
            _cbTrailTheme.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CursorTrailRandomEnabled = false;
                if (_chkTrailRandomStyleColors != null) { _suppressEvents = true; _chkTrailRandomStyleColors.Checked = false; _suppressEvents = false; }
                if (_cbTrailTheme.SelectedIndex >= 0)
                {
                    _working.SetActiveTrailTheme(_cbTrailTheme.SelectedIndex);
                    _working.SetActiveTrailUseCustom(false);
                }
                UpdateTrailModePanels();
                UpdateColorSwatches();
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_cbTrailTheme);
            ry += 28;

            _btnTrailCustomToggle = CreateActionButton("Сделать по-своему (свои цвета)...", rx, ry, 318, 25);
            _btnTrailCustomToggle.Click += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.SetActiveTrailUseCustom(!_working.GetActiveTrailUseCustom());
                UpdateTrailModePanels();
                UpdateColorSwatches();
                ReadCursorPageAndApply(true);
            };
            p.Controls.Add(_btnTrailCustomToggle);
            ry += 29;

            _pnlTrailThemeInfo = new Panel
            {
                Location = new Point(rx, ry),
                Size = new Size(318, 114),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _lblTrailThemeTitle = new Label
            {
                Location = new Point(12, 6),
                Size = new Size(294, 18),
                ForeColor = Color.FromArgb(198, 222, 248),
                Font = new Font("Segoe UI", 8.4f, FontStyle.Bold),
                AutoEllipsis = true,
                Text = "Палитра темы:"
            };
            _pnlTrailThemeInfo.Controls.Add(_lblTrailThemeTitle);

            _trailThemeSwatches = new Panel[4];
            for (int i = 0; i < 4; i++)
            {
                var sw = CreateColorPreviewSquare(12 + i * 38, 26, 30, 21);
                _trailThemeSwatches[i] = sw;
                _pnlTrailThemeInfo.Controls.Add(sw);
            }
            _pnlTrailThemeInfo.Controls.Add(new Label
            {
                Location = new Point(168, 26),
                Size = new Size(140, 24),
                ForeColor = Color.FromArgb(148, 178, 212),
                Font = new Font("Segoe UI", 7.9f),
                Text = "4 оттенка темы\nдля этого следа"
            });

            _pnlTrailThemeInfo.Controls.Add(new Label
            {
                Location = new Point(12, 54),
                Size = new Size(66, 16),
                ForeColor = Color.FromArgb(168, 196, 226),
                Font = new Font("Segoe UI", 8.0f),
                Text = "Порядок:"
            });
            _trailThemeOrderBoxes = new Panel[SnowSettings.TrailOrderLen];
            for (int i = 0; i < SnowSettings.TrailOrderLen; i++)
            {
                var ob = CreateColorPreviewSquare(82 + i * 24, 53, 19, 16);
                _trailThemeOrderBoxes[i] = ob;
                _pnlTrailThemeInfo.Controls.Add(ob);
            }

            _pnlTrailThemeInfo.Controls.Add(new Label
            {
                Location = new Point(12, 76),
                Size = new Size(294, 34),
                ForeColor = Color.FromArgb(136, 166, 200),
                Font = new Font("Segoe UI", 7.9f),
                Text = "Галочка «Случайный порядок» перемешивает\nочерёдность этих 4 цветов прямо в полёте."
            });
            p.Controls.Add(_pnlTrailThemeInfo);

            _pnlTrailCustomColors = new Panel
            {
                Location = new Point(rx, ry),
                Size = new Size(318, 114),
                BackColor = Color.FromArgb(16, 21, 30),
                Visible = false
            };
            _pnlTrailCustomColors.Controls.Add(new Label
            {
                Location = new Point(12, 6),
                Size = new Size(294, 16),
                ForeColor = Color.FromArgb(198, 222, 248),
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Text = "Свои 4 цвета (нажми на цвет, чтобы изменить):"
            });

            _btnTrailColors = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                var cbtn = new Button
                {
                    Text = "Цвет " + (i + 1),
                    Location = new Point(12 + i * 75, 24),
                    Size = new Size(69, 26),
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.0f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                cbtn.FlatAppearance.BorderColor = Color.FromArgb(128, 152, 184);
                cbtn.Click += (s, e) =>
                {
                    Color cur = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GetActiveTrailColorArgb(slot))));
                    using (var dlg = new ColorDialog { FullOpen = true, Color = cur })
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK)
                        {
                            _working.CursorTrailRandomEnabled = false;
                            if (_chkTrailRandomStyleColors != null) { _suppressEvents = true; _chkTrailRandomStyleColors.Checked = false; _suppressEvents = false; }
                            _working.SetActiveTrailColorArgb(slot, dlg.Color.ToArgb());
                            _working.SetActiveTrailUseCustom(true);
                            UpdateTrailModePanels();
                            UpdateColorSwatches();
                            ApplyLive(immediateSave: true);
                        }
                    }
                };
                _btnTrailColors[i] = cbtn;
                _pnlTrailCustomColors.Controls.Add(cbtn);
            }

            _pnlTrailCustomColors.Controls.Add(new Label
            {
                Location = new Point(12, 56),
                Size = new Size(66, 16),
                ForeColor = Color.FromArgb(168, 196, 226),
                Font = new Font("Segoe UI", 8.0f),
                Text = "Порядок:"
            });
            _trailCustomOrderBoxes = new Panel[SnowSettings.TrailOrderLen];
            for (int i = 0; i < SnowSettings.TrailOrderLen; i++)
            {
                var ob = CreateColorPreviewSquare(82 + i * 24, 55, 19, 16);
                _trailCustomOrderBoxes[i] = ob;
                _pnlTrailCustomColors.Controls.Add(ob);
            }

            _pnlTrailCustomColors.Controls.Add(new Label
            {
                Location = new Point(12, 77),
                Size = new Size(294, 34),
                ForeColor = Color.FromArgb(136, 166, 200),
                Font = new Font("Segoe UI", 7.9f),
                Text = "В «Случайном следе» все 4 цвета разные.\n«Случайный порядок» может повторять цвета."
            });
            p.Controls.Add(_pnlTrailCustomColors);
            ry += 118;

            _tbTrailSize = AddCompactSliderRow(p, "Размер:", rx, 50, 200, "50%", "200%", ref ry, out _lblTrailSizeVal, () => ReadCursorPageAndApply(false));
            _tbTrailSize.SmallChange = 10;
            _tbTrailSize.LargeChange = 25;
            ry -= 3;

            _tbTrailLength = AddCompactSliderRow(p, "Длина следа:", rx, 40, 250, "40%", "250%", ref ry, out _lblTrailLengthVal, () => ReadCursorPageAndApply(false));
            _tbTrailLength.SmallChange = 10;
            _tbTrailLength.LargeChange = 25;
            ry -= 3;

            _tbTrailDensity = AddCompactSliderRow(p, "Плотность:", rx, 40, 200, "40%", "200%", ref ry, out _lblTrailDensityVal, () => ReadCursorPageAndApply(false));
            _tbTrailDensity.SmallChange = 10;
            _tbTrailDensity.LargeChange = 25;

            var trailNoteBox = new Panel
            {
                Location = new Point(rx, ry + 1),
                Size = new Size(318, 66),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            trailNoteBox.Controls.Add(new Label
            {
                Location = new Point(12, 7),
                Size = new Size(294, 54),
                ForeColor = Color.FromArgb(158, 186, 218),
                Font = new Font("Segoe UI", 8.05f),
                Text = "• След работает даже при выключенном снеге.\n• У курсора и следа — свои темы, конструкторы и случайный выбор.\n• При выходе системный курсор возвращается сам."
            });
            p.Controls.Add(trailNoteBox);
            RefreshCursorThemeDropdown();
            UpdateCursorModePanels();
            RefreshTrailThemeDropdown();
            UpdateTrailModePanels();
        }

        private static Button CreateActionButton(string text, int x, int y, int w, int h)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 44, 68),
                ForeColor = Color.FromArgb(224, 238, 255),
                Font = new Font("Segoe UI", 8.4f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(72, 132, 204);
            return btn;
        }

        private static Panel CreateColorPreviewSquare(int x, int y, int w, int h)
        {
            var sw = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = Color.White
            };
            sw.Paint += (s, e) =>
            {
                var sp = (Panel)s;
                using (var pen = new Pen(Color.FromArgb(95, 118, 148), 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, sp.Width - 1, sp.Height - 1);
            };
            return sw;
        }

        private ModernSlider AddCompactSliderRow(Panel p, string title, int x, int min, int max, string minLabel, string maxLabel, ref int y, out Label valLabel, Action onChanged)
        {
            var lbl = new Label { Text = title, Location = new Point(x, y + 4), AutoSize = true };
            valLabel = new Label
            {
                Location = new Point(x + 266, y + 4),
                Size = new Size(52, 20),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(180, 210, 245)
            };
            var tb = new ModernSlider
            {
                Location = new Point(x + 96, y),
                Size = new Size(166, 34),
                Minimum = min,
                Maximum = max,
                MinLabel = minLabel,
                MaxLabel = maxLabel,
                BackColor = BackColor
            };
            p.Controls.Add(lbl);
            p.Controls.Add(tb);
            p.Controls.Add(valLabel);
            tb.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                RefreshLabels();
                onChanged();
            };
            y += 38;
            return tb;
        }

        private void BuildUpdatesPage(Panel p)
        {
            int y = 16;
            AddSectionHeader(p, "Обновления по сети", 18, ref y);

            var lblVer = new Label
            {
                Text = "Текущая установленная версия: v" + Updater.CurrentVersion,
                Location = new Point(18, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(205, 228, 252)
            };
            p.Controls.Add(lblVer);
            y += 30;

            _chkAutoCheckUpdates = AddCheck(p, "Автоматически проверять обновления при запуске", ref y, () => ReadUpdatesPageAndApply(true));
            _chkAutoInstallUpdates = AddCheck(p, "Скачивать и устанавливать обновления автоматически", ref y, () => ReadUpdatesPageAndApply(true));

            y += 6;
            var lblSrc = new Label
            {
                Text = "Источник обновлений (репозиторий GitHub или HTTPS URL на version.json):",
                Location = new Point(18, y),
                AutoSize = true
            };
            p.Controls.Add(lblSrc);
            y += 22;

            _txtUpdateSource = new TextBox
            {
                Location = new Point(18, y),
                Size = new Size(472, 25),
                BackColor = Color.FromArgb(36, 44, 58),
                ForeColor = ForeColor,
                BorderStyle = BorderStyle.FixedSingle
            };
            _txtUpdateSource.TextChanged += (s, e) =>
            {
                if (!_suppressEvents) ReadUpdatesPageAndApply(false);
            };
            p.Controls.Add(_txtUpdateSource);
            y += 34;

            var statusBox = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(472, 130),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _lblUpdateStatus = new Label
            {
                Location = new Point(12, 10),
                Size = new Size(448, 86),
                ForeColor = Color.FromArgb(185, 220, 252),
                Text = "Нажмите «Проверить сейчас», чтобы проверить наличие новой версии."
            };
            _pbUpdate = new ProgressBar
            {
                Location = new Point(12, 102),
                Size = new Size(448, 16),
                Minimum = 0,
                Maximum = 100,
                Visible = false
            };
            statusBox.Controls.Add(_lblUpdateStatus);
            statusBox.Controls.Add(_pbUpdate);
            p.Controls.Add(statusBox);
            y += 144;

            _btnCheckUpdate = CreateButton("Проверить сейчас", 18, y, 175);
            _btnCheckUpdate.Click += (s, e) => StartUpdateCheck();

            _btnInstallUpdate = CreateButton("Скачать и установить", 204, y, 200);
            _btnInstallUpdate.BackColor = Color.FromArgb(38, 122, 86);
            _btnInstallUpdate.Enabled = false;
            _btnInstallUpdate.Click += (s, e) => StartUpdateDownloadAndApply();

            p.Controls.Add(_btnCheckUpdate);
            p.Controls.Add(_btnInstallUpdate);
            y += 46;

            var lblTip = new Label
            {
                Location = new Point(18, y),
                Size = new Size(472, 54),
                ForeColor = Color.FromArgb(145, 165, 192),
                Font = new Font("Segoe UI", 8.5f),
                Text = "Обновления загружаются по HTTPS с GitHub с проверкой SHA-256. Если включена автоустановка, новая версия скачается и применится автоматически с сохранением настроек."
            };
            p.Controls.Add(lblTip);
        }

        private void StartUpdateCheck()
        {
            _btnCheckUpdate.Enabled = false;
            _btnInstallUpdate.Enabled = false;
            _pendingUpdateInfo = null;
            _lblUpdateStatus.Text = "Проверка обновлений...";
            string src = _txtUpdateSource.Text;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                UpdateCheckResult res = Updater.CheckForUpdate(src);
                try
                {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (IsDisposed) return;
                            _btnCheckUpdate.Enabled = true;
                            if (!string.IsNullOrEmpty(res.ErrorMessage))
                            {
                                _lblUpdateStatus.Text = res.ErrorMessage;
                            }
                            else if (res.UpdateAvailable && res.Info != null)
                            {
                                _pendingUpdateInfo = res.Info;
                                _lblUpdateStatus.Text = string.Format(
                                    "Доступна новая версия {0} (сейчас v{1})!\n{2}",
                                    res.Info.Version, Updater.CurrentVersion, res.Info.ReleaseNotes ?? "");
                                _btnInstallUpdate.Enabled = true;
                            }
                            else if (res.Info != null)
                            {
                                _lblUpdateStatus.Text = string.Format(
                                    "Установлена актуальная версия (v{0}).", Updater.CurrentVersion);
                            }
                        }));
                    }
                }
                catch { }
            });
        }

        private void StartUpdateDownloadAndApply()
        {
            UpdateInfo info = _pendingUpdateInfo;
            if (info == null) return;

            _btnCheckUpdate.Enabled = false;
            _btnInstallUpdate.Enabled = false;
            _pbUpdate.Value = 0;
            _pbUpdate.Visible = true;
            _lblUpdateStatus.Text = "Скачивание обновления " + info.Version + "...";

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string tempExe = Updater.DownloadAndVerifyUpdate(info, pct =>
                    {
                        try
                        {
                            if (!IsDisposed && IsHandleCreated)
                                BeginInvoke((Action)(() => { if (!IsDisposed) _pbUpdate.Value = pct; }));
                        }
                        catch { }
                    });

                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (IsDisposed) return;
                            _lblUpdateStatus.Text = "Перезапуск и установка обновления...";
                            string targetExe = Application.ExecutablePath;
                            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
                            Updater.LaunchUpdateRelayAndExit(tempExe, targetExe, pid);
                            if (_onRestartForUpdate != null) _onRestartForUpdate();
                            else if (_onExitApp != null) _onExitApp();
                        }));
                    }
                }
                catch (Exception ex)
                {
                    try
                    {
                        if (!IsDisposed && IsHandleCreated)
                        {
                            BeginInvoke((Action)(() =>
                            {
                                if (IsDisposed) return;
                                _pbUpdate.Visible = false;
                                _btnCheckUpdate.Enabled = true;
                                _btnInstallUpdate.Enabled = true;
                                _lblUpdateStatus.Text = "Ошибка установки обновления: " + ex.Message;
                            }));
                        }
                    }
                    catch { }
                }
            });
        }

        private void ReadUpdatesPageAndApply(bool immediateSave)
        {
            _working.AutoCheckUpdates = _chkAutoCheckUpdates.Checked;
            _working.AutoInstallUpdates = _chkAutoInstallUpdates.Checked;
            _working.UpdateSource = (_txtUpdateSource.Text ?? "").Trim();
            ApplyLive(immediateSave);
        }

        private Button AddColorRow(Panel p, string title, int x, ref int y, Color[] presets, Action<Color> onPick)
        {
            var lbl = new Label { Text = title, Location = new Point(x, y), AutoSize = true };
            p.Controls.Add(lbl);
            y += 20;

            var mainBtn = new Button
            {
                Text = "Выбрать...",
                Location = new Point(x, y),
                Size = new Size(92, 26),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.3f)
            };
            mainBtn.FlatAppearance.BorderColor = Color.FromArgb(140, 165, 195);
            mainBtn.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, Color = mainBtn.BackColor })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        onPick(dlg.Color);
                }
            };
            p.Controls.Add(mainBtn);

            int sx = x + 100;
            foreach (Color c in presets)
            {
                Color col = c;
                var sw = new Button
                {
                    Location = new Point(sx, y + 1),
                    Size = new Size(24, 24),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = col,
                    Cursor = Cursors.Hand
                };
                sw.FlatAppearance.BorderColor = Color.FromArgb(120, 145, 175);
                sw.Click += (s, e) => onPick(col);
                p.Controls.Add(sw);
                sx += 28;
            }

            y += 34;
            return mainBtn;
        }

        private void AddSectionHeader(Panel p, string text, int x, ref int y)
        {
            var lbl = new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(145, 195, 250)
            };
            p.Controls.Add(lbl);
            y += 24;
        }

        private ModernSlider AddSliderRow(Panel p, string title, int min, int max, string minLabel, string maxLabel, ref int y, out Label valLabel, Action onChanged)
        {
            var lbl = new Label { Text = title, Location = new Point(18, y + 3), AutoSize = true };
            valLabel = new Label
            {
                Location = new Point(422, y + 3),
                Size = new Size(66, 20),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(180, 210, 245)
            };
            var tb = new ModernSlider
            {
                Location = new Point(215, y - 1),
                Size = new Size(202, 36),
                Minimum = min,
                Maximum = max,
                MinLabel = minLabel,
                MaxLabel = maxLabel,
                BackColor = BackColor
            };
            p.Controls.Add(lbl);
            p.Controls.Add(tb);
            p.Controls.Add(valLabel);

            tb.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                RefreshLabels();
                onChanged();
            };
            y += 39;
            return tb;
        }

        private CheckBox AddCheck(Panel p, string text, ref int y, Action onChanged)
        {
            var chk = new CheckBox { Text = text, Location = new Point(20, y), AutoSize = true };
            chk.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                onChanged();
            };
            p.Controls.Add(chk);
            y += 26;
            return chk;
        }

        private NumericUpDown CreateNum(int x, int y, int w, int min, int max)
        {
            return new NumericUpDown
            {
                Location = new Point(x, y),
                Width = w,
                Minimum = min,
                Maximum = max,
                BackColor = Color.FromArgb(36, 44, 58),
                ForeColor = ForeColor
            };
        }

        private Button CreateButton(string text, int x, int y, int w)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(42, 52, 68),
                ForeColor = ForeColor,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(68, 84, 108);
            return b;
        }

        private void LoadValues(SnowSettings s)
        {
            _suppressEvents = true;
            try
            {
                _tbDensity.Value = Clamp(_tbDensity, s.FlakeDensityPercent);
                _numDensity.Value = Math.Max(_numDensity.Minimum, Math.Min(_numDensity.Maximum, s.FlakeDensityPercent));
                _tbSize.Value = Clamp(_tbSize, (int)Math.Round(s.FlakeSizeMultiplier * 10f));
                _tbSpeed.Value = Clamp(_tbSpeed, (int)Math.Round(s.FallSpeedMultiplier * 10f));
                _tbWind.Value = Clamp(_tbWind, (int)Math.Round(s.WindStrength * 10f));
                _tbTurb.Value = Clamp(_tbTurb, (int)Math.Round(s.TurbulenceStrength * 10f));
                _tbWinPile.Value = Clamp(_tbWinPile, s.MaxWindowPileHeight);
                _tbTaskPile.Value = Clamp(_tbTaskPile, s.MaxTaskbarPileHeight);

                _chkSettleWindows.Checked = s.SettleOnWindows;
                _chkSettleTaskbar.Checked = s.SettleOnTaskbar;
                _chkMouseSwirl.Checked = s.MouseSwirl;
                _chkFullscreenPause.Checked = s.PauseOnFullscreen;

                _numFps.Value = Math.Max(_numFps.Minimum, Math.Min(_numFps.Maximum, s.TargetFps));
                _chkUncappedFps.Checked = s.UncappedFps;
                _numFps.Enabled = !s.UncappedFps;
                int memClamped = Clamp(_tbMemBudget, s.MemoryBudgetMb);
                _tbMemBudget.Value = memClamped;
                _numMemBudget.Value = memClamped;

                _chkSnowman.Checked = s.SnowmanEnabled;
                _cbHatMode.SelectedIndex = (int)s.SnowmanHatMode;
                _chkSnowmanRandomColors.Checked = s.SnowmanRandomColors;
                _numMinSec.Value = Math.Max(_numMinSec.Minimum, Math.Min(_numMinSec.Maximum, s.SnowmanMinIntervalSec));
                _numMaxSec.Value = Math.Max(_numMaxSec.Minimum, Math.Min(_numMaxSec.Maximum, s.SnowmanMaxIntervalSec));
                _numLifeSec.Value = Math.Max(_numLifeSec.Minimum, Math.Min(_numLifeSec.Maximum, s.SnowmanLifetimeSec));

                _chkGarlandEnabled.Checked = s.GarlandEnabled;
                _cbGarlandEffectMode.SelectedIndex = Math.Max(0, Math.Min(4, s.GarlandEffectMode));
                _cbGarlandColorMode.SelectedIndex = Math.Max(0, Math.Min(4, s.GarlandColorMode));
                _tbGarlandBright.Value = Clamp(_tbGarlandBright, s.GarlandBrightnessPercent);
                _chkGarlandAutoRes.Checked = s.GarlandAutoResolution;
                if (s.GarlandAutoResolution)
                {
                    Rectangle scr = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.Bounds : new Rectangle(0, 0, 1920, 1080);
                    _numGarlandW.Value = Math.Max(_numGarlandW.Minimum, Math.Min(_numGarlandW.Maximum, scr.Width));
                    _numGarlandH.Value = Math.Max(_numGarlandH.Minimum, Math.Min(_numGarlandH.Maximum, scr.Height));
                    _cbGarlandResPreset.SelectedIndex = 0;
                }
                else
                {
                    _numGarlandW.Value = Math.Max(_numGarlandW.Minimum, Math.Min(_numGarlandW.Maximum, s.GarlandTargetWidth));
                    _numGarlandH.Value = Math.Max(_numGarlandH.Minimum, Math.Min(_numGarlandH.Maximum, s.GarlandTargetHeight));
                    SelectMatchingResPreset(s.GarlandTargetWidth, s.GarlandTargetHeight);
                }
                _numGarlandW.Enabled = !s.GarlandAutoResolution;
                _numGarlandH.Enabled = !s.GarlandAutoResolution;

                _chkAutoCheckUpdates.Checked = s.AutoCheckUpdates;
                _chkAutoInstallUpdates.Checked = s.AutoInstallUpdates;
                _txtUpdateSource.Text = s.UpdateSource ?? "";

                _chkCursorThemeEnabled.Checked = s.CursorThemeEnabled;
                _chkCursorReplaceHand.Checked = s.CursorReplaceHand;
                _chkCursorRandom.Checked = s.CursorRandomEnabled;
                int kind = Math.Max(0, Math.Min(SnowSettings.CursorShapeCount, s.CursorKind));
                _cbCursorKind.SelectedIndex = kind;
                _tbCursorSize.Value = Clamp(_tbCursorSize, s.CursorSizePx);
                RefreshCursorThemeDropdown();
                _cbCursorDecor.SelectedIndex = Math.Max(0, Math.Min(4, s.GetActiveCursorDecor()));
                _cbCursorHotspot.SelectedIndex = Math.Max(0, Math.Min(2, s.CursorCustomHotspot));
                string cf = s.CursorCustomFilePath ?? "";
                _lblCursorFileName.Text = string.IsNullOrEmpty(cf) ? "(файл не выбран)" : Path.GetFileName(cf);
                UpdateCursorModePanels();

                _chkTrailEnabled.Checked = s.CursorTrailEnabled;
                _chkTrailRandomStyleColors.Checked = s.CursorTrailRandomEnabled;
                _chkTrailRandomOrder.Checked = s.CursorTrailRandomOrderEnabled;
                if (s.CursorTrailRandomOrderEnabled)
                    RefreshRandomOrderSample();
                _cbTrailStyle.SelectedIndex = Math.Max(0, Math.Min(SnowSettings.TrailStyleCount - 1, s.CursorTrailStyle));
                for (int i = 0; i < _previewTrailKinds.Length; i++)
                    _previewTrailKinds[i] = PickPreviewTrailKind(_working.CursorTrailStyle, _previewTrailSeq[i]);
                RefreshTrailThemeDropdown();
                UpdateTrailModePanels();
                _tbTrailSize.Value = Clamp(_tbTrailSize, s.CursorTrailSizePercent);
                _tbTrailLength.Value = Clamp(_tbTrailLength, s.CursorTrailLengthPercent);
                _tbTrailDensity.Value = Clamp(_tbTrailDensity, s.CursorTrailDensityPercent);

                UpdateSnowToggleBanner();
                UpdateColorSwatches();
                RefreshLabels();
                RefreshFormHandCursors();
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private static int Clamp(ModernSlider tb, int val)
        {
            if (val < tb.Minimum) return tb.Minimum;
            if (val > tb.Maximum) return tb.Maximum;
            return val;
        }

        private void UpdateColorSwatches()
        {
            ApplySwatchStyle(_btnHatColor, Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.SnowmanHatColorArgb))));
            ApplySwatchStyle(_btnScarfColor, Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.SnowmanScarfColorArgb))));
            ApplySwatchStyle(_btnStripeColor, Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.SnowmanScarfStripeColorArgb))));
            ApplySwatchStyle(_btnGarlandColor, Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GarlandCustomColorArgb))));
            ApplySwatchStyle(_btnCursorPrimary, Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GetActiveCursorPrimaryArgb()))));
            ApplySwatchStyle(_btnCursorAccent, Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GetActiveCursorAccentArgb()))));
            if (_cursorThemeSwatches != null && _cursorThemeSwatches.Length >= 2)
            {
                CursorVisualSpec cs = CursorEngine.ResolveVisualSpec(_working);
                _cursorThemeSwatches[0].BackColor = cs.Primary;
                _cursorThemeSwatches[1].BackColor = cs.Accent;
                if (_lblCursorThemeDecor != null)
                    _lblCursorThemeDecor.Text = "Декор:\n" + CursorEngine.GetDecorDisplayName(cs.Decor);
            }

            Color[] pal;
            Color tp, ts;
            TrailSpriteCache.ResolvePalette(_working, out pal, out tp, out ts);
            int[] ord = _working.CursorTrailRandomOrderEnabled ? _previewRandomOrderSample : new[] { 0, 1, 2, 3, 0, 1, 2, 3 };

            if (_btnTrailColors != null)
            {
                for (int i = 0; i < _btnTrailColors.Length; i++)
                {
                    if (_btnTrailColors[i] != null)
                    {
                        Color cc = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GetActiveTrailColorArgb(i))));
                        ApplySwatchStyle(_btnTrailColors[i], cc);
                    }
                }
            }
            if (_trailThemeSwatches != null)
            {
                for (int i = 0; i < _trailThemeSwatches.Length && i < pal.Length; i++)
                {
                    if (_trailThemeSwatches[i] != null)
                        _trailThemeSwatches[i].BackColor = pal[i];
                }
            }
            if (_trailThemeOrderBoxes != null)
            {
                for (int i = 0; i < _trailThemeOrderBoxes.Length && i < ord.Length; i++)
                {
                    if (_trailThemeOrderBoxes[i] != null)
                        _trailThemeOrderBoxes[i].BackColor = pal[ord[i] & 3];
                }
            }
            if (_trailCustomOrderBoxes != null)
            {
                for (int i = 0; i < _trailCustomOrderBoxes.Length && i < ord.Length; i++)
                {
                    if (_trailCustomOrderBoxes[i] != null)
                        _trailCustomOrderBoxes[i].BackColor = pal[ord[i] & 3];
                }
            }
            _previewBox.Invalidate();
            _garlandPreviewBox.Invalidate();
            if (_cursorPreviewBox != null) _cursorPreviewBox.Invalidate();
        }

        private static void ApplySwatchStyle(Button btn, Color c)
        {
            btn.BackColor = c;
            int lum = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
            btn.ForeColor = lum > 145 ? Color.FromArgb(24, 30, 40) : Color.White;
        }

        private void RefreshLabels()
        {
            _lblSizeVal.Text = (_tbSize.Value / 10.0).ToString("0.0") + "x";
            _lblSpeedVal.Text = (_tbSpeed.Value / 10.0).ToString("0.0") + "x";
            _lblWindVal.Text = (_tbWind.Value / 10.0).ToString("0.0") + "x";
            _lblTurbVal.Text = (_tbTurb.Value / 10.0).ToString("0.0") + "x";
            _lblWinPileVal.Text = _tbWinPile.Value + " px";
            _lblTaskPileVal.Text = _tbTaskPile.Value + " px";

            int mem = _tbMemBudget.Value;
            _lblMemVal.Text = mem + " МБ";
            int rotFrames = mem >= 512 ? 60 : (mem >= 256 ? 36 : (mem >= 128 ? 18 : 6));
            int debrisCap = mem >= 512 ? 2048 : (mem >= 256 ? 1024 : (mem >= 128 ? 384 : 128));
            int dirtyCap = mem >= 512 ? 65536 : (mem >= 256 ? 32768 : (mem >= 128 ? 16384 : 4096));
            _lblMemDetails.Text = string.Format(
                "Кристаллов в кэше: {0} ракурсов  •  Пул осколков: {1}  •  Буфер очистки: {2}",
                rotFrames, debrisCap, dirtyCap);

            _lblGarlandBrightVal.Text = _tbGarlandBright.Value + "%";
            Rectangle scr = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.Bounds : new Rectangle(0, 0, 1920, 1080);
            GarlandLayout gl = GarlandRenderer.ComputeLayout(scr.Width, scr.Height, _working);
            string resModeText = _working.GarlandAutoResolution
                ? string.Format("Авто ({0}×{1})", gl.ReferenceWidth, gl.ReferenceHeight)
                : string.Format("{0}×{1}", gl.ReferenceWidth, gl.ReferenceHeight);
            _lblGarlandResInfo.Text = string.Format(
                "Твой экран: {0}×{1}  •  Расчёт под: {2}\nМасштаб гирлянды: {3:0.00}x  •  Лампочек на экране: {4}",
                scr.Width, scr.Height, resModeText, gl.Scale, gl.BulbX.Length);

            if (_lblCursorSizeVal != null)
            {
                _lblCursorSizeVal.Text = _tbCursorSize.Value + " px";
                _lblTrailSizeVal.Text = _tbTrailSize.Value + "%";
                _lblTrailLengthVal.Text = _tbTrailLength.Value + "%";
                _lblTrailDensityVal.Text = _tbTrailDensity.Value + "%";
            }
        }

        private void RefreshTrailThemeDropdown()
        {
            if (_cbTrailTheme == null) return;
            bool prevSuppress = _suppressEvents;
            _suppressEvents = true;
            try
            {
                int style = Math.Max(0, Math.Min(SnowSettings.TrailStyleCount - 1, _working.CursorTrailStyle));
                string[] themes = TrailSpriteCache.GetThemeNamesForStyle(style);
                _cbTrailTheme.Items.Clear();
                for (int i = 0; i < themes.Length; i++)
                    _cbTrailTheme.Items.Add(themes[i]);
                int tIdx = _working.GetActiveTrailTheme();
                if (tIdx < 0 || tIdx >= themes.Length) tIdx = 0;
                _cbTrailTheme.SelectedIndex = tIdx;
                _cbTrailTheme.Invalidate();
            }
            finally
            {
                _suppressEvents = prevSuppress;
            }
        }

        private void UpdateTrailModePanels()
        {
            if (_pnlTrailThemeInfo == null) return;
            bool custom = _working.GetActiveTrailUseCustom();
            _pnlTrailThemeInfo.Visible = !custom;
            _pnlTrailCustomColors.Visible = custom;

            if (_btnTrailCustomToggle != null)
            {
                if (custom)
                {
                    _btnTrailCustomToggle.Text = "Вернуть выбранную тему следа";
                    _btnTrailCustomToggle.BackColor = Color.FromArgb(44, 54, 72);
                    _btnTrailCustomToggle.FlatAppearance.BorderColor = Color.FromArgb(110, 140, 178);
                }
                else
                {
                    _btnTrailCustomToggle.Text = "Сделать по-своему (свои цвета)...";
                    _btnTrailCustomToggle.BackColor = Color.FromArgb(30, 44, 68);
                    _btnTrailCustomToggle.FlatAppearance.BorderColor = Color.FromArgb(72, 132, 204);
                }
            }

            if (_lblTrailThemeTitle != null)
            {
                string tName = (_cbTrailTheme != null && _cbTrailTheme.SelectedIndex >= 0 && _cbTrailTheme.SelectedIndex < _cbTrailTheme.Items.Count)
                    ? _cbTrailTheme.Items[_cbTrailTheme.SelectedIndex]
                    : "По умолчанию";
                _lblTrailThemeTitle.Text = "Цвета темы «" + tName + "»:";
            }
        }

        private void RefreshCursorThemeDropdown()
        {
            if (_cbCursorTheme == null) return;
            bool prevSuppress = _suppressEvents;
            _suppressEvents = true;
            try
            {
                int kind = Math.Max(0, Math.Min(SnowSettings.CursorShapeCount - 1, _working.CursorKind));
                string[] themes = CursorEngine.GetThemeNamesForShape(kind);
                _cbCursorTheme.Items.Clear();
                for (int i = 0; i < themes.Length; i++)
                    _cbCursorTheme.Items.Add(themes[i]);
                int tIdx = _working.GetActiveCursorTheme();
                if (tIdx < 0 || tIdx >= themes.Length) tIdx = 0;
                _cbCursorTheme.SelectedIndex = tIdx;
                _cbCursorTheme.Invalidate();
                if (_cbCursorDecor != null)
                    _cbCursorDecor.SelectedIndex = Math.Max(0, Math.Min(4, _working.GetActiveCursorDecor()));
            }
            finally
            {
                _suppressEvents = prevSuppress;
            }
        }

        private void UpdateCursorModePanels()
        {
            if (_cbCursorKind == null) return;
            int kIdx = _cbCursorKind.SelectedIndex;
            bool isFile = (kIdx == 6);
            bool useCustom = !isFile && _working.GetActiveCursorUseCustom();

            _lblCursorThemeLbl.Visible = !isFile;
            _cbCursorTheme.Visible = !isFile;
            _btnCursorCustomToggle.Visible = !isFile;
            _pnlCursorFile.Visible = isFile;
            _pnlCursorCreator.Visible = !isFile && useCustom;
            _pnlCursorThemeInfo.Visible = !isFile && !useCustom;

            if (_btnCursorCustomToggle != null)
            {
                if (useCustom)
                {
                    _btnCursorCustomToggle.Text = "Вернуть выбранную тему курсора";
                    _btnCursorCustomToggle.BackColor = Color.FromArgb(44, 54, 72);
                    _btnCursorCustomToggle.FlatAppearance.BorderColor = Color.FromArgb(110, 140, 178);
                }
                else
                {
                    _btnCursorCustomToggle.Text = "Сделать по-своему (свои цвета)...";
                    _btnCursorCustomToggle.BackColor = Color.FromArgb(30, 44, 68);
                    _btnCursorCustomToggle.FlatAppearance.BorderColor = Color.FromArgb(72, 132, 204);
                }
            }

            if (_lblCursorThemeTitle != null)
            {
                string tName = (_cbCursorTheme != null && _cbCursorTheme.SelectedIndex >= 0 && _cbCursorTheme.SelectedIndex < _cbCursorTheme.Items.Count)
                    ? _cbCursorTheme.Items[_cbCursorTheme.SelectedIndex]
                    : "По умолчанию";
                _lblCursorThemeTitle.Text = "Тема «" + tName + "»";
            }
        }

        private void ReadCursorPageAndApply(bool immediateSave)
        {
            if (_suppressEvents) return;
            _working.CursorPreset = -1;
            _working.CursorThemeEnabled = _chkCursorThemeEnabled.Checked;
            _working.CursorReplaceHand = _chkCursorReplaceHand.Checked;
            _working.CursorRandomEnabled = _chkCursorRandom.Checked;
            if (_cbCursorKind.SelectedIndex >= 0) _working.CursorKind = _cbCursorKind.SelectedIndex;
            if (_cbCursorTheme.SelectedIndex >= 0) _working.SetActiveCursorTheme(_cbCursorTheme.SelectedIndex);
            _working.CursorSizePx = _tbCursorSize.Value;
            if (_cbCursorDecor.SelectedIndex >= 0) _working.SetActiveCursorDecor(_cbCursorDecor.SelectedIndex);
            if (_cbCursorHotspot.SelectedIndex >= 0) _working.CursorCustomHotspot = _cbCursorHotspot.SelectedIndex;

            _working.CursorTrailEnabled = _chkTrailEnabled.Checked;
            _working.CursorTrailRandomEnabled = _chkTrailRandomStyleColors.Checked;
            _working.CursorTrailRandomOrderEnabled = _chkTrailRandomOrder.Checked;
            if (_cbTrailStyle.SelectedIndex >= 0) _working.CursorTrailStyle = _cbTrailStyle.SelectedIndex;
            if (_cbTrailTheme.SelectedIndex >= 0) _working.SetActiveTrailTheme(_cbTrailTheme.SelectedIndex);
            _working.CursorTrailSizePercent = _tbTrailSize.Value;
            _working.CursorTrailLengthPercent = _tbTrailLength.Value;
            _working.CursorTrailDensityPercent = _tbTrailDensity.Value;

            RefreshLabels();
            RefreshFormHandCursors();
            if (_cursorPreviewBox != null) _cursorPreviewBox.Invalidate();
            ApplyLive(immediateSave);
        }

        private void RefreshRandomOrderSample()
        {
            for (int i = 0; i < _previewRandomOrderSample.Length; i++)
                _previewRandomOrderSample[i] = _uiRng.Next(4);
            int rep = _uiRng.Next(_previewRandomOrderSample.Length - 1);
            _previewRandomOrderSample[rep + 1] = _previewRandomOrderSample[rep];
        }

        private void CollectHandControls(Control root)
        {
            foreach (Control child in root.Controls)
            {
                if (child.Cursor == Cursors.Hand)
                    _handCursorControls.Add(child);
                if (child.HasChildren)
                    CollectHandControls(child);
            }
        }

        private void RefreshFormHandCursors()
        {
            if (IsDisposed) return;
            if (!_working.CursorReplaceHand)
            {
                if (_activeFormHandCursor != null)
                {
                    foreach (Control c in _handCursorControls)
                    {
                        if (!c.IsDisposed) c.Cursor = Cursors.Hand;
                    }
                    DisposeFormHandCursor();
                }
                return;
            }

            CursorVisualSpec spec = CursorEngine.ResolveVisualSpec(_working);
            string handKey = spec.Shape + "|" + spec.Primary.ToArgb().ToString("X8") + "|" + spec.Accent.ToArgb().ToString("X8") + "|" + spec.SizePx;
            if (_activeFormHandCursor != null && _activeFormHandKey == handKey)
                return;

            IntPtr nextHcur = CursorEngine.BuildHandCursorForSettings(_working);
            if (nextHcur == IntPtr.Zero) return;

            Cursor nextCur = new Cursor(nextHcur);
            foreach (Control c in _handCursorControls)
            {
                if (!c.IsDisposed) c.Cursor = nextCur;
            }
            DisposeFormHandCursor();
            _activeFormHandCursor = nextCur;
            _activeFormHandHandle = nextHcur;
            _activeFormHandKey = handKey;
        }

        private void DisposeFormHandCursor()
        {
            if (_activeFormHandCursor != null)
            {
                _activeFormHandCursor.Dispose();
                _activeFormHandCursor = null;
            }
            if (_activeFormHandHandle != IntPtr.Zero)
            {
                NativeMethods.DestroyCursor(_activeFormHandHandle);
                _activeFormHandHandle = IntPtr.Zero;
            }
            _activeFormHandKey = "";
        }

        private void ReadSnowPageAndApply()
        {
            _working.FlakeDensityPercent = (int)_numDensity.Value;
            _working.FlakeSizeMultiplier = _tbSize.Value / 10f;
            _working.FallSpeedMultiplier = _tbSpeed.Value / 10f;
            _working.WindStrength = _tbWind.Value / 10f;
            _working.TurbulenceStrength = _tbTurb.Value / 10f;
            _working.MaxWindowPileHeight = _tbWinPile.Value;
            _working.MaxTaskbarPileHeight = _tbTaskPile.Value;
            _working.SettleOnWindows = _chkSettleWindows.Checked;
            _working.SettleOnTaskbar = _chkSettleTaskbar.Checked;
            _working.MouseSwirl = _chkMouseSwirl.Checked;
            _working.PauseOnFullscreen = _chkFullscreenPause.Checked;
            ApplyLive(immediateSave: false);
        }

        private void OnGarlandPresetChanged()
        {
            if (_suppressEvents) return;
            int idx = _cbGarlandResPreset.SelectedIndex;
            _suppressEvents = true;
            if (idx == 0)
            {
                _chkGarlandAutoRes.Checked = true;
                Rectangle scr = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.Bounds : new Rectangle(0, 0, 1920, 1080);
                _numGarlandW.Value = Math.Max(_numGarlandW.Minimum, Math.Min(_numGarlandW.Maximum, scr.Width));
                _numGarlandH.Value = Math.Max(_numGarlandH.Minimum, Math.Min(_numGarlandH.Maximum, scr.Height));
                _numGarlandW.Enabled = false;
                _numGarlandH.Enabled = false;
            }
            else
            {
                _chkGarlandAutoRes.Checked = false;
                _numGarlandW.Enabled = true;
                _numGarlandH.Enabled = true;
                int pw = (int)_numGarlandW.Value;
                int ph = (int)_numGarlandH.Value;
                switch (idx)
                {
                    case 1: pw = 1280; ph = 720; break;
                    case 2: pw = 1366; ph = 768; break;
                    case 3: pw = 1920; ph = 1080; break;
                    case 4: pw = 2560; ph = 1440; break;
                    case 5: pw = 3840; ph = 2160; break;
                }
                _numGarlandW.Value = pw;
                _numGarlandH.Value = ph;
            }
            _suppressEvents = false;
            ReadGarlandPageAndApply(true);
        }

        private void SelectMatchingResPreset(int w, int h)
        {
            if (w == 1280 && h == 720) _cbGarlandResPreset.SelectedIndex = 1;
            else if (w == 1366 && h == 768) _cbGarlandResPreset.SelectedIndex = 2;
            else if (w == 1920 && h == 1080) _cbGarlandResPreset.SelectedIndex = 3;
            else if (w == 2560 && h == 1440) _cbGarlandResPreset.SelectedIndex = 4;
            else if (w == 3840 && h == 2160) _cbGarlandResPreset.SelectedIndex = 5;
            else _cbGarlandResPreset.SelectedIndex = 6;
        }

        private void ReadGarlandPageAndApply(bool immediateSave)
        {
            if (_suppressEvents) return;
            _working.GarlandEnabled = _chkGarlandEnabled.Checked;
            if (_cbGarlandEffectMode.SelectedIndex >= 0)
                _working.GarlandEffectMode = _cbGarlandEffectMode.SelectedIndex;
            if (_cbGarlandColorMode.SelectedIndex >= 0)
                _working.GarlandColorMode = _cbGarlandColorMode.SelectedIndex;
            _working.GarlandBrightnessPercent = _tbGarlandBright.Value;
            _working.GarlandAutoResolution = _chkGarlandAutoRes.Checked;
            if (!_working.GarlandAutoResolution)
            {
                _working.GarlandTargetWidth = (int)_numGarlandW.Value;
                _working.GarlandTargetHeight = (int)_numGarlandH.Value;
            }
            RefreshLabels();
            _garlandPreviewBox.Invalidate();
            ApplyLive(immediateSave);
        }

        private void ReadPerfPageAndApply(bool immediateSave)
        {
            _working.TargetFps = (int)_numFps.Value;
            _working.UncappedFps = _chkUncappedFps.Checked;
            _working.MemoryBudgetMb = _tbMemBudget.Value;
            _working.MotionTrails = false;
            ApplyLive(immediateSave);
        }

        private void ReadSnowmanPageAndApply(bool immediateSave)
        {
            _working.SnowmanEnabled = _chkSnowman.Checked;
            if (_cbHatMode.SelectedIndex >= 0)
                _working.SnowmanHatMode = (SnowmanHatMode)_cbHatMode.SelectedIndex;
            _working.SnowmanRandomColors = _chkSnowmanRandomColors.Checked;

            int minS = (int)_numMinSec.Value;
            int maxS = (int)_numMaxSec.Value;
            if (maxS < minS)
            {
                _suppressEvents = true;
                maxS = minS;
                _numMaxSec.Value = maxS;
                _suppressEvents = false;
            }
            _working.SnowmanMinIntervalSec = minS;
            _working.SnowmanMaxIntervalSec = maxS;
            _working.SnowmanLifetimeSec = (int)_numLifeSec.Value;
            _previewBox.Invalidate();
            ApplyLive(immediateSave);
        }

        private void ApplyLive(bool immediateSave)
        {
            _working.Clamp();
            if (_onApply != null)
                _onApply(_working.Clone());

            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Interval = immediateSave ? 120 : 350;
            _saveDebounceTimer.Start();
        }

        private void OnUiAnimTick(object sender, EventArgs e)
        {
            _previewAnimTime += 0.04f;
            if (_pageSnowman.Visible)
                _previewBox.Invalidate();
            if (_pageGarland.Visible)
                _garlandPreviewBox.Invalidate();
            if (_pageCursor != null && _pageCursor.Visible && _cursorPreviewBox != null)
            {
                StepCursorPreviewHistory();
                _cursorPreviewBox.Invalidate();
            }

            if (_pagePerf.Visible && _getTelemetry != null)
            {
                TelemetryInfo t = _getTelemetry();
                _lblTelemetry.Text = string.Format(
                    "FPS: {0:0.0}   |   RAM: {1:0.0} МБ\nСнежинок: {2}   |   Ёмкость осколков: {3}",
                    t.ActualFps, t.RamMb, t.FlakeCount, t.DebrisCapacity);
            }
        }

        private void StepCursorPreviewHistory()
        {
            float hx, hy;
            if (_cursorPreviewHover)
            {
                hx = _cursorPreviewMouse.X;
                hy = _cursorPreviewMouse.Y;
            }
            else
            {
                float t = _previewAnimTime * 1.45f;
                hx = 124f + (float)Math.Cos(t) * 76f;
                hy = 57f + (float)Math.Sin(t * 2f) * 30f;
            }

            PointF prev = _previewTrailPts[_previewTrailHead];
            float dx = hx - prev.X;
            float dy = hy - prev.Y;
            _previewStepAccum += (float)Math.Sqrt(dx * dx + dy * dy);
            if (_previewStepAccum >= 14f)
            {
                _previewStepAccum = 0f;
                _previewTrailHead = (_previewTrailHead + 1) % _previewTrailPts.Length;
                _previewTrailPts[_previewTrailHead] = new PointF(hx, hy);
                int seq = _previewSeqCounter++;
                _previewTrailSeq[_previewTrailHead] = seq;
                _previewTrailKinds[_previewTrailHead] = PickPreviewTrailKind(_working.CursorTrailStyle, seq);
            }
        }

        private static int PickPreviewTrailKind(int style, int stepIdx)
        {
            switch (style)
            {
                case 0: return (int)TrailParticleKind.Bulb;
                case 1: return (int)TrailParticleKind.CandyCane;
                case 2: return (int)TrailParticleKind.CookieMan + (stepIdx % 3);
                case 3: return (int)TrailParticleKind.Snowflake;
                case 4: return (int)TrailParticleKind.Sparkle;
                case 5: return (int)TrailParticleKind.Ornament;
                default:
                    int[] mix = { 0, 1, 2, 7, 6, 3, 5, 4 };
                    return mix[stepIdx % mix.Length];
            }
        }

        private void OnCursorPreviewPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = _cursorPreviewBox.Width;
            int h = _cursorPreviewBox.Height;

            // Split dark/light canvas so outline & bright trail palettes are both easy to judge
            using (var darkB = new SolidBrush(Color.FromArgb(18, 24, 34)))
            using (var lightB = new SolidBrush(Color.FromArgb(228, 236, 246)))
            using (var divP = new Pen(Color.FromArgb(70, 96, 130), 1f))
            {
                g.FillRectangle(darkB, 0, 0, w / 2, h);
                g.FillRectangle(lightB, w / 2, 0, w - w / 2, h);
                g.DrawLine(divP, w / 2, 0, w / 2, h);
            }
            using (var fontSmall = new Font("Segoe UI", 7.4f))
            using (var brLightTxt = new SolidBrush(Color.FromArgb(135, 160, 195)))
            using (var brDarkTxt = new SolidBrush(Color.FromArgb(80, 98, 122)))
            {
                g.DrawString("Тёмный фон", fontSmall, brLightTxt, 6, 5);
                g.DrawString("Светлый фон", fontSmall, brDarkTxt, w / 2 + 6, 5);
            }

            if (_working.CursorTrailEnabled)
            {
                TrailSpriteCache.EnsureBuilt(_working);
                Array.Clear(_cursorPreviewBuf, 0, _cursorPreviewBuf.Length);

                // Optional garland wire behind bulbs in preview
                if (_working.CursorTrailStyle == 0)
                {
                    using (var wirePen = new Pen(Color.FromArgb(205, 34, 96, 56), 1.9f))
                    {
                        for (int k = 0; k < _previewTrailPts.Length - 2; k++)
                        {
                            int i0 = (_previewTrailHead - k + _previewTrailPts.Length) % _previewTrailPts.Length;
                            int i1 = (_previewTrailHead - k - 1 + _previewTrailPts.Length) % _previewTrailPts.Length;
                            PointF p0 = _previewTrailPts[i0];
                            PointF p1 = _previewTrailPts[i1];
                            float d2 = (p0.X - p1.X) * (p0.X - p1.X) + (p0.Y - p1.Y) * (p0.Y - p1.Y);
                            if (d2 > 2f && d2 < 95f * 95f)
                                g.DrawLine(wirePen, p0, p1);
                        }
                    }
                }

                int[] order = _working.CursorTrailRandomOrderEnabled ? _previewRandomOrderSample : new[] { 0, 1, 2, 3, 0, 1, 2, 3 };
                for (int k = _previewTrailPts.Length - 1; k >= 0; k--)
                {
                    int idx = (_previewTrailHead - k + _previewTrailPts.Length) % _previewTrailPts.Length;
                    PointF pt = _previewTrailPts[idx];
                    TrailParticleKind kind = (TrailParticleKind)_previewTrailKinds[idx];
                    byte variant = (byte)(order[_previewTrailSeq[idx] % order.Length] & 3);
                    SnowflakeSprite sp = TrailSpriteCache.GetSprite(kind, variant);
                    float fade = k < 12 ? 1.0f : Math.Max(0.14f, 1.0f - (k - 12) / (float)(_previewTrailPts.Length - 12));
                    byte alpha = (byte)Math.Max(28, Math.Min(255, (int)(fade * 255f)));
                    BlitIntoPreviewBuffer(sp, (int)Math.Round(pt.X) - (sp.Size >> 1), (int)Math.Round(pt.Y) - (sp.Size >> 1), alpha, w, h);
                }

                BitmapData bd = _cursorPreviewTrailBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    Marshal.Copy(_cursorPreviewBuf, 0, bd.Scan0, _cursorPreviewBuf.Length);
                }
                finally
                {
                    _cursorPreviewTrailBmp.UnlockBits(bd);
                }
                g.DrawImageUnscaled(_cursorPreviewTrailBmp, 0, 0);
            }

            float headX = _cursorPreviewHover ? _cursorPreviewMouse.X : (124f + (float)Math.Cos(_previewAnimTime * 1.45f) * 76f);
            float headY = _cursorPreviewHover ? _cursorPreviewMouse.Y : (57f + (float)Math.Sin(_previewAnimTime * 2.90f) * 30f);
            int curSz = Math.Max(24, Math.Min(48, _working.CursorSizePx));
            CursorEngine.DrawCursorPreview(g, (int)Math.Round(headX), (int)Math.Round(headY), curSz, _working);

            if (_working.CursorReplaceHand)
            {
                using (var tagBg = new SolidBrush(Color.FromArgb(190, 22, 30, 44)))
                using (var tagRim = new Pen(Color.FromArgb(90, 125, 165), 1f))
                using (var fHand = new Font("Segoe UI", 6.8f))
                using (var fBr = new SolidBrush(Color.FromArgb(185, 212, 240)))
                {
                    g.FillRectangle(tagBg, w - 58, h - 30, 54, 26);
                    g.DrawRectangle(tagRim, w - 58, h - 30, 54, 26);
                    g.DrawString("Рука:", fHand, fBr, w - 55, h - 22);
                    CursorEngine.DrawHandCursorPreview(g, w - 28, h - 29, 24, _working);
                }
            }
        }

        private void BlitIntoPreviewBuffer(SnowflakeSprite sp, int x0, int y0, byte alpha, int w, int h)
        {
            int sz = sp.Size;
            int xs = x0 < 0 ? -x0 : 0;
            int ys = y0 < 0 ? -y0 : 0;
            int xe = x0 + sz > w ? w - x0 : sz;
            int ye = y0 + sz > h ? h - y0 : sz;
            if (xs >= xe || ys >= ye) return;

            uint aMul = (uint)alpha + 1u;
            for (int sy = ys; sy < ye; sy++)
            {
                int rowDst = (y0 + sy) * w + x0;
                int rowSrc = sy * sz;
                for (int sx = xs; sx < xe; sx++)
                {
                    uint spx = sp.Pixels[rowSrc + sx];
                    if (spx == 0u) continue;
                    uint sa = ((spx >> 24) * aMul) >> 8;
                    if (sa == 0u) continue;
                    uint sr = (((spx >> 16) & 0xFFu) * aMul) >> 8;
                    uint sg = (((spx >> 8) & 0xFFu) * aMul) >> 8;
                    uint sb = ((spx & 0xFFu) * aMul) >> 8;

                    int dIdx = rowDst + sx;
                    uint dst = unchecked((uint)_cursorPreviewBuf[dIdx]);
                    if (dst == 0u)
                    {
                        _cursorPreviewBuf[dIdx] = unchecked((int)((sa << 24) | (sr << 16) | (sg << 8) | sb));
                    }
                    else
                    {
                        uint inv = 256u - sa;
                        uint oa = Math.Min(255u, sa + (((dst >> 24) * inv) >> 8));
                        uint or_ = Math.Min(oa, sr + ((((dst >> 16) & 0xFFu) * inv) >> 8));
                        uint og = Math.Min(oa, sg + ((((dst >> 8) & 0xFFu) * inv) >> 8));
                        uint ob = Math.Min(oa, sb + (((dst & 0xFFu) * inv) >> 8));
                        _cursorPreviewBuf[dIdx] = unchecked((int)((oa << 24) | (or_ << 16) | (og << 8) | ob));
                    }
                }
            }
        }

        private void OnGarlandPreviewPaint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (!_working.GarlandEnabled)
            {
                using (var b = new SolidBrush(Color.FromArgb(130, 150, 175)))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    e.Graphics.DrawString("Гирлянда выключена", Font, b, new RectangleF(0, 0, _garlandPreviewBox.Width, _garlandPreviewBox.Height), sf);
                }
                return;
            }

            Color[][] palettes =
            {
                new[] { Color.FromArgb(255, 59, 48), Color.FromArgb(255, 184, 32), Color.FromArgb(40, 212, 88), Color.FromArgb(58, 142, 255) },
                new[] { Color.FromArgb(255, 210, 122), Color.FromArgb(255, 229, 173), Color.FromArgb(255, 192, 88), Color.FromArgb(255, 238, 184) },
                new[] { Color.FromArgb(114, 210, 255), Color.White, Color.FromArgb(86, 164, 255), Color.FromArgb(184, 234, 255) },
                new[] { Color.FromArgb(255, 70, 184), Color.FromArgb(54, 236, 255), Color.FromArgb(158, 255, 60), Color.FromArgb(255, 210, 60) }
            };
            Color custom = Color.FromArgb(unchecked((int)(0xFF000000u | (uint)_working.GarlandCustomColorArgb)));
            int w = _garlandPreviewBox.Width;
            int bulbs = 11;
            float step = w / (float)bulbs;
            float archW = step * 4f;
            float bright = _working.GarlandBrightnessPercent / 100f;

            using (var wirePen = new Pen(Color.FromArgb(220, 32, 46, 40), 2.2f))
            {
                var pts = new PointF[121];
                for (int i = 0; i < pts.Length; i++)
                {
                    float px = i * w / (float)(pts.Length - 1);
                    float u = (px % archW) / archW;
                    float py = 6f + 13f * (float)Math.Sin(u * Math.PI);
                    pts[i] = new PointF(px, py);
                }
                e.Graphics.DrawLines(wirePen, pts);
            }

            for (int i = 0; i < bulbs; i++)
            {
                float bx = (i + 0.5f) * step;
                float u = (bx % archW) / archW;
                float wy = 6f + 13f * (float)Math.Sin(u * Math.PI);
                float level = GarlandRenderer.ComputeBulbBrightness(i, bulbs, _working.GarlandEffectMode, _previewAnimTime);
                Color baseCol = (_working.GarlandColorMode >= 0 && _working.GarlandColorMode < palettes.Length)
                    ? palettes[_working.GarlandColorMode][i & 3]
                    : custom;

                using (var sock = new SolidBrush(Color.FromArgb(40, 54, 48)))
                    e.Graphics.FillRectangle(sock, bx - 2.5f, wy, 5f, 7f);

                float cy = wy + 13f;
                int ha = Math.Max(0, Math.Min(180, (int)(level * bright * 115f)));
                using (var halo = new SolidBrush(Color.FromArgb(ha, baseCol)))
                    e.Graphics.FillEllipse(halo, bx - 16f, cy - 16f, 32f, 32f);

                int ba = Math.Max(70, Math.Min(255, (int)((0.3f + 0.7f * level) * 255f)));
                using (var bulbB = new SolidBrush(Color.FromArgb(ba, baseCol)))
                using (var coreB = new SolidBrush(Color.FromArgb(Math.Min(230, ba), Color.White)))
                {
                    e.Graphics.FillEllipse(bulbB, bx - 5.5f, cy - 6.5f, 11f, 13f);
                    e.Graphics.FillEllipse(coreB, bx - 2.5f, cy - 3.5f, 5f, 5f);
                }
            }
        }

        private void OnPreviewPaint(object sender, PaintEventArgs e)
        {
            SnowmanStyle style = SnowmanController.BuildStyleForPreview(_working);
            // Draw snow ground strip at preview bottom
            using (var ground = new SolidBrush(Color.FromArgb(240, 246, 255)))
            using (var rim = new Pen(Color.FromArgb(162, 190, 220), 1.2f))
            {
                e.Graphics.FillRectangle(ground, 0, 174, _previewBox.Width, 34);
                e.Graphics.DrawLine(rim, 0, 174, _previewBox.Width, 174);
            }
            SnowmanWindow.PaintSnowman(
                e.Graphics,
                _previewBox.Width * 0.5f,
                182f,
                1.45f,
                _previewAnimTime,
                nearMouse: true,
                fadeAlpha: 1.0f,
                style: style);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _uiAnimTimer.Stop();
            _uiAnimTimer.Dispose();
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Dispose();
            if (_cursorPreviewTrailBmp != null)
            {
                _cursorPreviewTrailBmp.Dispose();
                _cursorPreviewTrailBmp = null;
            }
            foreach (Control c in _handCursorControls)
            {
                if (!c.IsDisposed) c.Cursor = Cursors.Hand;
            }
            DisposeFormHandCursor();
            _working.Save();
            base.OnFormClosing(e);
        }
    }
}
