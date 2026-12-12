using System;
using System.Drawing;
using System.Drawing.Drawing2D;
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
        private Button _btnTabUpdates;
        private Panel _pageSnow;
        private Panel _pagePerf;
        private Panel _pageGarland;
        private Panel _pageSnowman;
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
        // Tab 4: Updates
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
            ClientSize = new Size(560, 640);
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
            _btnTabSnow = CreateTabButton("Снег и физика", 12, 118, 0);
            _btnTabPerf = CreateTabButton("FPS и память", 136, 108, 1);
            _btnTabGarland = CreateTabButton("Гирлянда", 250, 92, 2);
            _btnTabSnowman = CreateTabButton("Снеговик", 348, 92, 3);
            _btnTabUpdates = CreateTabButton("Обновления", 446, 102, 4);
            tabBar.Controls.Add(_btnTabSnow);
            tabBar.Controls.Add(_btnTabPerf);
            tabBar.Controls.Add(_btnTabGarland);
            tabBar.Controls.Add(_btnTabSnowman);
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
                Size = new Size(354, 30),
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
            _pageUpdates = new Panel { Bounds = pageBounds, BackColor = BackColor };

            BuildSnowPage(_pageSnow);
            BuildPerfPage(_pagePerf);
            BuildGarlandPage(_pageGarland);
            BuildSnowmanPage(_pageSnowman);
            BuildUpdatesPage(_pageUpdates);

            Controls.Add(_pageSnow);
            Controls.Add(_pagePerf);
            Controls.Add(_pageGarland);
            Controls.Add(_pageSnowman);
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
                Location = new Point(170, 12),
                Size = new Size(166, 32),
                AutoSize = false,
                ForeColor = Color.FromArgb(135, 175, 215),
                Font = new Font("Segoe UI", 8.0f)
            };

            var btnReset = CreateButton("Сбросить", 342, 11, 96);
            btnReset.Click += (s, e) =>
            {
                bool keepEnabled = _working.Enabled;
                _working.ResetDefaults();
                _working.Enabled = keepEnabled;
                LoadValues(_working);
                ApplyLive(immediateSave: true);
            };

            var btnClose = CreateButton("Закрыть", 446, 11, 100);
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
            _pageUpdates.Visible = idx == 4;

            StyleTab(_btnTabSnow, idx == 0);
            StyleTab(_btnTabPerf, idx == 1);
            StyleTab(_btnTabGarland, idx == 2);
            StyleTab(_btnTabSnowman, idx == 3);
            StyleTab(_btnTabUpdates, idx == 4);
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
            SelectTab(4);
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

            _tbMemBudget = AddSliderRow(p, "Бюджет памяти (МБ):", 64, 1024, "64 МБ", "1024 МБ", ref y, out _lblMemVal, () => ReadPerfPageAndApply(immediateSave: false));
            _tbMemBudget.SmallChange = 16;
            _tbMemBudget.LargeChange = 64;

            _lblMemDetails = new Label
            {
                Location = new Point(20, y),
                Size = new Size(465, 38),
                ForeColor = Color.FromArgb(162, 192, 224),
                Font = new Font("Segoe UI", 8.6f)
            };
            p.Controls.Add(_lblMemDetails);
            y += 52;

            AddSectionHeader(p, "Мониторинг в реальном времени", 18, ref y);

            var telBox = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(472, 66),
                BackColor = Color.FromArgb(16, 21, 30)
            };
            _lblTelemetry = new Label
            {
                Location = new Point(14, 12),
                Size = new Size(444, 44),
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
                _tbMemBudget.Value = Clamp(_tbMemBudget, s.MemoryBudgetMb);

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

                UpdateSnowToggleBanner();
                UpdateColorSwatches();
                RefreshLabels();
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
            _previewBox.Invalidate();
            _garlandPreviewBox.Invalidate();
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

            if (_pagePerf.Visible && _getTelemetry != null)
            {
                TelemetryInfo t = _getTelemetry();
                _lblTelemetry.Text = string.Format(
                    "FPS: {0:0.0}   |   RAM: {1:0.0} МБ\nСнежинок: {2}   |   Ёмкость осколков: {3}",
                    t.ActualFps, t.RamMb, t.FlakeCount, t.DebrisCapacity);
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
            _working.Save();
            base.OnFormClosing(e);
        }
    }
}
