using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace RockBandLauncher;

internal sealed class TrophiesPage : Panel
{
    private readonly TrophyProgress _progress;
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 2000 };
    private readonly Label _summary = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.TextSecondary,
    };
    private readonly DoubleBufferedPanel _bar = new() { Dock = DockStyle.Top, Height = 8 };
    private double _completion;
    private readonly RoundedButton _load = new()
    {
        Text = "Load Trophies", Dock = DockStyle.Right, Width = 138,
        FillColor = Theme.RbCrimson, HoverColor = Theme.RbCrimsonHover, ShowBorder = false,
    };
    private readonly TrophyGrid _grid = new()
    {
        Dock = DockStyle.Fill,
        BackgroundColor = Theme.BgCard,
        GridColor = Theme.BorderSubtle,
        BorderStyle = BorderStyle.None,
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
        RowHeadersVisible = false,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders,
        EnableHeadersVisualStyles = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        AccessibleName = "Trophy progress",
    };
    private readonly List<Image> _icons = [];
    private Trophy[] _trophies = [];
    private bool _loading;
    private string? _loadError;

    public TrophiesPage(string gameDir, string exePath, TomlConfig config, Func<string> getGameRoot)
    {
        _progress = new TrophyProgress(gameDir, config);
        Dock = DockStyle.Fill;
        BackColor = Theme.BgWindow;
        Padding = new Padding(36, 26, 36, 28);

        var title = new Label
        {
            Text = "Trophies", Dock = DockStyle.Top, Height = 34, Font = Theme.FontSectionTitle,
            ForeColor = Theme.TextPrimary,
        };
        var header = new Panel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(0, 0, 0, 6) };
        header.Controls.Add(_summary);
        header.Controls.Add(_load);
        _load.Click += async (_, _) => await LoadCatalogAsync(gameDir, exePath, getGameRoot());

        _bar.AccessibleName = "Trophy completion";
        _bar.AccessibleRole = AccessibleRole.ProgressBar;
        _bar.Paint += (_, e) =>
        {
            e.Graphics.Clear(Theme.BgInput);
            using var fill = new SolidBrush(Theme.StatusGreen);
            e.Graphics.FillRectangle(fill, 0, 0, (int)Math.Round(_bar.ClientSize.Width * _completion),
                _bar.ClientSize.Height);
        };
        _bar.SizeChanged += (_, _) => _bar.Invalidate();
        var progressSection = new Panel { Dock = DockStyle.Top, Height = 24 };
        progressSection.Controls.Add(_bar);
        ConfigureGrid();
        Controls.Add(_grid);
        Controls.Add(progressSection);
        Controls.Add(header);
        Controls.Add(title);
        _refreshTimer.Tick += (_, _) => RefreshProgress();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        _refreshTimer.Enabled = Visible;
        if (Visible)
            RefreshProgress();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _refreshTimer.Dispose();
            _icons.ForEach(icon => icon.Dispose());
        }
    }

    private void ConfigureGrid()
    {
        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.BgCardAlt, ForeColor = Theme.TextSecondary,
            SelectionBackColor = Theme.BgCardAlt, SelectionForeColor = Theme.TextSecondary,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Font = Theme.FontBodyBold, Padding = new Padding(6),
        };
        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.BgCard, ForeColor = Theme.TextPrimary,
            SelectionBackColor = Theme.BgInputHover, SelectionForeColor = Theme.TextPrimary,
            Font = Theme.FontBody, WrapMode = DataGridViewTriState.True, Padding = new Padding(6),
        };
        _grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.BgCardAlt;
        _grid.RowTemplate.MinimumHeight = 48;
        var iconColumn = new DataGridViewImageColumn
        {
            Width = 52, HeaderText = "", ImageLayout = DataGridViewImageCellLayout.Zoom,
            SortMode = DataGridViewColumnSortMode.NotSortable,
        };
        iconColumn.DefaultCellStyle.NullValue = null;
        _grid.Columns.Add(iconColumn);
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Trophy", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 38,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Description", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 62,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Status", Width = 106 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Score", Width = 74, ValueType = typeof(int),
            DefaultCellStyle = new DataGridViewCellStyle { Format = "0 'G'" },
        });
    }

    private void RefreshProgress()
    {
        try
        {
            var trophies = _progress.Read();
            if (!_trophies.SequenceEqual(trophies))
            {
                UpdateRows(trophies);
                _trophies = trophies;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
        {
            _summary.Text = "Could not read trophy progress. Retrying…";
            return;
        }

        _load.Visible = _trophies.Length == 0;
        _grid.Visible = _bar.Visible = _trophies.Length > 0;
        if (_trophies.Length == 0)
        {
            _summary.Text = _loading ? "Loading trophies from Rock Band…" :
                _loadError ?? "Load the trophy list from your Rock Band game files.";
            return;
        }

        int count = _trophies.Count(trophy => trophy.Unlocked);
        int score = _trophies.Where(trophy => trophy.Unlocked).Sum(trophy => trophy.Gamerscore);
        int totalScore = _trophies.Sum(trophy => trophy.Gamerscore);
        _completion = (double)count / _trophies.Length;
        _bar.AccessibleDescription = $"{_completion:P0}";
        _bar.Invalidate();
        _summary.Text = $"{count} / {_trophies.Length} unlocked  •  {score} / {totalScore} gamerscore  •  " +
                        $"{_completion:P0}";
    }

    private void UpdateRows(Trophy[] trophies)
    {
        int firstRow = _grid.FirstDisplayedScrollingRowIndex;
        object? firstId = firstRow >= 0 ? _grid.Rows[firstRow].Tag : null;
        object? selectedId = _grid.SelectedRows.Count > 0 ? _grid.SelectedRows[0].Tag : null;
        var sortColumn = _grid.SortedColumn;
        var sortOrder = _grid.SortOrder;
        _grid.Rows.Clear();
        _icons.ForEach(icon => icon.Dispose());
        _icons.Clear();
        foreach (var trophy in trophies)
        {
            Image? icon = LoadIcon(trophy.IconPath);
            if (icon is not null)
                _icons.Add(icon);
            int index = _grid.Rows.Add(icon!, trophy.Name, trophy.Description,
                trophy.Unlocked ? "Unlocked" : "Locked", trophy.Gamerscore);
            var row = _grid.Rows[index];
            row.Tag = trophy.Id;
            var status = row.Cells[3].Style;
            status.ForeColor = status.SelectionForeColor = trophy.Unlocked ? Theme.StatusGreen : Theme.TextSecondary;
        }
        if (sortColumn is not null && trophies.Length > 0)
            _grid.Sort(sortColumn, sortOrder == SortOrder.Descending
                ? ListSortDirection.Descending : ListSortDirection.Ascending);

        var rows = _grid.Rows.Cast<DataGridViewRow>();
        var selected = rows.FirstOrDefault(row => Equals(row.Tag, selectedId));
        if (selected is not null)
            _grid.CurrentCell = selected.Cells[1];
        _grid.ClearSelection();
        if (selected is not null)
            selected.Selected = true;
        var first = rows.FirstOrDefault(row => Equals(row.Tag, firstId));
        if (first is not null)
            _grid.FirstDisplayedScrollingRowIndex = first.Index;
        _grid.RefreshScrollbar();
    }

    private static Image? LoadIcon(string? path)
    {
        if (path is null)
            return null;
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var image = Image.FromStream(stream);
            return new Bitmap(image);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private async Task LoadCatalogAsync(string gameDir, string exePath, string gameRoot)
    {
        _loadError = null;
        if (!File.Exists(exePath) || !File.Exists(Path.Combine(gameDir, gameRoot, "default.xex")))
        {
            _loadError = "Select your extracted Rock Band folder on the Play tab.";
            RefreshProgress();
            return;
        }

        _loading = true;
        _load.Enabled = false;
        RefreshProgress();
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exePath, WorkingDirectory = gameDir, UseShellExecute = false, CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add("--achievements_cache_only=true");
            startInfo.ArgumentList.Add($"--game_data_root={gameRoot}");
            using var process = Process.Start(startInfo);
            if (process is not null)
                await process.WaitForExitAsync();
            _loadError = "No trophies found. Verify that your game folder contains the Rock Band Xbox 360 files.";
        }
        catch (Win32Exception)
        {
            _loadError = "Could not start Rock Band to load trophies.";
        }
        finally
        {
            _loading = false;
            if (!IsDisposed)
            {
                _load.Enabled = true;
                RefreshProgress();
            }
        }
    }
}
