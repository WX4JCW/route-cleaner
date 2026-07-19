using RouteCleaner.Core;

namespace RouteCleaner;

/// <summary>
/// Main (and only) window. All engine work happens in RouteCleaner.Core; this class
/// only wires controls to the Core API and marshals results back onto the UI thread.
/// </summary>
public sealed class MainForm : Form
{
    private readonly AppConfig _config = AppConfig.Load();
    private readonly SimbriefSettingsReader _settingsReader = new();
    private readonly Scanner _scanner = new();
    private readonly Purger _purger = new();

    private bool _settingsFileMissing;
    private bool _suppressUiEvents;     // true while options controls are being initialized
    private bool _suppressCheckEvents;  // re-entrancy guard for TreeView check cascades
    private bool _busy;

    // File nodes whose check state the user set by hand. Policy changes must not
    // silently overwrite a deliberate choice, so these are exempt from re-prechecking.
    private readonly HashSet<TreeNode> _userTouchedNodes = [];

    // Options row
    private readonly FlowLayoutPanel _optionsPanel;
    private readonly RadioButton _radioDays;
    private readonly NumericUpDown _numDays;
    private readonly RadioButton _radioEverything;
    private readonly CheckBox _chkIncludeDisabled;

    // Tabs
    private readonly TabControl _tabs;
    private readonly TabPage _manualTab;
    private readonly TabPage _autoTab;

    // Manual tab
    private readonly Button _scanButton;
    private readonly Button _deleteButton;
    private readonly TreeView _tree;
    private readonly Label _treeEmptyLabel;

    // Auto tab
    private readonly Button _purgeButton;
    private readonly TextBox _autoSummary;

    // Warnings + status
    private readonly GroupBox _warningsBox;
    private readonly ListBox _warningsList;
    private readonly StatusStrip _statusStrip;
    private readonly ToolStripStatusLabel _statusLabel;
    private readonly ToolTip _toolTip = new();

    public MainForm()
    {
        Text = "Route Cleaner";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { /* icon is cosmetic */ }
        MinimumSize = new Size(900, 600);
        Size = new Size(960, 660);
        StartPosition = FormStartPosition.CenterScreen;

        // ---- Options row (shared by both modes) ----
        _radioDays = new RadioButton { Text = "Delete files older than", AutoSize = true, Margin = new Padding(6, 8, 3, 3) };
        _numDays = new NumericUpDown { Minimum = 1, Maximum = 365, Value = 7, Width = 60, Margin = new Padding(0, 6, 3, 3) };
        var daysLabel = new Label { Text = "days", AutoSize = true, Margin = new Padding(0, 9, 18, 3) };
        _radioEverything = new RadioButton { Text = "Everything (complete clean)", AutoSize = true, Margin = new Padding(3, 8, 18, 3) };
        _chkIncludeDisabled = new CheckBox { Text = "Include disabled/legacy locations", AutoSize = true, Margin = new Padding(3, 8, 6, 3) };

        _optionsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(6, 4, 6, 4),
            WrapContents = true,
        };
        _optionsPanel.Controls.AddRange([_radioDays, _numDays, daysLabel, _radioEverything, _chkIncludeDisabled]);

