using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;

namespace RockBandLauncher;

internal sealed class MainForm : Form
{
    private static readonly (string Label, int Width, int Height, double RenderScale)[] ResolutionPresets =
    [
        ("1280 x 720 (720p)", 1280, 720, 1.0),
        ("1920 x 1080 (1080p)", 1920, 1080, 1.5),
        ("2560 x 1440 (1440p)", 2560, 1440, 2.0),
        ("3840 x 2160 (4K)", 3840, 2160, 3.0),
    ];

    private static readonly (string Label, double Hz)[] RefreshRatePresets =
    [
        ("60 FPS (Default)", 60.0),
        ("120 FPS", 120.0),
        ("144 FPS", 144.0),
        ("165 FPS", 165.0),
        ("240 FPS", 240.0),
    ];

    private static readonly (string Label, double Multiplier)[] BreakneckPresets =
    [
        ("1.0x (Default)", 1.0),
        ("1.25x", 1.25),
        ("1.50x", 1.5),
        ("1.75x", 1.75),
        ("2.0x", 2.0),
    ];

    private enum NavPage
    {
        Home,
        Controls,
        Dlc,
        Cheats,
        Trophies,
        Settings,
    }

    private readonly string _gameDir;
    private readonly string _exePath;
    private readonly string _tomlPath;
    private readonly TomlConfig _config;
    private readonly ControllerBridge _bridge;
    private readonly DlcManager _dlcManager;
    private readonly Image? _heroBg;

    private NavPage _activePage = NavPage.Home;
    private readonly Dictionary<NavPage, Button> _navButtons = [];

    private Panel _contentHost = null!;
    private Panel _homePage = null!;
    private ControlsPage _controlsPage = null!;
    private Panel _dlcPage = null!;
    private Panel _cheatsPage = null!;
    private TrophiesPage _trophiesPage = null!;
    private Panel _settingsPage = null!;

    // DLC controls
    private DarkListView _dlcListView = null!;
    private Label _lblDlcStatus = null!;
    private bool _suppressDlcItemCheck;

    // Home / Game files controls
    private TextBox _txtGameRoot = null!;
    private Label _lblStatus = null!;
    private Label _lblSummary = null!;
    private RoundedButton _btnPlay = null!;
    private RoundedButton _btnHeaderPlay = null!;

    // Settings controls
    private DarkComboBox _cmbRenderer = null!;
    private DarkComboBox _cmbResolution = null!;
    private DarkComboBox _cmbRefreshRate = null!;
    private ToggleSwitch _tglVsync = null!;
    private ToggleSwitch _tglFullscreen = null!;
    private ToggleSwitch _tglSkipIntro = null!;
    private ToggleSwitch _tglAchievements = null!;
    private ToggleSwitch _tglDebugHotkeys = null!;
    private double? _customRefreshRate;

    // Cheats controls
    private ToggleSwitch _tglCheatUnlockSongs = null!;
    private ToggleSwitch _tglCheatUnlockVenues = null!;
    private ToggleSwitch _tglCheatUnlockOutfits = null!;
    private ToggleSwitch _tglCheatNoFail = null!;
    private ToggleSwitch _tglCheatAutoplay = null!;
    private DarkComboBox _cmbCheatBreakneck = null!;
    private ToggleSwitch _tglCheatUnlimitedOverdrive = null!;
    private ToggleSwitch _tglCheatPerformanceMode = null!;

    public MainForm()
    {
        _gameDir = ResolveGameDirectory();
        _exePath = Path.Combine(_gameDir, "rockband1.exe");
        _tomlPath = Path.Combine(_gameDir, "rockband1.toml");
        _config = TomlConfig.Load(_tomlPath);
        _bridge = new ControllerBridge(_gameDir);
        _dlcManager = new DlcManager(_gameDir, _config);
        _heroBg = LoadEmbeddedHeroImage();

        InitializeWindow();
        BuildShell();
        LoadSettingsIntoUi();
        _dlcManager.Load();
        RefreshDlcList();
        UpdateStatus();
        UpdateSummary();
        SwitchPage(NavPage.Home);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.EnableDarkTitleBar(Handle);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_activePage == NavPage.Controls && _controlsPage.IsCapturing)
        {
            if (_controlsPage.HandleCapturedKey(keyData))
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveUiToConfig();
        _bridge.Dispose();
        _heroBg?.Dispose();
        base.OnFormClosing(e);
    }

