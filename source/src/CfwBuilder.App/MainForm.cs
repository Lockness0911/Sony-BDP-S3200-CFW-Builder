using CfwBuilder;

namespace CfwBuilder.App;

internal sealed class MainForm : Form
{
    private readonly TextBox _zipBox = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly TextBox _workBox = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly TextBox _outputBox = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly TextBox _keyBox = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly ListView _components = new() { View = View.Details, FullRowSelect = true, GridLines = true, Dock = DockStyle.Fill };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f) };
    private readonly Label _status = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Style = ProgressBarStyle.Continuous };
    private readonly Button _run = new() { Text = "Build firmware", AutoSize = true };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true, Enabled = false };
    private readonly Button _openLog = new() { Text = "Open log", AutoSize = true, Enabled = false };
    private readonly Button _openOutput = new() { Text = "Open output folder", AutoSize = true, Enabled = false };
    private readonly Button _export = new() { Text = "Export source and licences", AutoSize = true };
    private readonly Button _licences = new() { Text = "View licences", AutoSize = true };
    private CancellationTokenSource? _runCancellation;
    private string? _logPath;
    private string? _runDirectory;

    public MainForm()
    {
        Text = BuilderIdentity.Product + " " + BuilderIdentity.Version;
        ClientSize = new Size(1040, 820);
        MinimumSize = new Size(920, 700);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        BackColor = Color.FromArgb(244, 245, 247);

        _workBox.Text = BuilderIdentity.DefaultWorkingDirectory();
        _outputBox.Text = BuilderIdentity.DefaultOutputDirectory();
        _status.Text = "Ready. Choose the official Sony update and the firmware key file, then build firmware.";
        _log.Text = PipelineDescription();

        _components.Columns.Add("Component", 200);
        _components.Columns.Add("Status", 110);
        _components.Columns.Add("Licence", 160);
        _components.Columns.Add("Why", 400);
        _components.Resize += (_, _) => FitComponentColumns();
        var licences = ComponentResources.Describe().ToDictionary(item => item.FileName, item => item.LicenceId, StringComparer.OrdinalIgnoreCase);
        foreach (var component in ComponentCatalog.All)
        {
            var item = new ListViewItem(component.DisplayName);
            item.SubItems.Add(component.StatusLabel);
            item.SubItems.Add(licences.TryGetValue(component.FileName, out var licence) ? licence : "—");
            item.SubItems.Add(component.Reason);
            _components.Items.Add(item);
        }

        _run.Click += async (_, _) => await RunPipelineAsync();
        _cancel.Click += (_, _) => _runCancellation?.Cancel();
        _openLog.Click += (_, _) => OpenPath(_logPath);
        _openOutput.Click += (_, _) => OpenPath(_runDirectory);
        _export.Click += (_, _) => ExportSource();
        _licences.Click += (_, _) => new LicenceForm().ShowDialog(this);
        StyleButton(_run, primary: true);
        foreach (var button in new[] { _cancel, _openLog, _openOutput, _export, _licences })
            StyleButton(button, primary: false);

        Controls.Add(BuildBody());
        Controls.Add(BuildHeader());
    }

    private static void StyleButton(Button button, bool primary)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.FlatAppearance.BorderSize = 1;
        button.Margin = new Padding(0, 0, 8, 0);
        button.Tag = primary;
        ApplyButtonColours(button);
        button.EnabledChanged += (_, _) => ApplyButtonColours(button);
    }

    private static void ApplyButtonColours(Button button)
    {
        var primary = button.Tag is true;
        if (!button.Enabled)
        {
            button.BackColor = Color.FromArgb(226, 229, 234);
            button.ForeColor = Color.FromArgb(70, 78, 88);
            button.FlatAppearance.BorderColor = Color.FromArgb(196, 202, 210);
            return;
        }

        if (primary)
        {
            button.BackColor = Color.FromArgb(27, 74, 130);
            button.ForeColor = Color.White;
            button.FlatAppearance.BorderColor = Color.FromArgb(18, 52, 96);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(36, 96, 168);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(18, 52, 96);
            return;
        }

        button.BackColor = Color.White;
        button.ForeColor = Color.FromArgb(27, 40, 56);
        button.FlatAppearance.BorderColor = Color.FromArgb(150, 162, 176);
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 238, 246);
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(214, 222, 232);
    }

    private Control BuildHeader()
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.FromArgb(27, 40, 56),
            Padding = new Padding(16, 12, 16, 14),
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var title = new Label
        {
            Text = BuilderIdentity.Product,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
        };
        var identity = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(214, 222, 232),
            Margin = new Padding(0, 8, 0, 0),
            Text =
                "Developer: " + BuilderIdentity.Developer + "    Builder " + BuilderIdentity.Version + Environment.NewLine +
                "Supported model: " + BuilderIdentity.PlayerModel + " only    Official input: " + BuilderIdentity.OfficialInput + Environment.NewLine +
                "Firmware target: " + BuilderIdentity.CfwName + " " + BuilderIdentity.FirmwareTarget +
                "    Homebrew " + BuilderIdentity.HomebrewVersion + ", " + BuilderIdentity.HomebrewBuild,
        };
        var warning = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(255, 214, 153),
            Margin = new Padding(0, 8, 0, 0),
            Text = BuilderIdentity.Warning,
        };
        var openSony = new Button
        {
            Text = "Open Sony download page",
            AutoSize = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Margin = new Padding(16, 0, 0, 0),
        };
        StyleButton(openSony, primary: false);
        openSony.Click += (_, _) => OpenPath(OfficialFirmware.DownloadPage);
        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(openSony, 1, 0);
        layout.Controls.Add(identity, 0, 1);
        layout.SetColumnSpan(identity, 2);
        layout.Controls.Add(warning, 0, 2);
        layout.SetColumnSpan(warning, 2);
        header.Controls.Add(layout);
        header.Resize += (_, _) =>
        {
            var width = Math.Max(280, header.ClientSize.Width - header.Padding.Horizontal);
            title.MaximumSize = new Size(Math.Max(180, width - openSony.Width - 16), 0);
            identity.MaximumSize = new Size(width, 0);
            warning.MaximumSize = new Size(width, 0);
        };
        return header;
    }

    private Control BuildBody()
    {
        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(16, 12, 16, 12),
        };
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 58));

        var paths = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
        paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        paths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        AddPathRow(paths, 0, "Official firmware", _zipBox, BrowseZip);
        AddPathRow(paths, 1, "Working folder", _workBox, () => BrowseFolder(_workBox));
        AddPathRow(paths, 2, "Output folder", _outputBox, () => BrowseFolder(_outputBox));
        AddPathRow(paths, 3, "Firmware key", _keyBox, BrowseKey);
        var hint = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(900, 0),
            Margin = new Padding(0, 6, 0, 0),
            Text = OfficialFirmware.ObtainInstructions + Environment.NewLine + Environment.NewLine + FirmwareKeyExplanation,
        };
        paths.Controls.Add(hint, 0, 4);
        paths.SetColumnSpan(hint, 3);
        paths.Resize += (_, _) => hint.MaximumSize = new Size(Math.Max(280, paths.ClientSize.Width), 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
        };
        actions.Controls.Add(_run);
        actions.Controls.Add(_cancel);
        actions.Controls.Add(_openLog);
        actions.Controls.Add(_openOutput);
        actions.Controls.Add(_export);
        actions.Controls.Add(_licences);
        _status.Height = 28;
        _progress.Height = 18;
        _progress.Margin = new Padding(0, 4, 0, 0);
        var actionBlock = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 4),
        };
        actionBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        actionBlock.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        actionBlock.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        actionBlock.Controls.Add(actions, 0, 0);
        actionBlock.Controls.Add(_status, 0, 1);
        actionBlock.Controls.Add(_progress, 0, 2);

        var componentHeader = new Label { Text = "Approved components for M19.R.0241", Dock = DockStyle.Top, Height = 22, Font = new Font(Font, FontStyle.Bold) };
        var componentPanel = new Panel { Dock = DockStyle.Fill };
        componentPanel.Controls.Add(_components);
        componentPanel.Controls.Add(componentHeader);

        var logHeader = new Label { Text = "Build log", Dock = DockStyle.Top, Height = 22, Font = new Font(Font, FontStyle.Bold) };
        var logPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };
        logPanel.Controls.Add(_log);
        logPanel.Controls.Add(logHeader);

        body.Controls.Add(paths, 0, 0);
        body.Controls.Add(actionBlock, 0, 1);
        body.Controls.Add(componentPanel, 0, 2);
        body.Controls.Add(logPanel, 0, 3);
        return body;
    }

    private static void AddPathRow(TableLayoutPanel grid, int row, string label, TextBox box, Action browse)
    {
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 0) }, 0, row);
        box.Margin = new Padding(0, 4, 8, 0);
        grid.Controls.Add(box, 1, row);
        var button = new Button { Text = "Browse", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        button.Click += (_, _) => browse();
        grid.Controls.Add(button, 2, row);
    }

    private void BrowseKey()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Authorised firmware key resource",
            Filter = "Key resource|*.ukf;*.txt;*.*|All files|*.*",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _keyBox.Text = dialog.FileName;
    }

    private void BrowseZip()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Official Sony UPDATE_M19R0181.zip",
            Filter = "Sony update zip|*.zip|All files|*.*",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _zipBox.Text = dialog.FileName;
    }

    private void ExportSource()
    {
        using var dialog = new FolderBrowserDialog
        {
            UseDescriptionForTitle = true,
            Description = "Folder for source and licence notices",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            var count = SourceExport.Write(dialog.SelectedPath, HostRuntime.BundleDirectory());
            _status.Text = "Exported " + count + " source and licence files. This folder is not the firmware package.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, BuilderIdentity.Product, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void BrowseFolder(TextBox target)
    {
        using var dialog = new FolderBrowserDialog { UseDescriptionForTitle = true, Description = "Choose a folder" };
        if (Directory.Exists(target.Text))
            dialog.SelectedPath = target.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK)
            target.Text = dialog.SelectedPath;
    }

    private async Task RunPipelineAsync()
    {
        _run.Enabled = false;
        _cancel.Enabled = true;
        _openLog.Enabled = false;
        _progress.Style = ProgressBarStyle.Marquee;
        SetStatus("Building the M19.R.0241 firmware package.", Color.FromArgb(27, 74, 130));
        _log.Clear();
        _runCancellation = new CancellationTokenSource();
        var request = new BuildRequest
        {
            OfficialFirmwareZip = _zipBox.Text.Trim(),
            WorkingDirectory = _workBox.Text.Trim(),
            OutputDirectory = _outputBox.Text.Trim(),
            ComponentsDirectory = Headless.DefaultComponentsDirectory(),
            FirmwareKeyPath = _keyBox.Text.Trim(),
        };
        var shown = new HashSet<string>(StringComparer.Ordinal);
        var progress = new Progress<BuildProgress>(update =>
        {
            var concise = ConciseProgress(update.StageId);
            if (shown.Add(concise))
                _log.AppendText(concise + Environment.NewLine);
            SetStatus(concise, Color.FromArgb(27, 74, 130));
        });

        BuildReport report;
        try
        {
            report = await Task.Run(() => new BuildPipeline().Run(request, progress, _runCancellation.Token));
        }
        catch (Exception ex)
        {
            report = new BuildReport
            {
                Outcome = BuildOutcome.Failed,
                Summary = "The build stopped. " + ex.Message,
                InstallablePackageProduced = false,
                Stages = Array.Empty<StageResult>(),
            };
        }
        finally
        {
            _runCancellation.Dispose();
            _runCancellation = null;
            _run.Enabled = true;
            _cancel.Enabled = false;
            _progress.Style = ProgressBarStyle.Continuous;
        }

        _logPath = report.LogPath;
        _runDirectory = report.RunDirectory;
        _openLog.Enabled = File.Exists(_logPath);
        _openOutput.Enabled = Directory.Exists(_runDirectory);
        var finished = report.InstallablePackageProduced
            ? "M19.R.0241 production package written and verified. The Builder creates the firmware update package; installation is performed manually by the user. The full record is in the log."
            : "No firmware package was produced. The full record is in the log.";
        _log.AppendText(finished + Environment.NewLine);
        if (report.InstallablePackageProduced && report.Outcome == BuildOutcome.PackageVerified)
        {
            _progress.Value = 100;
            SetStatus(finished, Color.FromArgb(20, 110, 50));
        }
        else if (report.Outcome == BuildOutcome.Cancelled)
        {
            _progress.Value = 0;
            SetStatus("The build was cancelled. The full record is in the log.", Color.FromArgb(70, 70, 70));
        }
        else
        {
            _progress.Value = 0;
            SetStatus(finished, Color.FromArgb(140, 32, 32));
        }
    }

    private void FitComponentColumns()
    {
        if (_components.Columns.Count < 4 || _components.ClientSize.Width < 80)
            return;
        _components.Columns[0].AutoResize(ColumnHeaderAutoResizeStyle.ColumnContent);
        _components.Columns[1].AutoResize(ColumnHeaderAutoResizeStyle.HeaderSize);
        _components.Columns[2].AutoResize(ColumnHeaderAutoResizeStyle.ColumnContent);
        var used = _components.Columns[0].Width + _components.Columns[1].Width + _components.Columns[2].Width;
        var remaining = _components.ClientSize.Width - used - SystemInformation.VerticalScrollBarWidth - 6;
        _components.Columns[3].Width = Math.Max(180, remaining);
    }

    private static string ConciseProgress(string stageId)
    {
        return stageId switch
        {
            "prepare" => "Preparing folders.",
            "verify-firmware" => "Checking the official Sony update.",
            "firmware-key" => "Checking the firmware key file.",
            "verify-components" => "Checking the approved components.",
            "stage-components" => "Staging the approved components.",
            "package-update" => "Building the M19.R.0241 package.",
            "cancelled" => "The build was cancelled.",
            _ => "The build stopped.",
        };
    }

    private void SetStatus(string text, Color color)
    {
        _status.Text = text;
        _status.ForeColor = color;
    }

    private static void OpenPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, BuilderIdentity.Product, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private const string FirmwareKeyExplanation =
        "A compatible firmware key file (keys.ukf) is required and must be supplied separately by the user. The Builder does not include or download this file. See the documentation for further information.";

    private static string PipelineDescription()
    {
        return string.Join(Environment.NewLine, new[]
        {
            "Build firmware",
            "1. Prepare folders outside the private development directory",
            "2. Verify the official M19.R.0181 update",
            "3. " + FirmwareKeyExplanation,
            "4. Check the approved components embedded in the Builder",
            "5. Decrypt the official firmware and rebuild its root filesystem",
            "6. Install the public DirectFB core. The session paths link to the stock MediaTek modules from that firmware",
            "7. Write container version M19.R.0241, set the internal player revision to 0241, and verify the encrypted package",
            "",
            "Build firmware reports success only after UPDATE_M19R0241.zip has been written and verified.",
            "The Builder does not install the package.",
        });
    }
}

