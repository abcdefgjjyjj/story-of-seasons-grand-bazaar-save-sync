using System.Diagnostics;
using static GrandBazaarSync.Localization;

namespace GrandBazaarSync;

internal sealed class MainForm : Form
{
    private static readonly Color Ink = Color.FromArgb(25, 37, 31);
    private static readonly Color Green = Color.FromArgb(27, 94, 68);
    private static readonly Color Paper = Color.FromArgb(247, 249, 245);
    private static readonly Color Muted = Color.FromArgb(76, 94, 85);
    private static readonly string BackupRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GrandBazaarSync", "Backups");

    private readonly ComboBox pcProfiles = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox consoleProfiles = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, DisplayMember = "Label" };
    private readonly RadioButton toPc = new() { Checked = true, AutoSize = true };
    private readonly RadioButton toSwitch = new() { AutoSize = true };
    private readonly ComboBox languages = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 115, Margin = new Padding(0) };
    private readonly DataGridView grid = new() { Dock = DockStyle.Fill, ReadOnly = false, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false, BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowTemplate = { Height = 37 } };
    private readonly Label status = new() { Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft, ForeColor = Muted, AutoEllipsis = true };
    private readonly Button rescan = MakeButton(primary: true);
    private readonly Button apply = MakeButton(primary: true);
    private readonly Button select = MakeButton();
    private readonly Button usb = MakeButton();
    private readonly Button backup = MakeButton();
    private readonly Dictionary<Control, string> captions = new();
    private string statusKey = "UsbHelp";
    private object?[] statusArgs = [];
    private ScanResult? plan;
    private bool busy;

    internal MainForm()
    {
        if (System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) is { } applicationIcon)
            Icon = applicationIcon;
        MinimumSize = new Size(760, 570);
        ClientSize = new Size(900, 648);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 10);
        ForeColor = Ink;
        BackColor = Paper;
        AutoScaleMode = AutoScaleMode.Dpi;

        var page = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(27, 20, 27, 17), ColumnCount = 1, RowCount = 7 };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(page);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 217));
        header.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.Controls.Add(Bind(new Label { Dock = DockStyle.Fill, Font = new Font(Font.FontFamily, 22, FontStyle.Bold) }, "GameTitle"), 0, 0);
        var subtitle = Bind(new Label { Dock = DockStyle.Fill, ForeColor = Muted }, "Subtitle");
        header.Controls.Add(subtitle, 0, 1);
        header.SetColumnSpan(subtitle, 2);
        var languagePicker = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 8, 0, 0) };
        languagePicker.Controls.Add(languages);
        languagePicker.Controls.Add(Bind(new Label { AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 5, 8, 0) }, "Language"));
        languages.Items.AddRange(Languages.ToArray());
        languages.SelectedItem = Current;
        languages.SelectionChangeCommitted += (_, _) => ChangeLanguage();
        header.Controls.Add(languagePicker, 1, 0);
        page.Controls.Add(header, 0, 0);

        var pcBrowse = Bind(MakeButton(), "ChooseFolder");
        pcBrowse.Click += (_, _) => Browse(pc: true);
        page.Controls.Add(ProfileRow("PcSaves", pcProfiles, pcBrowse), 0, 1);
        var switchBrowse = Bind(MakeButton(), "ChooseLocal");
        switchBrowse.Click += (_, _) => Browse(pc: false);
        page.Controls.Add(ProfileRow("SwitchSaves", consoleProfiles, Bind(usb, "DetectUsb"), switchBrowse), 0, 2);

        var direction = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 11, 0, 0) };
        direction.Controls.AddRange([Bind(toPc, "ToPc"), Bind(toSwitch, "ToSwitch"), Bind(rescan, "Compare")]);
        toSwitch.Margin = new Padding(14, 3, 20, 0);
        page.Controls.Add(direction, 0, 3);

        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(232, 239, 234), ForeColor = Ink,
            Font = new Font(Font, FontStyle.Bold), Padding = new Padding(6, 0, 0, 0) };
        grid.ColumnHeadersHeight = 38;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Ink, SelectionBackColor = Color.FromArgb(220, 239, 228),
            SelectionForeColor = Ink, Padding = new Padding(6, 0, 0, 0) };
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 251, 249);
        grid.GridColor = Color.FromArgb(226, 235, 228);
        grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "ColSelect", FillWeight = 13, MinimumWidth = 62, SortMode = DataGridViewColumnSortMode.NotSortable });
        foreach (var (key, weight) in new[] { ("ColSlot", 20), ("ColPc", 22), ("ColSwitch", 22), ("ColPreview", 40) })
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = key, FillWeight = weight, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.CurrentCellDirtyStateChanged += (_, _) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        grid.CellValueChanged += (_, _) => UpdateActions();
        page.Controls.Add(grid, 0, 4);
        page.Controls.Add(status, 0, 5);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.AddRange([Bind(apply, "SyncSelected"), Bind(select, "SelectDifferences"), Bind(backup, "OpenBackups")]);
        page.Controls.Add(actions, 0, 6);

        usb.Click += async (_, _) => await Run(async () =>
        {
            var profiles = await Task.Run(SwitchMtp.Discover);
            consoleProfiles.Items.Clear();
            consoleProfiles.Items.AddRange(profiles);
            if (profiles.Length == 1) consoleProfiles.SelectedIndex = 0;
            ShowStatus(profiles.Length == 1 ? "UsbFound" : "ChooseUser");
        });
        rescan.Click += async (_, _) => await Run(async () =>
        {
            var pc = new FolderEndpoint((string)pcProfiles.SelectedItem!, true);
            var console = (ISaveEndpoint)consoleProfiles.SelectedItem!;
            if (pc.Label.Equals(console.Label, StringComparison.OrdinalIgnoreCase)) throw new IOException(T("DifferentFolders"));
            plan = await Task.Run(() => ScanResult.Scan(pc, console));
            RenderPlan();
        });
        apply.Click += async (_, _) => await Apply();
        select.Click += (_, _) =>
        {
            foreach (DataGridViewRow row in grid.Rows)
                if (!row.Cells[0].ReadOnly) row.Cells[0].Value = true;
        };
        backup.Click += (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(BackupRoot);
                Process.Start(new ProcessStartInfo(BackupRoot) { UseShellExecute = true });
            }
            catch (Exception error) { ShowError(error.Message); }
        };
        pcProfiles.SelectedIndexChanged += (_, _) => ClearPlan();
        consoleProfiles.SelectedIndexChanged += (_, _) => ClearPlan();
        toPc.CheckedChanged += (_, _) => RenderPlan();
        FormClosing += (_, eventArgs) => { if (busy) eventArgs.Cancel = true; };

        var pcRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "STORY OF SEASONS Grand Bazaar");
        if (Directory.Exists(pcRoot))
        {
            foreach (var folder in Directory.EnumerateDirectories(pcRoot).Where(path => Directory.EnumerateFiles(path, "Save*.sav").Any()))
                pcProfiles.Items.Add(folder);
            if (pcProfiles.Items.Count == 1) pcProfiles.SelectedIndex = 0;
        }
        ApplyLanguage();
        UpdateActions();
    }

    private TControl Bind<TControl>(TControl control, string key) where TControl : Control
    {
        captions.Add(control, key);
        return control;
    }

    private void ChangeLanguage()
    {
        if (languages.SelectedItem is not Language language || language == Current) return;
        try { SelectLanguage(language); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            languages.SelectedItem = Current;
            ShowError(T("PreferenceFailed", error.Message));
            return;
        }
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        SuspendLayout();
        try
        {
            Text = $"{T("AppTitle")} {typeof(MainForm).Assembly.GetName().Version?.ToString(3)}";
            foreach (var (control, key) in captions) control.Text = T(key);
            foreach (DataGridViewColumn column in grid.Columns) column.HeaderText = T(column.Name);
            languages.AccessibleName = T("Language");
            pcProfiles.AccessibleName = T("PcSaves");
            consoleProfiles.AccessibleName = T("SwitchSaves");
            if (plan != null) RenderPlan(preserveSelection: true);
            else status.Text = T(statusKey, statusArgs);
        }
        finally { ResumeLayout(performLayout: true); }
    }

    private void ShowStatus(string key, params object?[] args)
    {
        statusKey = key;
        statusArgs = args;
        status.Text = T(key, args);
    }

    private void ShowError(string message)
    {
        ShowStatus("OperationFailed");
        status.Text = message.Split('\n')[0];
        MessageBox.Show(this, message, T("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private static Button MakeButton(bool primary = false) => new()
    {
        AutoSize = true, MinimumSize = new Size(94, 33), Padding = new Padding(8, 0, 8, 0),
        FlatStyle = FlatStyle.Flat, BackColor = primary ? Green : Color.White, ForeColor = primary ? Color.White : Ink,
        FlatAppearance = { BorderColor = primary ? Green : Color.FromArgb(161, 179, 167) }, UseVisualStyleBackColor = false,
    };

    private Control ProfileRow(string title, ComboBox input, params Button[] buttons)
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 + buttons.Length, RowCount = 1, Margin = Padding.Empty };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.Controls.Add(Bind(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, title), 0, 0);
        input.Margin = new Padding(0, 7, 8, 0);
        row.Controls.Add(input, 1, 0);
        for (int i = 0; i < buttons.Length; i++)
        {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.Controls.Add(buttons[i], i + 2, 0);
        }
        return row;
    }

    private void Browse(bool pc)
    {
        using var dialog = new FolderBrowserDialog { Description = T(pc ? "ChoosePcDescription" : "ChooseSwitchDescription"),
            UseDescriptionForTitle = true, ShowNewFolderButton = false };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (pc)
        {
            if (!pcProfiles.Items.Contains(dialog.SelectedPath)) pcProfiles.Items.Add(dialog.SelectedPath);
            pcProfiles.SelectedItem = dialog.SelectedPath;
        }
        else
        {
            var folder = new FolderEndpoint(dialog.SelectedPath, false);
            consoleProfiles.Items.Add(folder);
            consoleProfiles.SelectedItem = folder;
        }
        ShowStatus("ChooseDirection");
    }

    private void ClearPlan()
    {
        plan = null;
        grid.Rows.Clear();
        UpdateActions();
    }

    private void RenderPlan(bool preserveSelection = false)
    {
        grid.EndEdit();
        var selected = preserveSelection ? grid.Rows.Cast<DataGridViewRow>()
            .Where(row => row.Tag is int && row.Cells[0].Value is true)
            .Select(row => (int)row.Tag!).ToHashSet() : null;
        grid.Rows.Clear();
        if (plan == null) { UpdateActions(); return; }
        var source = toPc.Checked ? plan.SwitchFiles : plan.PcFiles;
        var target = toPc.Checked ? plan.PcFiles : plan.SwitchFiles;
        int differences = 0;
        foreach (int slot in plan.Slots)
        {
            bool hasTarget = ScanResult.Pair(slot).Any(target.Files.ContainsKey);
            bool same = plan.Same(slot);
            bool eligible = !same && source.Complete(slot);
            if (eligible) differences++;
            string action = T(same ? "Matching" : eligible ? (hasTarget ? "Replace" : "Add") : "IncompleteSource");
            int index = grid.Rows.Add(eligible && (selected?.Contains(slot) ?? !hasTarget), SlotLabel(slot),
                Presence(plan.PcFiles, slot), Presence(plan.SwitchFiles, slot), action);
            grid.Rows[index].Cells[0].ReadOnly = !eligible;
            grid.Rows[index].Tag = slot;
            grid.Rows[index].Cells[4].Style.ForeColor = eligible ? Green : Muted;
        }
        grid.ClearSelection();
        ShowStatus("CompareSummary", grid.Rows.Count, differences);
        UpdateActions();
    }

    private static string SlotLabel(int slot) => slot == 0 ? T("SlotAuto") : T("SlotNumber", slot);

    private static string Presence(Snapshot files, int slot) => T(files.Complete(slot) ? "Present"
        : ScanResult.Pair(slot).Any(files.Files.ContainsKey) ? "Incomplete" : "Empty");

    private void UpdateActions()
    {
        rescan.Enabled = !busy && pcProfiles.SelectedItem != null && consoleProfiles.SelectedItem != null;
        apply.Enabled = !busy && plan != null && grid.Rows.Cast<DataGridViewRow>().Any(row => row.Cells[0].Value is true);
        select.Enabled = !busy && plan != null && grid.Rows.Cast<DataGridViewRow>().Any(row => !row.Cells[0].ReadOnly);
    }

    private async Task Apply()
    {
        if (plan is not { } selectedPlan) return;
        grid.EndEdit();
        int[] slots = grid.Rows.Cast<DataGridViewRow>().Where(row => row.Cells[0].Value is true).Select(row => (int)row.Tag!).ToArray();
        if (slots.Length == 0) return;
        if (ScanResult.PcGameRunning()) { ShowStatus("CloseGame"); return; }

        bool direction = toPc.Checked;
        var source = direction ? selectedPlan.Switch : selectedPlan.Pc;
        var target = direction ? selectedPlan.Pc : selectedPlan.Switch;
        var context = target is SwitchMtp ? "\n" + T("KeepConnected") : "";
        if (target is SwitchMtp && slots.SelectMany(ScanResult.Pair).Any(name =>
            selectedPlan.SwitchFiles.Files.ContainsKey(name) && !selectedPlan.SwitchFiles.SameFile(selectedPlan.PcFiles, name)))
            context += "\n" + T("WindowsReplace");
        var labels = string.Join(", ", slots.Select(SlotLabel));
        string message = T("ConfirmMessage", source.Label, target.Label, labels) + context;
        if (MessageBox.Show(this, message, T("ConfirmTitle"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) != DialogResult.OK) return;

        await Run(async () =>
        {
            if (ScanResult.PcGameRunning()) throw new IOException(T("GameRunning"));
            var folder = await Task.Run(() => selectedPlan.Apply(direction, slots, BackupRoot));
            ClearPlan();
            ShowStatus("SyncSuccess", slots.Length, Path.GetFileName(folder));
        }, target is SwitchMtp ? "WorkingSwitch" : "Working");
    }

    private async Task Run(Func<Task> action, string workingStatus = "Reading")
    {
        if (busy) return;
        busy = true;
        pcProfiles.Enabled = consoleProfiles.Enabled = usb.Enabled = toPc.Enabled = toSwitch.Enabled = grid.Enabled = languages.Enabled = false;
        foreach (var button in Controls.OfType<TableLayoutPanel>().SelectMany(page => page.Controls.OfType<TableLayoutPanel>()).SelectMany(row => row.Controls.OfType<Button>()))
            button.Enabled = false;
        UseWaitCursor = true;
        ShowStatus(workingStatus);
        UpdateActions();
        try { await action(); }
        catch (Exception error)
        {
            ClearPlan();
            ShowError(error.Message);
        }
        finally
        {
            busy = false;
            pcProfiles.Enabled = consoleProfiles.Enabled = usb.Enabled = toPc.Enabled = toSwitch.Enabled = grid.Enabled = languages.Enabled = true;
            foreach (var button in Controls.OfType<TableLayoutPanel>().SelectMany(page => page.Controls.OfType<TableLayoutPanel>()).SelectMany(row => row.Controls.OfType<Button>()))
                button.Enabled = true;
            UseWaitCursor = false;
            UpdateActions();
        }
    }
}
