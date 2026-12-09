using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace RockBandLauncher;

internal sealed class ControlsPage : UserControl
{
    private readonly ControllerBridge _bridge;
    private readonly System.Windows.Forms.Timer _pollTimer;
    private readonly System.Windows.Forms.Timer _captureTimer;

    private Panel _leftPanel = null!;
    private FlowLayoutPanel _deviceList = null!;
    private Panel _rightPanel = null!;
    private Label _lblMappingTitle = null!;
    private BadgeLabel _badgeState = null!;
    private Label _lblMappingSubtitle = null!;
    private RoundedButton _btnReset = null!;
    private Panel _mappingScroll = null!;
    private Panel _mappingContent = null!;

    private List<ControllerDeviceInfo> _detectedControllers = [];
    private string _selectedDeviceId = "keyboard";

    // State mirrored from/to TomlConfig
    private bool _mnkEnabled;
    private bool _mnkMouse;
    private string _instrument = "guitar";
    private bool _autoStrumTap;
    private bool _controllerAutoStrum;
    private string _activeControllerDevice = "keyboard";
    private readonly Dictionary<string, string> _keyboardBinds = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _controllerBinds = new(StringComparer.OrdinalIgnoreCase);

    // Live capture state
    private BindSlotButton? _capturingButton;
    private string? _capturingKeyToml;
    private int _capturingSlotIndex;
    private string? _capturingControllerAction;
    private bool _capturingAllowAxis;
    private ControllerBridge.BR_State _captureBaseline;
    private Label? _lblLiveTest;

    private int _pollTickCount;

    public event Action? SettingsChanged;

    public ControlsPage(ControllerBridge bridge)
    {
        _bridge = bridge;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Dock = DockStyle.Fill;
        BackColor = Theme.BgWindow;

        InitializeLayout();

        _pollTimer = new System.Windows.Forms.Timer { Interval = 120 };
        _pollTimer.Tick += (_, _) => PollDevices();
        _pollTimer.Start();

        _captureTimer = new System.Windows.Forms.Timer { Interval = 25 };
        _captureTimer.Tick += (_, _) => TickControllerCapture();
    }

    public bool IsCapturing => _capturingButton is not null;

    public bool HandleCapturedKey(Keys keyData)
    {
        if (_capturingButton is null) return false;

        Keys keyCode = keyData & Keys.KeyCode;
        if (keyCode == Keys.Escape)
        {
            CancelCapture();
            return true;
        }

        if (_capturingKeyToml is not null)
        {
            if (keyCode == Keys.Delete)
            {
                SetKeyboardSlot(_capturingKeyToml, _capturingSlotIndex, "");
                CancelCapture();
                RebuildMappingRows();
                SettingsChanged?.Invoke();
                return true;
            }

            string? token = InputMapping.KeyEventToRexToken(keyCode);
            if (token is not null)
            {
                SetKeyboardSlot(_capturingKeyToml, _capturingSlotIndex, token);
                CancelCapture();
                RebuildMappingRows();
                SettingsChanged?.Invoke();
                return true;
            }
        }

        return true;
    }

    public void LoadFromConfig(TomlConfig config)
    {
        _mnkEnabled = config.GetBool("mnk_mode", true) && config.GetBool("keyboard_guitar", true);
        _mnkMouse = config.GetBool("mnk_mouse", false);
        _instrument = config.GetString("input_instrument", "guitar").Trim().ToLowerInvariant();
        if (_instrument == "controller")
        {
            _instrument = "guitar";
            _autoStrumTap = true;
        }
        else if (_instrument != "drums")
        {
            _instrument = "guitar";
        }

        if (!string.IsNullOrWhiteSpace(config.GetString("mnk_tap_target", "")))
            _autoStrumTap = true;
        _controllerAutoStrum = config.GetBool("controller_auto_strum", false);
        _activeControllerDevice = config.GetString("controller_device", "keyboard").Trim();
        if (string.IsNullOrWhiteSpace(_activeControllerDevice))
            _activeControllerDevice = "keyboard";
        if (_activeControllerDevice != "keyboard")
            _mnkEnabled = false;

        _keyboardBinds.Clear();
        foreach (var def in InputMapping.GuitarKeyboardActions)
            _keyboardBinds[def.TomlKey] = config.GetString(def.TomlKey, def.DefaultValue);

        _controllerBinds = InputMapping.ParseControllerBindings(config.GetString("controller_bindings", ""));
        if (_controllerBinds.Count == 0)
            _controllerBinds = InputMapping.GetDefaultControllerBindings();

        _selectedDeviceId = _activeControllerDevice;
        RefreshDeviceList(force: true);
        RebuildMappingRows();
    }

