using System.Diagnostics;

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

    private readonly string _gameDir;
    private readonly string _exePath;
    private readonly string _tomlPath;
    private TomlConfig _config;

    private TextBox _txtGameRoot = null!;
    private ComboBox _cmbRenderer = null!;
    private ComboBox _cmbInstrument = null!;
    private Label _lblInstrumentHint = null!;
    private ComboBox _cmbResolution = null!;
    private CheckBox _chkFullscreen = null!;
    private CheckBox _chkAchievements = null!;
    private Label _lblStatus = null!;
    private Button _btnPlay = null!;

    public MainForm()
    {
        _gameDir = ResolveGameDirectory();
        _exePath = Path.Combine(_gameDir, "rockband1.exe");
        _tomlPath = Path.Combine(_gameDir, "rockband1.toml");
        _config = TomlConfig.Load(_tomlPath);

        InitializeUi();
        LoadSettingsIntoUi();
        UpdateStatus();
    }

    private static string ResolveGameDirectory()
    {
        var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (File.Exists(Path.Combine(baseDir, "rockband1.exe")))
            return baseDir;

        var nxrDir = Path.Combine(baseDir, "build-nxr");
        if (File.Exists(Path.Combine(nxrDir, "rockband1.exe")))
            return nxrDir;

        var buildDir = Path.Combine(baseDir, "build");
        if (File.Exists(Path.Combine(buildDir, "rockband1.exe")))
            return buildDir;

        var cwd = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(cwd, "rockband1.exe")))
            return cwd;

        var cwdNxr = Path.Combine(cwd, "build-nxr");
        if (File.Exists(Path.Combine(cwdNxr, "rockband1.exe")))
            return cwdNxr;

        var cwdBuild = Path.Combine(cwd, "build");
        if (File.Exists(Path.Combine(cwdBuild, "rockband1.exe")))
            return cwdBuild;

        return baseDir;
    }

    private void InitializeUi()
    {
        Text = "Rock Band Recomp Launcher";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(560, 480);
        BackColor = Color.FromArgb(22, 24, 29);
        ForeColor = Color.FromArgb(240, 242, 246);
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            ColumnCount = 1,
            RowCount = 5,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Header
        var headerPanel = new Panel { Height = 58, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 12) };
        var lblTitle = new Label
        {
            Text = "ROCK BAND",
            Font = new Font("Segoe UI", 20f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(0, 0),
        };
        var lblSubtitle = new Label
        {
            Text = "Windows x64 Static Recompilation",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(156, 163, 175),
            AutoSize = true,
            Location = new Point(2, 36),
        };
        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);
        root.Controls.Add(headerPanel, 0, 0);

        // Game Files Card
        var filesGroup = CreateCard("Game Files (Extracted Xbox 360 Copy)");
        var filesLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
            AutoSize = true,
        };
        filesLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        filesLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        filesLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _txtGameRoot = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(15, 17, 21),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 4, 8, 4),
        };
        _txtGameRoot.TextChanged += (_, _) => UpdateStatus();

        var btnBrowseFolder = CreateSecondaryButton("Browse Folder...");
        btnBrowseFolder.Click += (_, _) => BrowseGameFolder();

        var btnBrowseXex = CreateSecondaryButton("Choose XEX...");
        btnBrowseXex.Click += (_, _) => BrowseXexFile();

        filesLayout.Controls.Add(_txtGameRoot, 0, 0);
        filesLayout.Controls.Add(btnBrowseFolder, 1, 0);
        filesLayout.Controls.Add(btnBrowseXex, 2, 0);

        _lblStatus = new Label
        {
            AutoSize = true,
            ForeColor = Color.FromArgb(156, 163, 175),
            Margin = new Padding(0, 6, 0, 0),
        };
        filesLayout.SetColumnSpan(_lblStatus, 3);
        filesLayout.Controls.Add(_lblStatus, 0, 1);

        filesGroup.Controls.Add(filesLayout);
        root.Controls.Add(filesGroup, 0, 1);

        // Settings Card
        var settingsGroup = CreateCard("Quick Settings");
        var settingsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 6,
            AutoSize = true,
        };
        settingsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        settingsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        settingsLayout.Controls.Add(CreateFieldLabel("Renderer"), 0, 0);
        _cmbRenderer = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(15, 17, 21),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 3, 0, 6),
        };
        _cmbRenderer.Items.AddRange(["Vulkan - NativeXRenderer (Recommended)", "Direct3D 12 - Xenos"]);
        settingsLayout.Controls.Add(_cmbRenderer, 1, 0);

        settingsLayout.Controls.Add(CreateFieldLabel("Instrument"), 0, 1);
        _cmbInstrument = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(15, 17, 21),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 3, 0, 2),
        };
        _cmbInstrument.Items.AddRange(["Guitar", "Drums", "Controller (Guitar Hero)"]);
        _cmbInstrument.SelectedIndexChanged += (_, _) => UpdateInstrumentHint();
        settingsLayout.Controls.Add(_cmbInstrument, 1, 1);

        _lblInstrumentHint = new Label
        {
            AutoSize = true,
            ForeColor = Color.FromArgb(156, 163, 175),
            Font = new Font("Segoe UI", 8.25f, FontStyle.Regular),
            Margin = new Padding(0, 0, 0, 6),
        };
        settingsLayout.Controls.Add(_lblInstrumentHint, 1, 2);

        settingsLayout.Controls.Add(CreateFieldLabel("Resolution"), 0, 3);
        _cmbResolution = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(15, 17, 21),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 3, 0, 6),
        };
        foreach (var preset in ResolutionPresets)
            _cmbResolution.Items.Add(preset.Label);
        settingsLayout.Controls.Add(_cmbResolution, 1, 3);

        _chkFullscreen = new CheckBox
        {
            Text = "Fullscreen",
            AutoSize = true,
            ForeColor = Color.FromArgb(229, 231, 235),
            Margin = new Padding(0, 4, 0, 4),
        };
        settingsLayout.SetColumnSpan(_chkFullscreen, 2);
        settingsLayout.Controls.Add(_chkFullscreen, 0, 4);

        _chkAchievements = new CheckBox
        {
            Text = "Enable achievement popups",
            AutoSize = true,
            ForeColor = Color.FromArgb(229, 231, 235),
            Margin = new Padding(0, 2, 0, 2),
        };
        settingsLayout.SetColumnSpan(_chkAchievements, 2);
        settingsLayout.Controls.Add(_chkAchievements, 0, 5);

        settingsGroup.Controls.Add(settingsLayout);
        root.Controls.Add(settingsGroup, 0, 2);

        // Spacer
        root.Controls.Add(new Panel { Dock = DockStyle.Fill }, 0, 3);

        // Footer Buttons
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            Margin = new Padding(0, 10, 0, 0),
        };

        _btnPlay = new Button
        {
            Text = "PLAY",
            Dock = DockStyle.Fill,
            Height = 42,
            BackColor = Color.FromArgb(34, 197, 94),
            ForeColor = Color.FromArgb(10, 15, 12),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            Cursor = Cursors.Hand,
        };
        _btnPlay.FlatAppearance.BorderSize = 0;
        _btnPlay.Click += (_, _) => LaunchGame();

        footer.Controls.Add(_btnPlay);
        root.Controls.Add(footer, 0, 4);

        Controls.Add(root);
    }

    private static GroupBox CreateCard(string title)
    {
        return new GroupBox
        {
            Text = title,
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(12, 10, 12, 12),
            Margin = new Padding(0, 0, 0, 12),
            ForeColor = Color.FromArgb(209, 213, 219),
            BackColor = Color.FromArgb(30, 33, 40),
        };
    }

    private static Label CreateFieldLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = Color.FromArgb(209, 213, 219),
            Margin = new Padding(0, 6, 8, 6),
        };
    }

    private static Button CreateSecondaryButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 28,
            Padding = new Padding(8, 0, 8, 0),
            BackColor = Color.FromArgb(50, 55, 66),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 2, 0, 2),
        };
        btn.FlatAppearance.BorderColor = Color.FromArgb(75, 85, 99);
        return btn;
    }

    private void LoadSettingsIntoUi()
    {
        _txtGameRoot.Text = _config.GetString("game_data_root", "");

        _cmbRenderer.SelectedIndex = _config.GetBool("native_x_renderer", true) ? 0 : 1;

        var instrument = _config.GetString("input_instrument", "guitar").Trim().ToLowerInvariant();
        _cmbInstrument.SelectedIndex = instrument switch
        {
            "drums" => 1,
            "controller" => 2,
            _ => 0,
        };
        UpdateInstrumentHint();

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

        _chkFullscreen.Checked = _config.GetBool("fullscreen", false);
        _chkAchievements.Checked = _config.GetBool("achievement_popups", false);
    }

    private void UpdateInstrumentHint()
    {
        _lblInstrumentHint.Text = _cmbInstrument.SelectedIndex switch
        {
            2 => "LT=Green  LB=Red  RB=Yellow  RT=Blue  A=Orange  (Auto-strum)",
            1 => "Drums mode (XInput drum kit)",
            _ => "Guitar mode (Frets + Strum)",
        };
    }

    private void SaveUiToConfig()
    {
        var gameRoot = _txtGameRoot.Text.Trim();
        if (!string.IsNullOrEmpty(gameRoot))
            _config.SetString("game_data_root", gameRoot);

        _config.SetString("gpu_plugin", "xenos");

        _config.SetBool("native_x_renderer", _cmbRenderer.SelectedIndex == 0);

        var instrument = _cmbInstrument.SelectedIndex switch
        {
            1 => "drums",
            2 => "controller",
            _ => "guitar",
        };
        _config.SetString("input_instrument", instrument);

        if (_cmbResolution.SelectedIndex >= 0 && _cmbResolution.SelectedIndex < ResolutionPresets.Length)
        {
            var preset = ResolutionPresets[_cmbResolution.SelectedIndex];
            _config.SetInt("window_width", preset.Width);
            _config.SetInt("window_height", preset.Height);
            _config.SetDouble("native_x_renderer_resolution_scale", preset.RenderScale);
        }

        _config.SetBool("fullscreen", _chkFullscreen.Checked);
        _config.SetBool("achievement_popups", _chkAchievements.Checked);

        _config.Save(_tomlPath);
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
            _lblStatus.ForeColor = Color.FromArgb(248, 113, 113);
            _btnPlay.Enabled = false;
            return;
        }

        if (!hasRoot)
        {
            _lblStatus.Text = "Select your extracted Rock Band folder (containing default.xex and gen/).";
            _lblStatus.ForeColor = Color.FromArgb(251, 191, 36);
            _btnPlay.Enabled = false;
            return;
        }

        if (!hasXex || !hasGen)
        {
            _lblStatus.Text = "Warning: selected folder is missing default.xex or gen/ directory.";
            _lblStatus.ForeColor = Color.FromArgb(251, 191, 36);
            _btnPlay.Enabled = true;
            return;
        }

        _lblStatus.Text = "Ready to play — default.xex and gen/ verified.";
        _lblStatus.ForeColor = Color.FromArgb(74, 222, 128);
        _btnPlay.Enabled = true;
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

            _btnPlay.Enabled = false;
            _btnPlay.Text = "RUNNING...";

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
            UpdateStatus();
        }
    }
}