        // ---- Manual tab ----
        _scanButton = new Button { Text = "Scan", AutoSize = true, Padding = new Padding(12, 4, 12, 4) };
        _deleteButton = new Button { Text = "Delete Selected", AutoSize = true, Padding = new Padding(12, 4, 12, 4), Enabled = false };
        var manualButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(6, 6, 6, 2),
        };
        manualButtons.Controls.AddRange([_scanButton, _deleteButton]);

        _tree = new TreeView
        {
            Dock = DockStyle.Fill,
            CheckBoxes = true,
            HideSelection = false,
            ShowNodeToolTips = true,
        };
        _treeEmptyLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Click Scan to find SimBrief files.",
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = SystemColors.GrayText,
        };
        var treeHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 2, 6, 6) };
        treeHost.Controls.Add(_tree);
        treeHost.Controls.Add(_treeEmptyLabel);
        _treeEmptyLabel.BringToFront();

        _manualTab = new TabPage("Manual");
        _manualTab.Controls.Add(treeHost);
        _manualTab.Controls.Add(manualButtons);
        treeHost.BringToFront();

        // ---- Auto tab ----
        _purgeButton = new Button { Text = "Purge Now", Height = 56, Dock = DockStyle.Top, Font = new Font(Font.FontFamily, 12f, FontStyle.Bold) };
        var purgeHost = new Panel { Dock = DockStyle.Top, Height = 72, Padding = new Padding(6, 8, 6, 8) };
        purgeHost.Controls.Add(_purgeButton);

        _autoSummary = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = SystemColors.Window,
        };
        var autoHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 0, 6, 6) };
        autoHost.Controls.Add(_autoSummary);

        _autoTab = new TabPage("Auto");
        _autoTab.Controls.Add(autoHost);
        _autoTab.Controls.Add(purgeHost);
        autoHost.BringToFront();

        _tabs = new TabControl { Dock = DockStyle.Fill };
        _tabs.TabPages.Add(_manualTab);
        _tabs.TabPages.Add(_autoTab);

        // ---- Warnings panel ----
        _warningsList = new ListBox
        {
            Dock = DockStyle.Fill,
            HorizontalScrollbar = true,
            IntegralHeight = false,
            SelectionMode = SelectionMode.None,
        };
        _warningsBox = new GroupBox
        {
            Text = "Warnings",
            Dock = DockStyle.Bottom,
            Height = 110,
            Padding = new Padding(6),
            Visible = false,
        };
        _warningsBox.Controls.Add(_warningsList);

        // ---- Status strip ----
        _statusLabel = new ToolStripStatusLabel("Ready.");
        _statusStrip = new StatusStrip();
        _statusStrip.Items.Add(_statusLabel);

        Controls.Add(_tabs);
        Controls.Add(_warningsBox);
        Controls.Add(_optionsPanel);
        Controls.Add(_statusStrip);
        _tabs.BringToFront();

        _toolTip.SetToolTip(_tree,
            "Checking a group checks all of its files; a group shows checked when any of its files is checked.");

        // ---- Wiring ----
        // Only one radio is wired: a toggle always flips both, so wiring both would
        // run OnPolicyChanged twice per click.
        _radioEverything.CheckedChanged += OnPolicyChanged;
        _numDays.ValueChanged += OnPolicyChanged;
        _chkIncludeDisabled.CheckedChanged += OnIncludeDisabledChanged;
        _tabs.SelectedIndexChanged += OnTabChanged;
        _tree.AfterCheck += OnTreeAfterCheck;
        _scanButton.Click += async (_, _) => await SafeRunAsync(ScanAsync);
        _deleteButton.Click += async (_, _) => await SafeRunAsync(DeleteSelectedAsync);
        _purgeButton.Click += async (_, _) => await SafeRunAsync(PurgeNowAsync);

        InitFromConfig();
        CheckSettingsFile();
    }

    // ------------------------------------------------------------------ setup

    private void InitFromConfig()
    {
        _suppressUiEvents = true;
        try
        {
            if (_config.MaxAgeDays is int days && days >= 1 && days <= 365)
            {
                _numDays.Value = days;
                _radioDays.Checked = true;
            }
            else
            {
                _radioEverything.Checked = true;
            }
            _numDays.Enabled = _radioDays.Checked;
            _chkIncludeDisabled.Checked = _config.IncludeDisabledAndLegacy;
            _tabs.SelectedTab = _config.LastModeWasAuto ? _autoTab : _manualTab;
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void CheckSettingsFile()
    {
        _settingsFileMissing = !File.Exists(SimbriefSettingsReader.DefaultSettingsPath);
        if (_settingsFileMissing)
        {
            var message = $"SimBrief Downloader settings not found at {SimbriefSettingsReader.DefaultSettingsPath}";
            ShowWarnings([message]);
            _statusLabel.Text = message;
            _scanButton.Enabled = false;
            _deleteButton.Enabled = false;
            _purgeButton.Enabled = false;
            _treeEmptyLabel.Text = "SimBrief Downloader settings were not found; nothing to scan.";
        }
    }

    // ------------------------------------------------------------------ options persistence

    private PurgePolicy CurrentPolicy => new(_radioEverything.Checked ? null : (int)_numDays.Value);

    private void OnPolicyChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
            return;
        _numDays.Enabled = _radioDays.Checked;
        _config.MaxAgeDays = _radioEverything.Checked ? null : (int)_numDays.Value;
        _config.Save();
        RefreshTreeCheckStates();
    }

    private void OnIncludeDisabledChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
            return;
        _config.IncludeDisabledAndLegacy = _chkIncludeDisabled.Checked;
        _config.Save();
    }

    private void OnTabChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
            return;
        _config.LastModeWasAuto = _tabs.SelectedTab == _autoTab;
        _config.Save();
    }

    // ------------------------------------------------------------------ busy handling

    private async Task SafeRunAsync(Func<Task> action)
    {
        if (_busy)
            return;
        SetBusy(true);
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                ShowWarnings([$"Unexpected error: {ex.Message}"]);
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UseWaitCursor = busy;
        _optionsPanel.Enabled = !busy;
        _tree.Enabled = !busy;
        var allow = !busy && !_settingsFileMissing;
        _scanButton.Enabled = allow;
        _purgeButton.Enabled = allow;
        _deleteButton.Enabled = allow && AnyFileNodeChecked();
    }

    // ------------------------------------------------------------------ scanning

    private sealed record ScanResult(SettingsReadResult Settings, ScanReport Report);

    private async Task<ScanResult> RunScanAsync()
    {
        var includeDisabled = _chkIncludeDisabled.Checked;
        return await Task.Run(() =>
        {
            var settings = _settingsReader.Read(SimbriefSettingsReader.DefaultSettingsPath);
            var report = _scanner.Scan(settings.Targets, includeDisabled);
            return new ScanResult(settings, report);
        });
    }

    private async Task ScanAsync()
    {
        _statusLabel.Text = "Scanning…";
        var result = await RunScanAsync();
        if (IsDisposed)
            return;

        PopulateTree(result.Report);
        ShowWarnings([.. result.Settings.Warnings, .. result.Report.Warnings]);
        UpdateStatus(result.Report);
    }

    private void PopulateTree(ScanReport report)
    {
        var policy = CurrentPolicy;
        var nowUtc = DateTime.UtcNow;
        var groups = Classifier.GroupByFlight(report.Files);

        _suppressCheckEvents = true;
        _tree.BeginUpdate();
        try
        {
            _userTouchedNodes.Clear(); // fresh scan, fresh state
            _tree.Nodes.Clear();
            foreach (var group in groups)
            {
                var groupNode = new TreeNode(FormatGroupLabel(group)) { Tag = group };
                foreach (var file in group.Files)
                {
                    var stale = Classifier.IsStale(file, policy, nowUtc);
                    var fileNode = new TreeNode(FormatFileLabel(file, nowUtc))
                    {
                        Tag = file,
                        Checked = stale,
                        ToolTipText = file.FullPath,
                    };
                    groupNode.Nodes.Add(fileNode);
                }
                groupNode.Checked = groupNode.Nodes.Cast<TreeNode>().Any(n => n.Checked);
                _tree.Nodes.Add(groupNode);
            }
            _tree.ExpandAll();
            if (_tree.Nodes.Count > 0)
                _tree.Nodes[0].EnsureVisible();
        }
        finally
        {
            _tree.EndUpdate();
            _suppressCheckEvents = false;
        }

        _treeEmptyLabel.Text = groups.Count == 0 ? "No SimBrief files found." : string.Empty;
        _treeEmptyLabel.Visible = groups.Count == 0;
        _deleteButton.Enabled = !_settingsFileMissing && AnyFileNodeChecked();
    }

    /// <summary>
    /// Re-applies stale pre-checks when the policy changes without rescanning.
    /// Nodes the user checked or unchecked by hand keep their state — a policy
    /// tweak must never silently override a deliberate selection.
    /// </summary>
    private void RefreshTreeCheckStates()
    {
        if (_tree.Nodes.Count == 0)
            return;
        var policy = CurrentPolicy;
        var nowUtc = DateTime.UtcNow;
        _suppressCheckEvents = true;
        try
        {
            foreach (TreeNode groupNode in _tree.Nodes)
            {
                foreach (TreeNode fileNode in groupNode.Nodes)
                {
                    if (!_userTouchedNodes.Contains(fileNode) && fileNode.Tag is ScannedFile file)
                        fileNode.Checked = Classifier.IsStale(file, policy, nowUtc);
                }
                groupNode.Checked = groupNode.Nodes.Cast<TreeNode>().Any(n => n.Checked);
            }
        }
        finally
        {
            _suppressCheckEvents = false;
        }
        _deleteButton.Enabled = !_settingsFileMissing && AnyFileNodeChecked();
    }

    private static string FormatGroupLabel(FlightGroup group)
    {
        var count = group.Files.Count;
        var fileWord = count == 1 ? "file" : "files";
        var newest = group.NewestModifiedUtc.ToLocalTime().ToString("d MMM yyyy");
        return $"{group.RouteToken} — {count} {fileWord} — newest {newest}";
    }

    private static string FormatFileLabel(ScannedFile file, DateTime nowUtc)
    {
        var folderName = Path.GetFileName(file.Target.Folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var relativeish = string.IsNullOrEmpty(folderName) ? file.FileName : $"{folderName}\\{file.FileName}";
        var days = (int)Math.Floor((nowUtc - file.ModifiedUtc).TotalDays);
        var age = days <= 0 ? "today" : days == 1 ? "1 day old" : $"{days} days old";
        return $"{relativeish} — {age}";
    }

    // ------------------------------------------------------------------ tree check cascade

    private void OnTreeAfterCheck(object? sender, TreeViewEventArgs e)
    {
        if (_suppressCheckEvents || e.Node is null)
            return;
        _suppressCheckEvents = true;
        try
        {
            if (e.Node.Level == 0)
            {
                foreach (TreeNode child in e.Node.Nodes)
                {
                    child.Checked = e.Node.Checked;
                    _userTouchedNodes.Add(child); // group toggle is a deliberate choice for all its files
                }
            }
            else if (e.Node.Parent is TreeNode parent)
            {
                _userTouchedNodes.Add(e.Node);
                parent.Checked = parent.Nodes.Cast<TreeNode>().Any(n => n.Checked);
            }
        }
        finally
        {
            _suppressCheckEvents = false;
        }
        _deleteButton.Enabled = !_settingsFileMissing && !_busy && AnyFileNodeChecked();
    }

    private bool AnyFileNodeChecked() => CheckedFiles().Any();

    private IEnumerable<ScannedFile> CheckedFiles()
    {
        foreach (TreeNode groupNode in _tree.Nodes)
            foreach (TreeNode fileNode in groupNode.Nodes)
                if (fileNode.Checked && fileNode.Tag is ScannedFile file)
                    yield return file;
    }

    // ------------------------------------------------------------------ manual delete

    private async Task DeleteSelectedAsync()
    {
        var files = CheckedFiles().ToList();
        if (files.Count == 0)
            return;

        _statusLabel.Text = $"Recycling {files.Count} file(s)…";
        var outcome = await Task.Run(() => _purger.Recycle(files));
        if (IsDisposed)
            return;

        var flights = outcome.Recycled.Select(f => f.RouteToken).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var message = $"Recycled {outcome.Recycled.Count} file(s) from {flights} flight(s).";
        if (outcome.Failures.Count > 0)
        {
            message += $"\n{outcome.Failures.Count} file(s) could not be recycled — see the warnings panel.";
            ShowWarnings(outcome.Failures.Select(f => $"Failed to recycle {f.File.FullPath}: {f.Error}"));
        }
        MessageBox.Show(this, message, "Route Cleaner", MessageBoxButtons.OK, MessageBoxIcon.Information);

        await ScanAsync(); // refresh the view after deleting
    }

    // ------------------------------------------------------------------ auto purge

    private async Task PurgeNowAsync()
    {
        _statusLabel.Text = "Scanning…";
        var result = await RunScanAsync();
        if (IsDisposed)
            return;

        var policy = CurrentPolicy;
        var nowUtc = DateTime.UtcNow;
        var groups = Classifier.GroupByFlight(result.Report.Files);
        var stale = result.Report.Files.Where(f => Classifier.IsStale(f, policy, nowUtc)).ToList();
        var staleFlights = groups.Count(g => g.Files.Any(f => Classifier.IsStale(f, policy, nowUtc)));
        var kept = result.Report.Files.Count - stale.Count;

        ShowWarnings([.. result.Settings.Warnings, .. result.Report.Warnings]);
        UpdateStatus(result.Report);

        if (stale.Count == 0)
        {
            AppendAutoSummary($"Nothing to remove — 0 files stale, {result.Report.Files.Count} kept.");
            return;
        }

        // Confirmation rules: always confirm a complete clean; on an N-days policy,
        // confirm only when the newest flight itself would be wiped out.
        if (policy.MaxAgeDays is null)
        {
            var answer = MessageBox.Show(this,
                $"This will remove ALL {stale.Count} files from {staleFlights} flights, including the newest. Continue?",
                "Route Cleaner", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                AppendAutoSummary("Purge cancelled.");
                return;
            }
        }
        else
        {
            var newestGroup = groups.FirstOrDefault(); // groups are ordered newest first
            var newestWouldGo = newestGroup is not null
                && newestGroup.Files.All(f => Classifier.IsStale(f, policy, nowUtc));
            if (newestWouldGo)
            {
                var answer = MessageBox.Show(this,
                    $"This will remove your newest flight ({newestGroup!.RouteToken}) along with {stale.Count} file(s) in total. Continue?",
                    "Route Cleaner", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes)
                {
                    AppendAutoSummary("Purge cancelled.");
                    return;
                }
            }
        }

        _statusLabel.Text = $"Recycling {stale.Count} file(s)…";
        var outcome = await Task.Run(() => _purger.Recycle(stale));
        if (IsDisposed)
            return;

        var removedFlights = outcome.Recycled.Select(f => f.RouteToken).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var line = $"Removed {outcome.Recycled.Count} files from {removedFlights} flights, {kept} kept.";
        if (outcome.Failures.Count > 0)
        {
            line += $" {outcome.Failures.Count} failed.";
            ShowWarnings(outcome.Failures.Select(f => $"Failed to recycle {f.File.FullPath}: {f.Error}"));
        }
        AppendAutoSummary(line);
        _statusLabel.Text = line;

        // Keep the manual tree in sync if it had results.
        if (_tree.Nodes.Count > 0)
            await ScanAsync();
    }

    private void AppendAutoSummary(string line)
    {
        var stamp = DateTime.Now.ToString("HH:mm:ss");
        _autoSummary.AppendText($"[{stamp}] {line}{Environment.NewLine}");
    }

    // ------------------------------------------------------------------ warnings + status

    private void ShowWarnings(IEnumerable<string> warnings)
    {
        var items = warnings.Where(w => !string.IsNullOrWhiteSpace(w)).ToArray();
        _warningsList.Items.Clear();
        _warningsList.Items.AddRange(items);
        _warningsBox.Visible = items.Length > 0;
    }

    private void UpdateStatus(ScanReport report)
    {
        var policy = CurrentPolicy;
        var nowUtc = DateTime.UtcNow;
        var found = report.Files.Count;
        var stale = report.Files.Count(f => Classifier.IsStale(f, policy, nowUtc));
        _statusLabel.Text = $"Files found: {found}   Stale: {stale}   Kept: {found - stale}";
    }
}
