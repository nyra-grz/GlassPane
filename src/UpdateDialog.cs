using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace GlassPane;

internal sealed class ModernProgressBar : Control
{
    private double _fraction;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Fraction
    {
        get => _fraction;
        set
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(_fraction - clamped) > 0.001)
            {
                _fraction = clamped;
                Invalidate();
            }
        }
    }

    public ModernProgressBar()
    {
        Height = 8;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint,
            true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.TopBarBg);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var bg = new SolidBrush(Theme.SurfaceBg))
        using (var path = Theme.CreateRoundedRect(rect, 4))
        {
            g.FillPath(bg, path);
        }

        int fillW = (int)Math.Round(Width * _fraction);
        if (fillW > 2)
        {
            var fillRect = new Rectangle(0, 0, fillW, Height - 1);
            using var accent = new SolidBrush(Theme.Accent);
            using var fillPath = Theme.CreateRoundedRect(fillRect, 4);
            g.FillPath(accent, fillPath);
        }
    }
}

internal sealed class UpdateDialog : Form
{
    private readonly UpdateInfo _update;
    private readonly Action _onInstallRestartRequested;
    private readonly ModernButton _installBtn;
    private readonly ModernButton _laterBtn;
    private readonly ModernProgressBar _progressBar;
    private readonly Label _statusLabel;

    private CancellationTokenSource? _downloadCts;
    private bool _isDownloading;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
            cp.ExStyle &= ~NativeMethods.WS_EX_APPWINDOW;
            return cp;
        }
    }

    public UpdateDialog(UpdateInfo update, Action onInstallRestartRequested)
    {
        _update = update;
        _onInstallRestartRequested = onInstallRestartRequested;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.TopBarBg;
        ForeColor = Theme.TextPrimary;
        Font = new Font("Segoe UI", 9.0f);
        ClientSize = new Size(460, 340);

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = Color.FromArgb(24, 28, 36),
            Padding = new Padding(18, 0, 14, 0)
        };
        header.MouseDown += DragHeader;

        var titleLabel = new Label
        {
            Text = $"Update verfügbar — GlassPane v{update.VersionString}",
            Font = new Font("Segoe UI Semibold", 10.3f),
            ForeColor = Theme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        titleLabel.MouseDown += DragHeader;
        header.Controls.Add(titleLabel);

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.TopBarBg
        };

        string sizeText = update.AssetSizeBytes > 0
            ? $" ({update.AssetSizeBytes / (1024.0 * 1024.0):0.0} MB)"
            : "";

        var summaryLabel = new Label
        {
            Text = $"Eine neue Version von GlassPane ist verfügbar{sizeText}.\nInstalliert: v{AutoUpdater.CurrentVersionString}  →  Neu: v{update.VersionString}\nMöchtest du das Update jetzt herunterladen und installieren?",
            ForeColor = Theme.TextPrimary,
            Font = new Font("Segoe UI", 9.0f),
            Location = new Point(22, 16),
            Size = new Size(416, 58)
        };
        body.Controls.Add(summaryLabel);

        var notesBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Theme.InputBg,
            ForeColor = Theme.TextMuted,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 8.6f),
            Location = new Point(22, 82),
            Size = new Size(416, 102),
            Text = update.ReleaseNotes.Replace("\r\n", "\n").Replace("\n", Environment.NewLine)
        };
        body.Controls.Add(notesBox);

        _progressBar = new ModernProgressBar
        {
            Location = new Point(22, 196),
            Size = new Size(416, 8),
            Visible = false
        };
        body.Controls.Add(_progressBar);

        _statusLabel = new Label
        {
            Text = "Gespeicherte Logins, Hotkeys und deine letzte URL bleiben erhalten.",
            ForeColor = Theme.TextMuted,
            Font = new Font("Segoe UI", 8.1f),
            Location = new Point(22, 210),
            Size = new Size(416, 20)
        };
        body.Controls.Add(_statusLabel);

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            BackColor = Color.FromArgb(24, 28, 36)
        };

        _installBtn = new ModernButton
        {
            Text = "Jetzt installieren",
            IsPrimary = true,
            Size = new Size(150, 34),
            Location = new Point(460 - 22 - 150, 12)
        };
        _installBtn.Click += async (_, _) => await StartDownloadAndInstallAsync();
        footer.Controls.Add(_installBtn);

        _laterBtn = new ModernButton
        {
            Text = "Später",
            Size = new Size(104, 34),
            Location = new Point(_installBtn.Left - 114, 12)
        };
        _laterBtn.Click += (_, _) =>
        {
            if (_isDownloading)
            {
                _downloadCts?.Cancel();
            }
            else
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };
        footer.Controls.Add(_laterBtn);

        Controls.Add(body);
        Controls.Add(header);
        Controls.Add(footer);

        Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.WindowBorder, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };
    }

    private void DragHeader(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ApplyModernWindowStyle(Handle);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _downloadCts?.Cancel();
        base.OnFormClosing(e);
    }

    private async Task StartDownloadAndInstallAsync()
    {
        if (_isDownloading) return;
        _isDownloading = true;
        _installBtn.Enabled = false;
        _laterBtn.Text = "Abbrechen";
        _progressBar.Visible = true;
        _progressBar.Fraction = 0;
        _statusLabel.ForeColor = Theme.TextMuted;
        _statusLabel.Text = "Update wird heruntergeladen …";

        _downloadCts = new CancellationTokenSource();
        var progress = new Progress<(long Downloaded, long Total)>(p =>
        {
            if (IsDisposed) return;
            if (p.Total > 0)
            {
                double frac = p.Downloaded / (double)p.Total;
                _progressBar.Fraction = frac;
                _statusLabel.Text =
                    $"Herunterladen … {p.Downloaded / (1024.0 * 1024.0):0.1} / {p.Total / (1024.0 * 1024.0):0.1} MB ({(int)Math.Round(frac * 100)} %)";
            }
            else
            {
                _statusLabel.Text = $"Herunterladen … {p.Downloaded / (1024.0 * 1024.0):0.1} MB";
            }
        });

        try
        {
            var downloadedPath = await AutoUpdater.DownloadUpdateAsync(_update, progress, _downloadCts.Token);
            _progressBar.Fraction = 1.0;
            _statusLabel.Text = "Update wird installiert und GlassPane startet neu …";

            AutoUpdater.LaunchInstallerAndReplace(downloadedPath);

            DialogResult = DialogResult.OK;
            Close();
            _onInstallRestartRequested();
        }
        catch (OperationCanceledException)
        {
            _isDownloading = false;
            _installBtn.Enabled = true;
            _laterBtn.Text = "Später";
            _progressBar.Visible = false;
            _statusLabel.Text = "Download abgebrochen.";
        }
        catch (Exception ex)
        {
            _isDownloading = false;
            _installBtn.Enabled = true;
            _laterBtn.Text = "Später";
            _progressBar.Visible = false;
            _statusLabel.ForeColor = Color.FromArgb(245, 128, 134);
            _statusLabel.Text = $"Fehler: {ex.Message}";
        }
        finally
        {
            _downloadCts?.Dispose();
            _downloadCts = null;
        }
    }
}