    private static Image? LoadEmbeddedHeroImage()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("RockBandLauncher.Assets.hero-bg.jpg");
            return stream is null ? null : Image.FromStream(stream);
        }
        catch
        {
            return null;
        }
    }

    private static string ResolveGameDirectory()
    {
        var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (File.Exists(Path.Combine(baseDir, "rockband1.exe"))) return baseDir;

        var nxrDir = Path.Combine(baseDir, "build-nxr");
        if (File.Exists(Path.Combine(nxrDir, "rockband1.exe"))) return nxrDir;

        var buildDir = Path.Combine(baseDir, "build");
        if (File.Exists(Path.Combine(buildDir, "rockband1.exe"))) return buildDir;

        var cwd = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(cwd, "rockband1.exe"))) return cwd;

        var cwdNxr = Path.Combine(cwd, "build-nxr");
        if (File.Exists(Path.Combine(cwdNxr, "rockband1.exe"))) return cwdNxr;

        var cwdBuild = Path.Combine(cwd, "build");
        if (File.Exists(Path.Combine(cwdBuild, "rockband1.exe"))) return cwdBuild;

        return baseDir;
    }

    private void InitializeWindow()
    {
        Text = "Rock Band Recomp";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(920, 590);
        ClientSize = new Size(1040, 660);
        BackColor = Theme.BgWindow;
        ForeColor = Theme.TextPrimary;
        Font = Theme.FontBody;
        DoubleBuffered = true;
    }

    private void BuildShell()
    {
        // Top navigation bar
        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = Theme.BgSidebar,
            Padding = new Padding(20, 0, 20, 0),
        };
        topBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.BorderSubtle, 1);
            e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
        };

        var brandPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 196,
            BackColor = Theme.BgSidebar,
        };
        brandPanel.Paint += (_, e) => DrawBrandLogo(e.Graphics, brandPanel.ClientRectangle);

        var navPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 560,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.BgSidebar,
            Padding = new Padding(12, 0, 0, 0),
        };

        navPanel.Controls.Add(CreateNavTab("Play", NavPage.Home));
        navPanel.Controls.Add(CreateNavTab("Controls", NavPage.Controls));
        navPanel.Controls.Add(CreateNavTab("DLCs", NavPage.Dlc));
        navPanel.Controls.Add(CreateNavTab("Cheats", NavPage.Cheats));
        navPanel.Controls.Add(CreateNavTab("Trophies", NavPage.Trophies));
        navPanel.Controls.Add(CreateNavTab("Settings", NavPage.Settings));

        _btnHeaderPlay = new RoundedButton
        {
            Text = "PLAY",
            Size = new Size(104, 34),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(topBar.Width - 124, 11),
            FillColor = Theme.StatusGreen,
            HoverColor = Theme.StatusGreenHover,
            ForeColor = Color.FromArgb(10, 16, 12),
            ShowBorder = false,
            CornerRadius = 7,
        };
        _btnHeaderPlay.Click += (_, _) => LaunchGame();
        topBar.Resize += (_, _) => _btnHeaderPlay.Location = new Point(topBar.Width - 124, 11);

        topBar.Controls.Add(_btnHeaderPlay);
        topBar.Controls.Add(navPanel);
        topBar.Controls.Add(brandPanel);

        // Content host
        _contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.BgWindow,
        };

        _homePage = BuildHomePage();
        _controlsPage = new ControlsPage(_bridge);
        _controlsPage.SettingsChanged += () =>
        {
            SaveUiToConfig();
            UpdateSummary();
        };
        _dlcPage = BuildDlcPage();
        _cheatsPage = BuildCheatsPage();
        _trophiesPage = new TrophiesPage(_gameDir, _exePath, _config, () => _txtGameRoot.Text.Trim())
        {
            Visible = false,
        };
        _settingsPage = BuildSettingsPage();

        _contentHost.Controls.Add(_homePage);
        _contentHost.Controls.Add(_controlsPage);
        _contentHost.Controls.Add(_dlcPage);
        _contentHost.Controls.Add(_cheatsPage);
        _contentHost.Controls.Add(_trophiesPage);
        _contentHost.Controls.Add(_settingsPage);

        Controls.Add(_contentHost);
        Controls.Add(topBar);
    }

    private Button CreateNavTab(string text, NavPage page)
    {
        var btn = new Button
        {
            Text = text,
            Width = 84,
            Height = 55,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.BgSidebar,
            ForeColor = Theme.TextSecondary,
            Font = Theme.FontBodyBold,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 0),
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = Theme.BgCard;
        btn.FlatAppearance.MouseDownBackColor = Theme.BgCardAlt;
        btn.Paint += (_, e) =>
        {
            if (_activePage == page)
            {
                using var brush = new SolidBrush(Theme.RbCrimson);
                e.Graphics.FillRectangle(brush, 12, btn.Height - 3, btn.Width - 24, 3);
            }
        };
        btn.Click += (_, _) => SwitchPage(page);
        _navButtons[page] = btn;
        return btn;
    }

    private void SwitchPage(NavPage page)
    {
        _activePage = page;
        _homePage.Visible = page == NavPage.Home;
        _controlsPage.Visible = page == NavPage.Controls;
        _dlcPage.Visible = page == NavPage.Dlc;
        _cheatsPage.Visible = page == NavPage.Cheats;
        _trophiesPage.Visible = page == NavPage.Trophies;
        _settingsPage.Visible = page == NavPage.Settings;

        foreach (var kv in _navButtons)
        {
            kv.Value.ForeColor = kv.Key == page ? Theme.TextPrimary : Theme.TextSecondary;
            kv.Value.Invalidate();
        }

        _btnHeaderPlay.Visible = page != NavPage.Home;
        UpdateSummary();
    }

    private Panel BuildHomePage()
    {
        var page = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.BgWindow,
        };
        page.Paint += (_, e) => DrawHomeBackground(e.Graphics, page.ClientRectangle);

        // Clean bottom overlay bar
        var bottomBar = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 148,
            BackColor = Color.Transparent,
            Padding = new Padding(36, 16, 36, 28),
            ColumnCount = 2,
            RowCount = 1,
        };
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftInfo = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
        };

        var lblTitle = new Label
        {
            Text = "ROCK BAND",
            Font = Theme.CreateFont(28f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(0, 6),
        };

        _lblSummary = new Label
        {
            Text = "Keyboard & Mouse · Guitar  ·  Vulkan (NativeXRenderer)",
            Font = Theme.FontBody,
            ForeColor = Theme.TextSecondary,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(2, 58),
        };

        _lblStatus = new Label
        {
            Text = "Ready to play",
            Font = Theme.FontSmallBold,
            ForeColor = Theme.StatusGreen,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(2, 84),
        };

        leftInfo.Controls.Add(lblTitle);
        leftInfo.Controls.Add(_lblSummary);
        leftInfo.Controls.Add(_lblStatus);

        var rightActions = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(16, 0, 0, 4),
        };

        var btnGameFolder = new RoundedButton
        {
            Text = "Game Folder...",
            Size = new Size(128, 46),
            Margin = new Padding(0, 0, 12, 0),
            BackColor = Theme.BgWindow,
            FillColor = Theme.BgInput,
            HoverColor = Theme.BgInputHover,
            BorderColor = Theme.BorderControl,
            CornerRadius = 9,
        };
        btnGameFolder.Click += (_, _) => BrowseGameFolder();

        _btnPlay = new RoundedButton
        {
            Text = "PLAY",
            Size = new Size(196, 46),
            Margin = new Padding(0),
            BackColor = Theme.BgWindow,
            FillColor = Theme.StatusGreen,
            HoverColor = Theme.StatusGreenHover,
            ForeColor = Color.FromArgb(10, 16, 12),
            Font = Theme.FontCardTitle,
            ShowBorder = false,
            CornerRadius = 9,
        };
        _btnPlay.Click += (_, _) => LaunchGame();

        rightActions.Controls.Add(btnGameFolder);
        rightActions.Controls.Add(_btnPlay);

        bottomBar.Controls.Add(leftInfo, 0, 0);
        bottomBar.Controls.Add(rightActions, 1, 0);
        page.Controls.Add(bottomBar);
        return page;
    }

    private void DrawHomeBackground(Graphics g, Rectangle r)
    {
        if (r.Width <= 0 || r.Height <= 0) return;

        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (_heroBg is not null)
        {
            float scale = Math.Max((float)r.Width / _heroBg.Width, (float)r.Height / _heroBg.Height);
            int drawW = (int)Math.Ceiling(_heroBg.Width * scale);
            int drawH = (int)Math.Ceiling(_heroBg.Height * scale);
            int drawX = (r.Width - drawW) / 2;
            int drawY = (r.Height - drawH) / 2;
            g.DrawImage(_heroBg, drawX, drawY, drawW, drawH);
        }
        else
        {
            using var fallback = new SolidBrush(Theme.BgWindow);
            g.FillRectangle(fallback, r);
        }

        // Smooth dark bottom scrim so text & Play button pop cleanly while keeping art visible
        int scrimTop = Math.Max(0, r.Height - 280);
        var scrimRect = new Rectangle(0, scrimTop, r.Width, r.Height - scrimTop);
        using var grad = new LinearGradientBrush(
            scrimRect,
            Color.FromArgb(0, 11, 13, 20),
            Color.FromArgb(238, 11, 13, 20),
            LinearGradientMode.Vertical);
        g.FillRectangle(grad, scrimRect);
    }

    private Panel BuildSettingsPage()
    {
        var page = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.BgWindow,
            Padding = new Padding(28, 20, 28, 24),
            AutoScroll = true,
        };
        Theme.EnableDarkScrollbars(page);

        var lblHeader = new Label
        {
            Text = "Settings",
            Font = Theme.FontDisplay,
            ForeColor = Theme.TextPrimary,
            Dock = DockStyle.Top,
            Height = 44,
        };

        var lblSub = new Label
        {
            Text = "Video, rendering, and runtime options saved to rockband1.toml",
            Font = Theme.FontSmall,
            ForeColor = Theme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 26,
        };

        // Video card
        var videoCard = CreateSectionCard("VIDEO & DISPLAY");
        videoCard.Dock = DockStyle.Top;
        videoCard.Height = 314;
        videoCard.Margin = new Padding(0, 10, 0, 14);

        var videoInner = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 40, 16, 10) };

        _cmbRenderer = new DarkComboBox { Width = 280 };
        _cmbRenderer.Items.AddRange(["Vulkan - NativeXRenderer (Recommended)", "Direct3D 12 - Xenos"]);
        _cmbRenderer.SelectedIndexChanged += (_, _) => UpdateSummary();

        _cmbResolution = new DarkComboBox { Width = 280 };
        foreach (var preset in ResolutionPresets)
            _cmbResolution.Items.Add(preset.Label);
        _cmbResolution.SelectedIndexChanged += (_, _) => UpdateSummary();

        _cmbRefreshRate = new DarkComboBox { Width = 280 };
        foreach (var preset in RefreshRatePresets)
            _cmbRefreshRate.Items.Add(preset.Label);
        _cmbRefreshRate.SelectedIndexChanged += (_, _) => UpdateSummary();

        _tglVsync = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _tglVsync.CheckedChanged += (_, _) => UpdateSummary();

        _tglFullscreen = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _tglFullscreen.CheckedChanged += (_, _) => UpdateSummary();

        AddSettingsCardRow(videoInner, "Graphics Renderer", _cmbRenderer, 40);
        AddSettingsCardRow(videoInner, "Window Resolution", _cmbResolution, 92);
        AddSettingsCardRow(videoInner, "Frame Rate", _cmbRefreshRate, 144);
        AddSettingsCardRow(videoInner, "V-Sync (Display Sync)", _tglVsync, 196);
        AddSettingsCardRow(videoInner, "Fullscreen Mode", _tglFullscreen, 248);
        videoCard.Controls.Add(videoInner);

        // Gameplay & Diagnostics card
        var miscCard = CreateSectionCard("GAMEPLAY & DIAGNOSTICS");
        miscCard.Dock = DockStyle.Top;
        miscCard.Height = 262;

        var miscInner = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 40, 16, 10) };

        _tglSkipIntro = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _tglAchievements = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _tglDebugHotkeys = new ToggleSwitch { OnColor = Theme.RbCrimson };

        var btnRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 38,
            FlowDirection = FlowDirection.LeftToRight,
        };
        var btnOpenToml = new RoundedButton { Text = "Open rockband1.toml", Size = new Size(156, 32), Margin = new Padding(0, 0, 8, 0) };
        btnOpenToml.Click += (_, _) =>
        {
            SaveUiToConfig();
            OpenPath(_tomlPath);
        };
        var btnOpenLog = new RoundedButton { Text = "Open rockband1.log", Size = new Size(148, 32) };
        btnOpenLog.Click += (_, _) => OpenPath(Path.Combine(_gameDir, "rockband1.log"));

        btnRow.Controls.Add(btnOpenToml);
        btnRow.Controls.Add(btnOpenLog);

        AddSettingsCardRow(miscInner, "Skip intro movie on startup", _tglSkipIntro, 40);
        AddSettingsCardRow(miscInner, "Enable achievement popups", _tglAchievements, 92);
        AddSettingsCardRow(miscInner, "Developer hotkeys (F3 / F4 / Console)", _tglDebugHotkeys, 144);
        miscInner.Controls.Add(btnRow);
        miscCard.Controls.Add(miscInner);

        var spacer = new Panel { Dock = DockStyle.Top, Height = 16 };

        // Game Files card
        var filesCard = CreateSectionCard("GAME FILES (EXTRACTED XBOX 360 COPY)");
        filesCard.Dock = DockStyle.Top;
        filesCard.Height = 160;

        var filesInner = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 40, 16, 12) };
        var txtGameRootBox = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = Theme.BgInput,
            Padding = new Padding(10, 6, 10, 6),
        };
        txtGameRootBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, txtGameRootBox.Width - 1, txtGameRootBox.Height - 1);
            using var path = Theme.CreateRoundedRect(rect, 6);
            using var bg = new SolidBrush(Theme.BgInput);
            e.Graphics.FillPath(bg, path);
            using var border = new Pen(Theme.BorderControl, 1f);
            e.Graphics.DrawPath(border, path);
        };

        _txtGameRoot = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.BgInput,
            ForeColor = Theme.TextPrimary,
            BorderStyle = BorderStyle.None,
            Font = Theme.FontBody,
        };
        _txtGameRoot.TextChanged += (_, _) => UpdateStatus();
        txtGameRootBox.Controls.Add(_txtGameRoot);

        var fileBtns = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 38,
            FlowDirection = FlowDirection.LeftToRight,
        };
        var btnBrowseFolder = new RoundedButton { Text = "Browse Folder...", Size = new Size(134, 32), Margin = new Padding(0, 0, 8, 0) };
        btnBrowseFolder.Click += (_, _) => BrowseGameFolder();
        var btnBrowseXex = new RoundedButton { Text = "Choose XEX...", Size = new Size(122, 32) };
        btnBrowseXex.Click += (_, _) => BrowseXexFile();
        fileBtns.Controls.Add(btnBrowseFolder);
        fileBtns.Controls.Add(btnBrowseXex);

        filesInner.Controls.Add(fileBtns);
        filesInner.Controls.Add(txtGameRootBox);
        filesCard.Controls.Add(filesInner);

        var spacer2 = new Panel { Dock = DockStyle.Top, Height = 16 };

        page.Controls.Add(filesCard);
        page.Controls.Add(spacer2);
        page.Controls.Add(miscCard);
        page.Controls.Add(spacer);
        page.Controls.Add(videoCard);
        page.Controls.Add(lblSub);
        page.Controls.Add(lblHeader);
        return page;
    }

    private Panel BuildDlcPage()
    {
        var page = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.BgWindow,
            Padding = new Padding(36, 26, 36, 28),
        };

        var lblHeader = new Label
        {
            Text = "DLC && Song Packs",
            Font = Theme.FontSectionTitle,
            ForeColor = Theme.TextPrimary,
            Dock = DockStyle.Top,
            Height = 34,
        };

        var lblSub = new Label
        {
            Text = "Add Xbox 360 STFS packages (CON / LIVE / PIRS) for Rock Band (45410829). Loaded in place via content_packages.txt without copying.",
            Font = Theme.FontBody,
            ForeColor = Theme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 28,
        };

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 6),
        };

        var btnAddFolder = new RoundedButton
        {
            Text = "Add Folder...",
            Size = new Size(124, 32),
            FillColor = Theme.RbCrimson,
            HoverColor = Theme.RbCrimsonHover,
            ShowBorder = false,
            Margin = new Padding(0, 0, 8, 0),
        };
        btnAddFolder.Click += (_, _) => AddDlcFolder();

        var btnAddFiles = new RoundedButton
        {
            Text = "Add Files...",
            Size = new Size(112, 32),
            Margin = new Padding(0, 0, 8, 0),
        };
        btnAddFiles.Click += (_, _) => AddDlcFiles();

        var btnEnableAll = new RoundedButton
        {
            Text = "Enable All",
            Size = new Size(96, 32),
            Margin = new Padding(0, 0, 8, 0),
        };
        btnEnableAll.Click += (_, _) => SetAllDlcEnabled(true);

        var btnDisableAll = new RoundedButton
        {
            Text = "Disable All",
            Size = new Size(98, 32),
            Margin = new Padding(0, 0, 8, 0),
        };
        btnDisableAll.Click += (_, _) => SetAllDlcEnabled(false);

        var btnRemove = new RoundedButton
        {
            Text = "Remove Selected",
            Size = new Size(134, 32),
            Margin = new Padding(0, 0, 8, 0),
        };
        btnRemove.Click += (_, _) => RemoveSelectedDlc();

        var btnOpenList = new RoundedButton
        {
            Text = "Open List File",
            Size = new Size(116, 32),
        };
        btnOpenList.Click += (_, _) =>
        {
            _dlcManager.Save();
            OpenPath(_dlcManager.GetContentPackagesPath());
        };

        toolbar.Controls.Add(btnAddFolder);
        toolbar.Controls.Add(btnAddFiles);
        toolbar.Controls.Add(btnEnableAll);
        toolbar.Controls.Add(btnDisableAll);
        toolbar.Controls.Add(btnRemove);
        toolbar.Controls.Add(btnOpenList);

        var listCard = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.BgWindow,
            Padding = new Padding(6),
        };
        listCard.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, listCard.Width - 1, listCard.Height - 1);
            using var path = Theme.CreateRoundedRect(rect, 10);
            using var bg = new SolidBrush(Theme.BgCard);
            e.Graphics.FillPath(bg, path);
            using var border = new Pen(Theme.BorderSubtle, 1f);
            e.Graphics.DrawPath(border, path);
        };

        var listInner = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.BgCard,
            Padding = new Padding(6),
        };

        _dlcListView = new DarkListView
        {
            Dock = DockStyle.Fill,
            CheckBoxes = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            ShowItemToolTips = true,
        };
        _dlcListView.Columns.Add("Pack Name", 240);
        _dlcListView.Columns.Add("Format", 80);
        _dlcListView.Columns.Add("Content Type", 150);
        _dlcListView.Columns.Add("Size", 84);
        _dlcListView.Columns.Add("File Path", 420);
        _dlcListView.ClientSizeChanged += (_, _) => FitDlcPathColumn();
        _dlcListView.ColumnWidthChanged += (_, e) =>
        {
            if (e.ColumnIndex < _dlcListView.Columns.Count - 1)
                FitDlcPathColumn();
        };
        _dlcListView.ItemChecked += (_, e) =>
        {
            if (_suppressDlcItemCheck) return;
            if (e.Item.Tag is DlcPackageItem pkg)
            {
                pkg.Enabled = e.Item.Checked;
                _dlcManager.Save();
                UpdateDlcStatusLabels();
            }
        };

        listInner.Controls.Add(_dlcListView);
        listCard.Controls.Add(listInner);

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            Padding = new Padding(0, 8, 0, 0),
        };

        _lblDlcStatus = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Font = Theme.FontBodyBold,
            ForeColor = Theme.TextSecondary,
        };

        footer.Controls.Add(_lblDlcStatus);

        page.Controls.Add(listCard);
        page.Controls.Add(footer);
        page.Controls.Add(toolbar);
        page.Controls.Add(lblSub);
        page.Controls.Add(lblHeader);
        return page;
    }

    private void RefreshDlcList()
    {
        if (_dlcListView is null) return;

        _suppressDlcItemCheck = true;
        _dlcListView.BeginUpdate();
        _dlcListView.Items.Clear();

        foreach (var pkg in _dlcManager.Packages)
        {
            var item = new ListViewItem(pkg.DisplayName)
            {
                Checked = pkg.Enabled,
                Tag = pkg,
                ForeColor = pkg.Exists ? Theme.TextPrimary : Theme.StatusRed,
                ToolTipText = pkg.FilePath,
            };
            item.SubItems.Add(pkg.PackageType);
            item.SubItems.Add(pkg.ContentTypeLabel);
            item.SubItems.Add(pkg.SizeLabel);
            item.SubItems.Add(pkg.FilePath);
            _dlcListView.Items.Add(item);
        }

        _dlcListView.EndUpdate();
        _suppressDlcItemCheck = false;
        FitDlcPathColumn();
        UpdateDlcStatusLabels();
    }

    private void FitDlcPathColumn()
    {
        var pathColumn = _dlcListView.Columns[^1];
        int otherColumnsWidth = _dlcListView.Columns.Cast<ColumnHeader>().Sum(column => column.Width) - pathColumn.Width;
        int width = Math.Max(160, _dlcListView.ClientSize.Width - otherColumnsWidth);
        if (pathColumn.Width != width)
            pathColumn.Width = width;
    }

    private void UpdateDlcStatusLabels()
    {
        if (_lblDlcStatus is null) return;

        int total = _dlcManager.Packages.Count;
        int enabled = _dlcManager.Packages.Count(p => p.Enabled);
        double totalMb = _dlcManager.Packages.Where(p => p.Enabled && p.Exists).Sum(p => p.SizeBytes) / (1024.0 * 1024.0);
        string sizeText = totalMb >= 1024.0 ? $"{totalMb / 1024.0:F2} GB" : $"{totalMb:F1} MB";
        _lblDlcStatus.Text = $"{enabled} of {total} pack(s) enabled ({sizeText})  ·  {_dlcManager.GetContentPackagesPath()}";
    }

    private void AddDlcFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select a folder containing Rock Band Xbox 360 DLC packages (scanned recursively)",
            UseDescriptionForTitle = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var (added, skippedExisting, skippedOther) = _dlcManager.AddFolder(dialog.SelectedPath);
        RefreshDlcList();
        MessageBox.Show(
            this,
            $"Added {added} Rock Band DLC package(s).\nSkipped {skippedExisting} already listed, {skippedOther} non-RB1/non-STFS file(s).",
            "DLC Scan Complete",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void AddDlcFiles()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select Rock Band DLC Package(s)",
            Filter = "All files (*.*)|*.*|CON/LIVE packages (*.con;*.live)|*.con;*.live",
            Multiselect = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var (added, skippedExisting, skippedOther) = _dlcManager.AddFiles(dialog.FileNames);
        RefreshDlcList();
        if (added == 0 && skippedOther > 0)
        {
            MessageBox.Show(
                this,
                "None of the selected files were valid Rock Band (Title ID 45410829) STFS packages.",
                "No DLC Added",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        else if (added > 0 || skippedExisting > 0)
        {
            MessageBox.Show(
                this,
                $"Added {added} package(s). Skipped {skippedExisting} already listed, {skippedOther} incompatible.",
                "DLCs Added",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }

    private void SetAllDlcEnabled(bool enabled)
    {
        foreach (var pkg in _dlcManager.Packages)
            pkg.Enabled = enabled;
        _dlcManager.Save();
        RefreshDlcList();
    }

    private void RemoveSelectedDlc()
    {
        if (_dlcListView.SelectedItems.Count == 0)
            return;

        var toRemove = _dlcListView.SelectedItems
            .Cast<ListViewItem>()
            .Select(i => i.Tag as DlcPackageItem)
            .Where(p => p is not null)
            .ToHashSet();

        _dlcManager.Packages.RemoveAll(p => toRemove.Contains(p));
        _dlcManager.Save();
        RefreshDlcList();
    }

    private Panel BuildCheatsPage()
    {
        var page = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Theme.BgWindow,
            Padding = new Padding(36, 26, 36, 28),
        };
        Theme.EnableDarkScrollbars(page);

        var lblHeader = new Label
        {
            Text = "Cheats && Modifiers",
            Font = Theme.FontSectionTitle,
            ForeColor = Theme.TextPrimary,
            Dock = DockStyle.Top,
            Height = 34,
        };

        var lblSub = new Label
        {
            Text = "Recomp-level cheats saved to rockband1.toml (saving remains enabled).",
            Font = Theme.FontBody,
            ForeColor = Theme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 32,
        };

        // Progression Unlocks card
        var unlocksCard = CreateSectionCard("PROGRESSION UNLOCKS");
        unlocksCard.Dock = DockStyle.Top;
        unlocksCard.Height = 238;

        _tglCheatUnlockSongs = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _tglCheatUnlockVenues = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _tglCheatUnlockOutfits = new ToggleSwitch { OnColor = Theme.RbCrimson };

        AddCheatCardRow(unlocksCard, "Unlock all songs (Quickplay)",
            "Makes every song playable in Quickplay without disabling game saves.",
            _tglCheatUnlockSongs, 42);
        AddCheatCardRow(unlocksCard, "Unlock all venues (Tour)",
            "Unlocks all venue types across Solo Tour and Band World Tour.",
            _tglCheatUnlockVenues, 104);
        AddCheatCardRow(unlocksCard, "Unlock all outfits (Rock Shop)",
            "Unlocks all clothing and accessories in the Rock Shop and Closet.",
            _tglCheatUnlockOutfits, 166);

        var spacer = new Panel { Dock = DockStyle.Top, Height = 16 };

        // Gameplay Modifiers card
        var gameplayCard = CreateSectionCard("GAMEPLAY MODIFIERS");
        gameplayCard.Dock = DockStyle.Top;
        gameplayCard.Height = 362;

        _tglCheatNoFail = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _tglCheatAutoplay = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _cmbCheatBreakneck = new DarkComboBox { Width = 150 };
        foreach (var preset in BreakneckPresets)
            _cmbCheatBreakneck.Items.Add(preset.Label);
        _tglCheatUnlimitedOverdrive = new ToggleSwitch { OnColor = Theme.RbCrimson };
        _tglCheatPerformanceMode = new ToggleSwitch { OnColor = Theme.RbCrimson };

        AddCheatCardRow(gameplayCard, "No Fail mode",
            "Prevents failing a song even when the crowd meter drops to zero.",
            _tglCheatNoFail, 42);
        AddCheatCardRow(gameplayCard, "Autoplay (Bot)",
            "Automatically hits all notes on guitar, bass, drums, and vocals.",
            _tglCheatAutoplay, 104);
        AddCheatCardRow(gameplayCard, "Breakneck speed",
            "Multiplies note highway scroll speed (1.0x to 2.0x) for faster reading.",
            _cmbCheatBreakneck, 166);
        AddCheatCardRow(gameplayCard, "Unlimited Overdrive",
            "Keeps Band Energy / Overdrive full at 100% at all times.",
            _tglCheatUnlimitedOverdrive, 228);
        AddCheatCardRow(gameplayCard, "Performance mode (Hide track & HUD)",
            "Hides the note track and HUD during songs to show only the band.",
            _tglCheatPerformanceMode, 290);

        page.Controls.Add(gameplayCard);
        page.Controls.Add(spacer);
        page.Controls.Add(unlocksCard);
        page.Controls.Add(lblSub);
        page.Controls.Add(lblHeader);
        return page;
    }

    private static Panel CreateSectionCard(string title)
    {
        var card = new Panel
        {
            BackColor = Theme.BgCard,
        };
        card.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
            using var path = Theme.CreateRoundedRect(rect, 10);
            using var bg = new SolidBrush(Theme.BgCard);
            g.FillPath(bg, path);
            using var border = new Pen(Theme.BorderSubtle, 1);
            g.DrawPath(border, path);

            TextRenderer.DrawText(g, title, Theme.FontSmallBold,
                new Point(16, 12), Theme.TextSecondary);
        };
        return card;
    }

    private static void AddSettingsCardRow(Panel host, string label, Control control, int y)
    {
        var lbl = new Label
        {
            Text = label,
            Font = Theme.FontBody,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(16, y + 6),
        };
        control.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        control.Location = new Point(host.Width - control.Width - 18, y);
        host.Resize += (_, _) => control.Location = new Point(host.Width - control.Width - 18, y);

        host.Controls.Add(lbl);
        host.Controls.Add(control);
    }

    private static void AddCheatCardRow(Panel host, string title, string description, Control control, int y)
    {
        var lblTitle = new Label
        {
            Text = title,
            Font = Theme.FontBodyBold,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(16, y),
        };
        var lblDesc = new Label
        {
            Text = description,
            Font = Theme.FontSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(16, y + 21),
        };
        control.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        control.Location = new Point(host.Width - control.Width - 18, y + 6);
        host.Resize += (_, _) => control.Location = new Point(host.Width - control.Width - 18, y + 6);

        host.Controls.Add(lblTitle);
        host.Controls.Add(lblDesc);
        host.Controls.Add(control);
    }

    private static void DrawBrandLogo(Graphics g, Rectangle r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        TextRenderer.DrawText(g, "ROCK BAND", Theme.FontCardTitle, new Point(0, 11), Theme.TextPrimary);
        TextRenderer.DrawText(g, "RECOMP LAUNCHER", Theme.FontSmall, new Point(1, 30), Theme.RbGold);
    }

    private static void DrawHeroBanner(Graphics g, Rectangle r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new Rectangle(0, 0, r.Width - 1, r.Height - 1);
        using var path = Theme.CreateRoundedRect(rect, 12);

        using (var grad = new LinearGradientBrush(rect,
            Color.FromArgb(42, 16, 28),
            Color.FromArgb(16, 20, 34),
            LinearGradientMode.Horizontal))
        {
            g.FillPath(grad, path);
        }

        // Subtle crimson stage accent stripe on left
        using (var stripe = new SolidBrush(Theme.RbCrimson))
        {
            g.FillRectangle(stripe, 0, 22, 5, r.Height - 44);
        }

        using (var border = new Pen(Theme.BorderControl, 1))
            g.DrawPath(border, path);

        // 5 Rock Band fret dots motif on top-right
        Color[] frets = [Theme.FretGreen, Theme.FretRed, Theme.FretYellow, Theme.FretBlue, Theme.FretOrange];
        int dotStartX = r.Width - 150;
        for (int i = 0; i < frets.Length; i++)
        {
            using var dotBrush = new SolidBrush(frets[i]);
            g.FillEllipse(dotBrush, dotStartX + i * 24, 26, 12, 12);
        }

        TextRenderer.DrawText(g, "ROCK BAND", Theme.CreateFont(30f, FontStyle.Bold),
            new Point(28, 30), Color.White);

        TextRenderer.DrawText(g, "WINDOWS x64 STATIC RECOMPILATION  ·  TITLE ID 45410829",
            Theme.FontSmallBold, new Point(31, 86), Theme.RbGold);

        TextRenderer.DrawText(g, "Plug in a guitar, drum kit, or configure keyboard & mouse controls in the Controls tab.",
            Theme.FontBody, new Point(31, 118), Theme.TextSecondary);
    }

    private void LoadSettingsIntoUi()
    {
        _txtGameRoot.Text = _config.GetString("game_data_root", "");
        _cmbRenderer.SelectedIndex = _config.GetBool("native_x_renderer", true) ? 0 : 1;

        int width = _config.GetInt("window_width", 1280);
        int height = _config.GetInt("window_height", 720);
        int presetIdx = Array.FindIndex(ResolutionPresets, p => p.Width == width && p.Height == height);
        if (presetIdx >= 0)
        {
            _cmbResolution.SelectedIndex = presetIdx;
        }
        else
        {
            _cmbResolution.Items.Add($"{width} x {height} (Custom)");
            _cmbResolution.SelectedIndex = _cmbResolution.Items.Count - 1;
        }

        double refreshRate = _config.GetDouble("video_mode_refresh_rate", 60.0);
        int rateIdx = Array.FindIndex(RefreshRatePresets, p => Math.Abs(p.Hz - refreshRate) < 0.5);
        if (rateIdx >= 0)
        {
            _customRefreshRate = null;
            _cmbRefreshRate.SelectedIndex = rateIdx;
        }
        else
        {
            _customRefreshRate = Math.Clamp(refreshRate, 24.0, 1000.0);
            _cmbRefreshRate.Items.Add($"{_customRefreshRate.Value:0.#} FPS (Custom)");
            _cmbRefreshRate.SelectedIndex = _cmbRefreshRate.Items.Count - 1;
        }

        string presentMode = _config.GetString("native_x_renderer_present_mode", "").Trim().ToLowerInvariant();
        bool guestVsync = _config.GetBool("vsync", true);
        _tglVsync.Checked = guestVsync && presentMode != "immediate";

        _tglFullscreen.Checked = _config.GetBool("fullscreen", false);
        _tglSkipIntro.Checked = _config.GetBool("skip_intro", false);
        _tglAchievements.Checked = _config.GetBool("achievement_popups", false);
        _tglDebugHotkeys.Checked = _config.GetBool("debug_hotkeys", true);

        _tglCheatUnlockSongs.Checked = _config.GetBool("cheat_unlock_all_songs", false);
        _tglCheatUnlockVenues.Checked = _config.GetBool("cheat_unlock_all_venues", false);
        _tglCheatUnlockOutfits.Checked = _config.GetBool("cheat_unlock_all_outfits", false);
        _tglCheatNoFail.Checked = _config.GetBool("cheat_no_fail", false);
        _tglCheatAutoplay.Checked = _config.GetBool("cheat_autoplay", false);
        double breakneck = _config.GetDouble("cheat_breakneck_speed", 1.0);
        int breakneckIdx = Array.FindIndex(BreakneckPresets, p => Math.Abs(p.Multiplier - breakneck) < 0.01);
        _cmbCheatBreakneck.SelectedIndex = breakneckIdx >= 0 ? breakneckIdx : 0;
        _tglCheatUnlimitedOverdrive.Checked = _config.GetBool("cheat_unlimited_overdrive", false);
        _tglCheatPerformanceMode.Checked = _config.GetBool("cheat_performance_mode", false);

        _controlsPage.LoadFromConfig(_config);
    }

    private void SaveUiToConfig()
    {
        var gameRoot = _txtGameRoot.Text.Trim();
        if (!string.IsNullOrEmpty(gameRoot))
            _config.SetString("game_data_root", gameRoot);

        _config.SetString("gpu_plugin", "xenos");
        _config.SetBool("native_x_renderer", _cmbRenderer.SelectedIndex == 0);

        if (_cmbResolution.SelectedIndex >= 0 && _cmbResolution.SelectedIndex < ResolutionPresets.Length)
        {
            var preset = ResolutionPresets[_cmbResolution.SelectedIndex];
            _config.SetInt("window_width", preset.Width);
            _config.SetInt("window_height", preset.Height);
            _config.SetDouble("native_x_renderer_resolution_scale", preset.RenderScale);
        }

        double refreshRate = 60.0;
        if (_cmbRefreshRate.SelectedIndex >= 0 && _cmbRefreshRate.SelectedIndex < RefreshRatePresets.Length)
        {
            refreshRate = RefreshRatePresets[_cmbRefreshRate.SelectedIndex].Hz;
        }
        else if (_customRefreshRate.HasValue)
        {
            refreshRate = _customRefreshRate.Value;
        }
        _config.SetDouble("video_mode_refresh_rate", refreshRate);
        _config.SetBool("vsync", true);
        _config.SetBool("vblank_follows_display", _tglVsync.Checked);
        _config.SetInt("vblank_timer_spin_us", refreshRate > 60.0 || !_tglVsync.Checked ? 700 : 0);
        _config.SetBool("native_x_renderer_record_thread", refreshRate > 60.0);
        _config.SetString("native_x_renderer_present_mode", _tglVsync.Checked ? "vsync" : "immediate");
        _config.SetString("native_x_renderer_window_present_mode", _tglVsync.Checked ? "mailbox" : "immediate");

        _config.SetBool("fullscreen", _tglFullscreen.Checked);
        _config.SetBool("skip_intro", _tglSkipIntro.Checked);
        _config.SetBool("achievement_popups", _tglAchievements.Checked);
        _config.SetBool("debug_hotkeys", _tglDebugHotkeys.Checked);

        _config.SetBool("cheat_unlock_all_songs", _tglCheatUnlockSongs.Checked);
        _config.SetBool("cheat_unlock_all_venues", _tglCheatUnlockVenues.Checked);
        _config.SetBool("cheat_unlock_all_outfits", _tglCheatUnlockOutfits.Checked);
        _config.SetBool("cheat_no_fail", _tglCheatNoFail.Checked);
        _config.SetBool("cheat_autoplay", _tglCheatAutoplay.Checked);
        int breakneckIdx = _cmbCheatBreakneck.SelectedIndex;
        double breakneckMult = breakneckIdx >= 0 && breakneckIdx < BreakneckPresets.Length
            ? BreakneckPresets[breakneckIdx].Multiplier
            : 1.0;
        _config.SetDouble("cheat_breakneck_speed", breakneckMult);
        _config.SetBool("cheat_unlimited_overdrive", _tglCheatUnlimitedOverdrive.Checked);
        _config.SetBool("cheat_performance_mode", _tglCheatPerformanceMode.Checked);

        _controlsPage.SaveToConfig(_config);
        _config.Save(_tomlPath);
        _dlcManager.Save();
    }

    private void UpdateSummary()
    {
        if (_lblSummary is null) return;

        string input = _controlsPage.GetActiveSummary();
        string renderer = _cmbRenderer.SelectedIndex == 0 ? "Vulkan" : "D3D12";
        string res = _cmbResolution.SelectedItem?.ToString() ?? "1280 x 720";
        string fps = _cmbRefreshRate.SelectedIndex >= 0 && _cmbRefreshRate.SelectedIndex < RefreshRatePresets.Length
            ? $"{RefreshRatePresets[_cmbRefreshRate.SelectedIndex].Hz:0} FPS"
            : _customRefreshRate.HasValue ? $"{_customRefreshRate.Value:0.#} FPS" : "60 FPS";
        string mode = _tglFullscreen.Checked ? "Fullscreen" : "Windowed";
        _lblSummary.Text = $"{input}  ·  {renderer} · {res} · {fps} · {mode}";
    }

    private void BrowseGameFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select your extracted Rock Band (USA) folder containing default.xex and gen/",
            UseDescriptionForTitle = true,
            InitialDirectory = Directory.Exists(_txtGameRoot.Text) ? _txtGameRoot.Text : _gameDir,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
            _txtGameRoot.Text = dialog.SelectedPath.Replace('\\', '/');
    }

    private void BrowseXexFile()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select Rock Band default.xex",
            Filter = "Xbox 360 Executable (default.xex;*.xex)|default.xex;*.xex|All files (*.*)|*.*",
            InitialDirectory = Directory.Exists(_txtGameRoot.Text) ? _txtGameRoot.Text : _gameDir,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            var parent = Path.GetDirectoryName(dialog.FileName);
            if (!string.IsNullOrEmpty(parent))
                _txtGameRoot.Text = parent.Replace('\\', '/');
        }
    }

    private void UpdateStatus()
    {
        bool hasExe = File.Exists(_exePath);
        string root = _txtGameRoot.Text.Trim();
        bool hasRoot = !string.IsNullOrEmpty(root) && Directory.Exists(root);
        bool hasXex = hasRoot && File.Exists(Path.Combine(root, "default.xex"));
        bool hasGen = hasRoot && Directory.Exists(Path.Combine(root, "gen"));

        if (!hasExe)
        {
            _lblStatus.Text = $"rockband1.exe not found in {_gameDir}. Build the game first.";
            _lblStatus.ForeColor = Theme.StatusRed;
            SetPlayEnabled(false);
            return;
        }

        if (!hasRoot)
        {
            _lblStatus.Text = "Select your extracted Rock Band folder (containing default.xex and gen/).";
            _lblStatus.ForeColor = Theme.StatusAmber;
            SetPlayEnabled(false);
            return;
        }

        if (!hasXex || !hasGen)
        {
            _lblStatus.Text = "Warning: selected folder is missing default.xex or gen/ directory.";
            _lblStatus.ForeColor = Theme.StatusAmber;
            SetPlayEnabled(true);
            return;
        }

        _lblStatus.Text = "Ready to play — default.xex and gen/ verified.";
        _lblStatus.ForeColor = Theme.StatusGreen;
        SetPlayEnabled(true);
    }

    private void SetPlayEnabled(bool enabled)
    {
        _btnPlay.Enabled = enabled;
        _btnHeaderPlay.Enabled = enabled;
    }

    private static void OpenPath(string path)
    {
        try
        {
            if (Directory.Exists(path) || File.Exists(path))
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch
        {
            // Ignore shell launch failures
        }
    }

    private async void LaunchGame()
    {
        if (!File.Exists(_exePath))
        {
            MessageBox.Show(this, $"rockband1.exe was not found at:\n{_exePath}", "Executable Not Found",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        try
        {
            SaveUiToConfig();

            var gameRoot = _txtGameRoot.Text.Trim().Replace('\\', '/');
            var args = string.IsNullOrEmpty(gameRoot) ? "" : $"--game_data_root=\"{gameRoot}\"";

            SetPlayEnabled(false);
            _btnPlay.Text = "RUNNING...";
            _btnHeaderPlay.Text = "RUNNING";

            var process = Process.Start(new ProcessStartInfo
            {
                FileName = _exePath,
                Arguments = args,
                WorkingDirectory = _gameDir,
                UseShellExecute = false,
            });

            if (process is not null)
                await process.WaitForExitAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to launch Rock Band:\n{ex.Message}", "Launch Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnPlay.Text = "PLAY";
            _btnHeaderPlay.Text = "PLAY";
            UpdateStatus();
        }
    }
}

internal sealed class DoubleBufferedPanel : Panel
{
    public DoubleBufferedPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
}