    public void SaveToConfig(TomlConfig config)
    {
        config.SetBool("mnk_mode", _mnkEnabled);
        config.SetBool("keyboard_guitar", _mnkEnabled);
        config.SetBool("mnk_mouse", _mnkMouse);
        config.SetString("input_instrument", _instrument);

        if (_autoStrumTap && _instrument == "guitar")
        {
            config.SetString("mnk_tap_target", "dpad_down");
            config.SetString("mnk_tap_sources", "a,b,y,x,lb");
        }
        else
        {
            config.SetString("mnk_tap_target", "");
            config.SetString("mnk_tap_sources", "");
        }

        config.SetString("controller_device", _activeControllerDevice);
        config.SetBool("controller_auto_strum", _controllerAutoStrum && _instrument == "guitar");
        config.SetString("controller_bindings", InputMapping.SerializeControllerBindings(_controllerBinds));

        foreach (var kv in _keyboardBinds)
            config.SetString(kv.Key, kv.Value);
    }

    public string GetActiveSummary()
    {
        string instLabel = _instrument == "drums" ? "Drums" : "Guitar";

        if (_activeControllerDevice != "keyboard")
        {
            var dev = _detectedControllers.FirstOrDefault(d => d.Id == _activeControllerDevice);
            string name = dev?.Name ?? "Physical Controller";
            return $"{name} · {instLabel}";
        }

        return _mnkEnabled ? $"Keyboard & Mouse · {instLabel}" : $"XInput Default · {instLabel}";
    }