internal sealed class LicenceForm : Form
{
    public LicenceForm()
    {
        Text = "Component licences";
        ClientSize = new Size(920, 640);
        MinimumSize = new Size(720, 480);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10f);
        BackColor = Color.FromArgb(244, 245, 247);
        var notice = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            MaximumSize = new Size(880, 0),
            Padding = new Padding(12, 10, 12, 10),
            Text = "These are the licences for the approved components and the bundled tools.",
        };
        var list = new ListBox
        {
            Dock = DockStyle.Left,
            Width = 320,
            IntegralHeight = false,
            Font = new Font("Segoe UI", 10f),
            HorizontalScrollbar = true,
        };
        var text = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            Font = new Font("Segoe UI", 11f),
            DetectUrls = false,
            WordWrap = true,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            HideSelection = false,
        };
        var documents = new List<(string Name, string Body)>();
        foreach (var file in CfwBuilder.Filesystem.DistributionFiles.Load())
        {
            var relative = file.RelativePath.Replace('\\', '/');
            if (!relative.Contains("Licences/", StringComparison.OrdinalIgnoreCase))
                continue;
            var fileName = Path.GetFileName(relative);
            documents.Add((FriendlyLicenceName(fileName), DisplayLicence(System.Text.Encoding.UTF8.GetString(file.Bytes))));
        }

        var bundle = HostRuntime.BundleDirectory();
        AddRuntime(documents, "Python Software Foundation Licence", Path.Combine(bundle, "runtime", "python", "LICENSE.txt"));
        AddRuntime(documents, "Apache Licence 2.0 (OpenSSL)", Path.Combine(bundle, "runtime", "openssl", "LICENSE.txt"));
        foreach (var document in documents)
            list.Items.Add(document.Name);
        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0)
                return;
            text.Text = documents[list.SelectedIndex].Body;
            text.Font = new Font("Segoe UI", 11f);
            text.Select(0, 0);
            text.ScrollToCaret();
        };
        Resize += (_, _) => notice.MaximumSize = new Size(Math.Max(240, ClientSize.Width - 24), 0);
        if (list.Items.Count > 0)
            list.SelectedIndex = 0;
        var reader = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 16), BackColor = Color.White };
        reader.Controls.Add(text);
        Controls.Add(reader);
        Controls.Add(list);
        Controls.Add(notice);
    }

    private static void AddRuntime(List<(string Name, string Body)> documents, string name, string path)
    {
        if (File.Exists(path))
            documents.Add((name, DisplayLicence(File.ReadAllText(path))));
    }

    private static string FriendlyLicenceName(string fileName)
    {
        return fileName switch
        {
            "LSL-1.0.txt" => "Lockness01 Software Licence 1.0",
            "GPL-2.0.txt" => "GNU General Public Licence, version 2",
            "LGPL-2.1.txt" => "GNU Lesser General Public Licence, version 2.1",
            "DOOM-1.9-SHAREWARE.txt" => "Doom 1.9 shareware terms",
            _ => Path.GetFileNameWithoutExtension(fileName).Replace('-', ' '),
        };
    }

    private static string DisplayLicence(string text)
    {
        if (text.Length > 0 && text[0] == '\uFEFF')
            text = text[1..];
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Replace("\n", "\r\n", StringComparison.Ordinal);
    }
}