    private void InitializeLayout()
    {
        _leftPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 276,
            BackColor = Theme.BgSidebar,
            Padding = new Padding(20, 18, 16, 16),
        };
        _leftPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.BorderSubtle, 1);
            e.Graphics.DrawLine(pen, _leftPanel.Width - 1, 0, _leftPanel.Width - 1, _leftPanel.Height);
        };

        var lblTitle = new Label
        {
            Text = "Controls",
            Font = Theme.FontDisplay,
            ForeColor = Theme.TextPrimary,
            Dock = DockStyle.Top,
            Height = 42,
        };

        var lblDevices = new Label
        {
            Text = "Devices detected",
            Font = Theme.FontSmallBold,
            ForeColor = Theme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 24,
            Padding = new Padding(2, 4, 0, 0),
        };

        var lblFooterHint = new Label
        {
            Text = "Connect a guitar, drum kit or controller and it will appear here.",
            Font = Theme.FontSmall,
            ForeColor = Theme.TextMuted,
            Dock = DockStyle.Bottom,
            Height = 40,
        };

        _deviceList = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Theme.BgSidebar,
            Padding = new Padding(0, 6, 0, 6),
        };
        Theme.EnableDarkScrollbars(_deviceList);
        _deviceList.Resize += (_, _) =>
        {
            int itemW = Math.Max(180, _deviceList.ClientSize.Width - 8);
            foreach (Control ctrl in _deviceList.Controls)
                ctrl.Width = itemW;
        };

        _leftPanel.Controls.Add(_deviceList);
        _leftPanel.Controls.Add(lblFooterHint);
        _leftPanel.Controls.Add(lblDevices);
        _leftPanel.Controls.Add(lblTitle);

        _rightPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.BgWindow,
            Padding = new Padding(26, 18, 26, 16),
        };

        var headerBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = Theme.BgWindow,
        };

        _lblMappingTitle = new Label
        {
            Text = "Mapping · Keyboard and mouse",
            Font = Theme.FontSectionTitle,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(0, 2),
        };

        _badgeState = new BadgeLabel
        {
            Text = "Active",
            Size = new Size(76, 22),
            Location = new Point(280, 5),
        };

        _lblMappingSubtitle = new Label
        {
            Text = "Choose a function and press the new key",
            Font = Theme.FontSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = true,
            Location = new Point(2, 32),
        };

        _btnReset = new RoundedButton
        {
            Text = "Reset",
            Size = new Size(76, 32),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(headerBar.Width - 76, 4),
            FillColor = Theme.BgCard,
            HoverColor = Theme.BgInputHover,
            BorderColor = Theme.BorderControl,
        };
        _btnReset.Click += (_, _) => ResetCurrentDevice();

        headerBar.Resize += (_, _) =>
        {
            _btnReset.Location = new Point(headerBar.Width - _btnReset.Width, 4);
            _badgeState.Location = new Point(_lblMappingTitle.Right + 10, 5);
        };

        headerBar.Controls.Add(_lblMappingTitle);
        headerBar.Controls.Add(_badgeState);
        headerBar.Controls.Add(_lblMappingSubtitle);
        headerBar.Controls.Add(_btnReset);

        _mappingScroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Theme.BgWindow,
            Padding = new Padding(0, 4, 8, 12),
        };
        Theme.EnableDarkScrollbars(_mappingScroll);

        _mappingContent = new Panel
        {
            Dock = DockStyle.Top,
            BackColor = Theme.BgWindow,
            Height = 400,
        };
        _mappingScroll.Controls.Add(_mappingContent);

        _rightPanel.Controls.Add(_mappingScroll);
        _rightPanel.Controls.Add(headerBar);

        Controls.Add(_rightPanel);
        Controls.Add(_leftPanel);
    }

    private unsafe void PollDevices()
    {
        if (++_pollTickCount % 5 == 0)
            RefreshDeviceList(force: false);

        if (_lblLiveTest is not null && _selectedDeviceId != "keyboard" &&
            _bridge.TryReadState(_selectedDeviceId, out var state))
        {
            var active = new List<string>();
            for (int b = 0; b < 64; b++)
            {
                if (((state.buttons >> b) & 1UL) != 0)
                    active.Add(_bridge.FormatTokenForDevice(_selectedDeviceId, $"button:{b}"));
            }
            int hats = Math.Min(state.hat_count, 4);
            for (int h = 0; h < hats; h++)
            {
                byte v = state.hats[h];
                if (v != 0) active.Add(_bridge.FormatTokenForDevice(_selectedDeviceId, $"hat:{h}:{v}"));
            }
            int axes = Math.Min(state.axis_count, 16);
            for (int a = 0; a < axes; a++)
            {
                int val = state.axes[a];
                if (val > 16000) active.Add(_bridge.FormatTokenForDevice(_selectedDeviceId, $"axis:{a}:-32768:32767"));
            }
            if (active.Count > 0)
            {
                _lblLiveTest.Text = string.Join(" + ", active);
                _lblLiveTest.ForeColor = Theme.StatusGreen;
            }
            else
            {
                _lblLiveTest.Text = "Press any button on your controller to test";
                _lblLiveTest.ForeColor = Theme.TextMuted;
            }
        }
    }

    private void RefreshDeviceList(bool force)
    {
        var latest = _bridge.ListDevices();
        bool changed = force || latest.Count != _detectedControllers.Count ||
            !latest.Select(d => d.Id).SequenceEqual(_detectedControllers.Select(d => d.Id));

        if (!changed) return;

        _detectedControllers = latest;
        if (_selectedDeviceId != "keyboard" &&
            !_detectedControllers.Any(d => d.Id == _selectedDeviceId))
        {
            _selectedDeviceId = "keyboard";
            RebuildMappingRows();
        }

        _deviceList.SuspendLayout();
        _deviceList.Controls.Clear();

        foreach (var dev in _detectedControllers)
        {
            bool isActive = _activeControllerDevice == dev.Id;
            var item = new DeviceListItem
            {
                Width = _deviceList.ClientSize.Width - 8,
                DeviceId = dev.Id,
                DeviceName = dev.Name,
                DeviceSubtitle = isActive
                    ? $"Active · {Capitalize(_instrument)}"
                    : $"Connected · {dev.Buttons} btn",
                StatusDotColor = isActive ? Theme.StatusGreen : Theme.RbCyan,
                IconKind = InferIconKind(dev.Name),
                Selected = _selectedDeviceId == dev.Id,
            };
            item.Click += (_, _) => SelectDevice(dev.Id);
            _deviceList.Controls.Add(item);
        }

        bool kbActive = _activeControllerDevice == "keyboard" && _mnkEnabled;
        var kbItem = new DeviceListItem
        {
            Width = _deviceList.ClientSize.Width - 8,
            DeviceId = "keyboard",
            DeviceName = "Keyboard and mouse",
            DeviceSubtitle = kbActive
                ? $"Active · {Capitalize(_instrument)}"
                : (_activeControllerDevice != "keyboard" ? "Standby" : "Off"),
            StatusDotColor = kbActive
                ? Theme.StatusGreen
                : (_activeControllerDevice != "keyboard" ? Theme.TextMuted : Theme.StatusAmber),
            IconKind = DeviceIconKind.Keyboard,
            Selected = _selectedDeviceId == "keyboard",
        };
        kbItem.Click += (_, _) => SelectDevice("keyboard");
        _deviceList.Controls.Add(kbItem);

        _deviceList.ResumeLayout();
    }

    private void SelectDevice(string deviceId)
    {
        if (_selectedDeviceId == deviceId) return;
        CancelCapture();
        _selectedDeviceId = deviceId;
        RefreshDeviceList(force: true);
        RebuildMappingRows();
    }

    private void RebuildMappingRows()
    {
        CancelCapture();
        _lblLiveTest = null;
        _mappingScroll.AutoScrollPosition = Point.Empty;
        _mappingScroll.SuspendLayout();
        _mappingContent.SuspendLayout();
        _mappingContent.Controls.Clear();

        bool isKeyboard = _selectedDeviceId == "keyboard";
        var selectedController = _detectedControllers.FirstOrDefault(d => d.Id == _selectedDeviceId);

        int contentHeight;
        if (isKeyboard || selectedController is null)
        {
            _lblMappingTitle.Text = "Mapping · Keyboard and mouse";
            _lblMappingSubtitle.Text = "Click a slot and press a key · Right-click or Delete to clear";
            bool active = _activeControllerDevice == "keyboard" && _mnkEnabled;
            SetBadge(active ? "Active" : "Off", active);
            contentHeight = BuildKeyboardMappingContent();
        }
        else
        {
            _lblMappingTitle.Text = $"Mapping · {selectedController.Name}";
            _lblMappingSubtitle.Text = "Click a slot and press a button, strum, or move an axis · Right-click to clear";
            bool active = _activeControllerDevice == selectedController.Id;
            SetBadge(active ? "Active" : "Standby", active);
            contentHeight = BuildControllerMappingContent(selectedController);
        }

        _mappingContent.Height = contentHeight + 12;
        _badgeState.Location = new Point(_lblMappingTitle.Right + 10, 5);
        _mappingContent.ResumeLayout();
        _mappingScroll.ResumeLayout();
    }

    private void SetBadge(string text, bool isActive)
    {
        _badgeState.Text = text;
        if (isActive)
        {
            _badgeState.BadgeBackColor = Color.FromArgb(20, 55, 36);
            _badgeState.BadgeForeColor = Theme.StatusGreen;
            _badgeState.BadgeBorderColor = Color.FromArgb(40, 115, 70);
        }
        else
        {
            _badgeState.BadgeBackColor = Color.FromArgb(55, 45, 20);
            _badgeState.BadgeForeColor = Theme.RbGold;
            _badgeState.BadgeBorderColor = Color.FromArgb(95, 75, 28);
        }
        _badgeState.Invalidate();
    }

    private int BuildKeyboardMappingContent()
    {
        int y = 4;
        int width = Math.Max(480, _mappingContent.ClientSize.Width - 10);

        // 1. Toggle: Active
        bool kbActive = _activeControllerDevice == "keyboard" && _mnkEnabled;
        var tglMnk = new ToggleSwitch { Checked = kbActive, OnColor = Theme.StatusGreen };
        tglMnk.CheckedChanged += (_, _) =>
        {
            _mnkEnabled = tglMnk.Checked;
            _activeControllerDevice = "keyboard";
            RefreshDeviceList(force: true);
            SetBadge(_mnkEnabled ? "Active" : "Off", _mnkEnabled);
            SettingsChanged?.Invoke();
        };
        y = AddSettingRow("Active", tglMnk, y, width);

        // 2. Auto-strum toggle (Tap frets to strum automatically)
        if (_instrument != "drums")
        {
            var tglAutoStrum = new ToggleSwitch { Checked = _autoStrumTap, OnColor = Theme.RbCrimson };
            tglAutoStrum.CheckedChanged += (_, _) =>
            {
                _autoStrumTap = tglAutoStrum.Checked;
                RefreshDeviceList(force: true);
                SettingsChanged?.Invoke();
            };
            y = AddSettingRow("Auto-strum", tglAutoStrum, y, width);
        }

        // 3. Instrument dropdown
        var cmbInst = new DarkComboBox { Width = 230 };
        cmbInst.Items.AddRange(["Guitar", "Drums"]);
        cmbInst.SelectedIndex = _instrument == "drums" ? 1 : 0;
        cmbInst.SelectedIndexChanged += (_, _) =>
        {
            _instrument = cmbInst.SelectedIndex == 1 ? "drums" : "guitar";
            RefreshDeviceList(force: true);
            RebuildMappingRows();
            SettingsChanged?.Invoke();
        };
        y = AddSettingRow("Instrument", cmbInst, y, width);

        // 4. Mouse whammy toggle
        var tglMouse = new ToggleSwitch { Checked = _mnkMouse, OnColor = Theme.RbCrimson };
        tglMouse.CheckedChanged += (_, _) =>
        {
            _mnkMouse = tglMouse.Checked;
            SettingsChanged?.Invoke();
        };
        y = AddSettingRow("Mouse whammy", tglMouse, y, width);

        // 5. Keybind groups
        var defs = _instrument == "drums"
            ? InputMapping.DrumsKeyboardActions
            : InputMapping.GuitarKeyboardActions;

        string? currentGroup = null;
        foreach (var def in defs)
        {
            if (def.Group != currentGroup)
            {
                currentGroup = def.Group;
                y += 14;
                y = AddGroupHeader(currentGroup, y, width);
            }

            string raw = _keyboardBinds.TryGetValue(def.TomlKey, out var v) ? v : def.DefaultValue;
            var (slot1, slot2) = InputMapping.SplitKeybindSlots(raw);
            y = AddKeyboardBindRow(def, slot1, slot2, y, width);
        }

        return y;
    }

    private int BuildControllerMappingContent(ControllerDeviceInfo dev)
    {
        int y = 4;
        int width = Math.Max(480, _mappingContent.ClientSize.Width - 10);

        bool isThisActive = _activeControllerDevice == dev.Id;
        var tglUse = new ToggleSwitch { Checked = isThisActive, OnColor = Theme.StatusGreen };
        tglUse.CheckedChanged += (_, _) =>
        {
            if (tglUse.Checked)
            {
                _activeControllerDevice = dev.Id;
                _mnkEnabled = false;
            }
            else
            {
                _activeControllerDevice = "keyboard";
                _mnkEnabled = false;
            }
            RefreshDeviceList(force: true);
            SetBadge(tglUse.Checked ? "Active" : "Standby", tglUse.Checked);
            SettingsChanged?.Invoke();
        };
        y = AddSettingRow("Active", tglUse, y, width);

        var cmbInst = new DarkComboBox { Width = 230 };
        cmbInst.Items.AddRange(["Guitar", "Drums"]);
        cmbInst.SelectedIndex = _instrument == "drums" ? 1 : 0;
        cmbInst.SelectedIndexChanged += (_, _) =>
        {
            _instrument = cmbInst.SelectedIndex == 1 ? "drums" : "guitar";
            RefreshDeviceList(force: true);
            RebuildMappingRows();
            SettingsChanged?.Invoke();
        };
        y = AddSettingRow("Instrument", cmbInst, y, width);

        if (_instrument != "drums")
        {
            var tglCtrlAutoStrum = new ToggleSwitch { Checked = _controllerAutoStrum, OnColor = Theme.RbCrimson };
            tglCtrlAutoStrum.CheckedChanged += (_, _) =>
            {
                _controllerAutoStrum = tglCtrlAutoStrum.Checked;
                SettingsChanged?.Invoke();
            };
            y = AddSettingRow("Auto-strum", tglCtrlAutoStrum, y, width);
        }

        _lblLiveTest = new Label
        {
            Text = "Press any button on your controller to test",
            Font = Theme.FontSmall,
            ForeColor = Theme.RbCyan,
            AutoSize = false,
            Size = new Size(280, 24),
            TextAlign = ContentAlignment.MiddleRight,
        };
        y = AddSettingRow("Live input test", _lblLiveTest, y, width);

        string? currentGroup = null;
        foreach (var def in InputMapping.PhysicalActions)
        {
            if (_instrument == "drums" && def.GuitarOnly)
                continue;

            if (def.Group != currentGroup)
            {
                currentGroup = def.Group;
                y += 14;
                y = AddGroupHeader(currentGroup, y, width);
            }

            _controllerBinds.TryGetValue(def.ActionKey, out var token);
            y = AddControllerBindRow(def, token, y, width);
        }

        return y;
    }

    private int AddSettingRow(string labelText, Control rightControl, int y, int width)
    {
        var row = new Panel
        {
            Location = new Point(0, y),
            Size = new Size(width, 44),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        row.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.BorderSubtle, 1);
            e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
        };

        var lbl = new Label
        {
            Text = labelText,
            Font = Theme.FontBody,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(4, 13),
        };

        rightControl.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        rightControl.Location = new Point(width - rightControl.Width - 4, (44 - rightControl.Height) / 2);

        row.Controls.Add(lbl);
        row.Controls.Add(rightControl);
        _mappingContent.Controls.Add(row);
        return y + 44;
    }

    private int AddGroupHeader(string title, int y, int width)
    {
        var lbl = new Label
        {
            Text = title,
            Font = Theme.FontSmallBold,
            ForeColor = Theme.TextSecondary,
            Location = new Point(4, y),
            Size = new Size(width, 22),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        _mappingContent.Controls.Add(lbl);
        return y + 24;
    }

    private int AddKeyboardBindRow(KeyboardActionDef def, string slot1, string slot2, int y, int width)
    {
        var row = CreateActionRowShell(def.Label, def.DotColor, y, width);

        var btn2 = new BindSlotButton
        {
            DisplayText = InputMapping.FormatKeyForDisplay(slot2),
            Size = new Size(112, 30),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(width - 116, 7),
        };
        var btn1 = new BindSlotButton
        {
            DisplayText = InputMapping.FormatKeyForDisplay(slot1),
            Size = new Size(112, 30),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(width - 234, 7),
        };

        btn1.Click += (_, _) => StartKeyboardCapture(btn1, def.TomlKey, 0);
        btn2.Click += (_, _) => StartKeyboardCapture(btn2, def.TomlKey, 1);
        btn1.ClearRequested += (_, _) =>
        {
            SetKeyboardSlot(def.TomlKey, 0, "");
            RebuildMappingRows();
            SettingsChanged?.Invoke();
        };
        btn2.ClearRequested += (_, _) =>
        {
            SetKeyboardSlot(def.TomlKey, 1, "");
            RebuildMappingRows();
            SettingsChanged?.Invoke();
        };

        row.Controls.Add(btn1);
        row.Controls.Add(btn2);
        _mappingContent.Controls.Add(row);
        return y + 44;
    }

    private int AddControllerBindRow(ControllerActionDef def, string? token, int y, int width)
    {
        var row = CreateActionRowShell(def.Label, def.DotColor, y, width);

        var btn = new BindSlotButton
        {
            DisplayText = _bridge.FormatTokenForDevice(_selectedDeviceId, token),
            Size = new Size(176, 30),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(width - 180, 7),
        };
        btn.Click += (_, _) => StartControllerCapture(btn, def.ActionKey, def.AllowAxis);
        btn.ClearRequested += (_, _) =>
        {
            _controllerBinds.Remove(def.ActionKey);
            RebuildMappingRows();
            SettingsChanged?.Invoke();
        };

        row.Controls.Add(btn);
        _mappingContent.Controls.Add(row);
        return y + 44;
    }

    private static Panel CreateActionRowShell(string labelText, Color? dotColor, int y, int width)
    {
        var row = new Panel
        {
            Location = new Point(0, y),
            Size = new Size(width, 44),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        row.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Theme.BorderSubtle, 1);
            e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);

            if (dotColor.HasValue)
            {
                using var dotBrush = new SolidBrush(dotColor.Value);
                e.Graphics.FillEllipse(dotBrush, 8, 17, 10, 10);
            }
        };

        var lbl = new Label
        {
            Text = labelText,
            Font = Theme.FontBody,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(dotColor.HasValue ? 28 : 8, 13),
        };
        row.Controls.Add(lbl);
        return row;
    }

    private void StartKeyboardCapture(BindSlotButton btn, string tomlKey, int slotIndex)
    {
        CancelCapture();
        _capturingButton = btn;
        _capturingKeyToml = tomlKey;
        _capturingSlotIndex = slotIndex;
        btn.Capturing = true;
    }

    private void StartControllerCapture(BindSlotButton btn, string actionKey, bool allowAxis)
    {
        if (!_bridge.TryReadState(_selectedDeviceId, out var baseline))
            return;

        CancelCapture();
        _capturingButton = btn;
        _capturingControllerAction = actionKey;
        _capturingAllowAxis = allowAxis;
        _captureBaseline = baseline;
        btn.Capturing = true;
        _captureTimer.Start();
    }

    private void TickControllerCapture()
    {
        if (_capturingButton is null || _capturingControllerAction is null)
        {
            _captureTimer.Stop();
            return;
        }

        if (!_bridge.TryReadState(_selectedDeviceId, out var current))
            return;

        string? token = ControllerBridge.DetectChangedToken(
            in _captureBaseline,
            in current,
            _capturingAllowAxis,
            bidirectionalStick: string.Equals(_capturingControllerAction, "whammy", StringComparison.OrdinalIgnoreCase));
        if (token is not null)
        {
            _controllerBinds[_capturingControllerAction] = token;
            CancelCapture();
            RebuildMappingRows();
            SettingsChanged?.Invoke();
        }
    }

    private void CancelCapture()
    {
        _captureTimer.Stop();
        if (_capturingButton is not null)
            _capturingButton.Capturing = false;
        _capturingButton = null;
        _capturingKeyToml = null;
        _capturingControllerAction = null;
    }

    private void SetKeyboardSlot(string tomlKey, int slotIndex, string newToken)
    {
        string raw = _keyboardBinds.TryGetValue(tomlKey, out var v) ? v : "";
        var (s1, s2) = InputMapping.SplitKeybindSlots(raw);
        if (slotIndex == 0) s1 = newToken;
        else s2 = newToken;
        _keyboardBinds[tomlKey] = InputMapping.JoinKeybindSlots(s1, s2);
    }

    private void ResetCurrentDevice()
    {
        CancelCapture();
        if (_selectedDeviceId == "keyboard")
        {
            foreach (var def in InputMapping.GuitarKeyboardActions)
                _keyboardBinds[def.TomlKey] = def.DefaultValue;
            _mnkEnabled = true;
            _mnkMouse = false;
            _autoStrumTap = false;
        }
        else
        {
            _controllerBinds = InputMapping.GetDefaultControllerBindings();
        }

        RefreshDeviceList(force: true);
        RebuildMappingRows();
        SettingsChanged?.Invoke();
    }

    private static DeviceIconKind InferIconKind(string name)
    {
        var lower = name.ToLowerInvariant();
        if (lower.Contains("guitar") || lower.Contains("stratocaster") || lower.Contains("les paul"))
            return DeviceIconKind.Guitar;
        if (lower.Contains("drum"))
            return DeviceIconKind.Drums;
        return DeviceIconKind.Controller;
    }

    private static string Capitalize(string s) =>
        string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
