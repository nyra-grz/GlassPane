using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace GlassPane;

internal sealed class HotkeyRecorderBox : Control
{
    private bool _recording;
    private bool _hovered;
    private HotkeyConfig _value = new();

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool AllowClear { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public HotkeyConfig Hotkey
    {
        get => _value.Clone();
        set
        {
            _value = value?.Clone() ?? new HotkeyConfig();
            Invalidate();
            HotkeyChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsRecording => _recording;

    public event EventHandler? HotkeyChanged;

    public HotkeyRecorderBox()
    {
        Size = new Size(260, 36);
        Cursor = Cursors.Hand;
        TabStop = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.Selectable,
            true);
    }

    public void StartRecording()
    {
        _recording = true;
        Focus();
        Invalidate();
    }

    public void StopRecording()
    {
        if (_recording)
        {
            _recording = false;
            Invalidate();
        }
    }

    public void ClearHotkey()
    {
        _recording = false;
        _value = new HotkeyConfig();
        Invalidate();
        HotkeyChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            StartRecording();
        }
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        StopRecording();
    }

    protected override bool IsInputKey(Keys keyData)
    {
        if (_recording)
            return true;
        return base.IsInputKey(keyData);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_recording)
            return base.ProcessCmdKey(ref msg, keyData);

        var keyCode = keyData & Keys.KeyCode;

        if (NativeMethods.IsModifierOnlyKey(keyCode))
            return true;

        if (keyCode == Keys.Escape && (keyData & Keys.Modifiers) == Keys.None)
        {
            StopRecording();
            return true;
        }

        uint mods = NativeMethods.MOD_NONE;
        if ((keyData & Keys.Control) != 0) mods |= NativeMethods.MOD_CONTROL;
        if ((keyData & Keys.Alt) != 0) mods |= NativeMethods.MOD_ALT;
        if ((keyData & Keys.Shift) != 0) mods |= NativeMethods.MOD_SHIFT;

        if (mods == NativeMethods.MOD_NONE && !NativeMethods.IsFunctionOrSpecialStandaloneKey(keyCode))
            return true;

        // Disallow Alt+F4 as custom hotkey
        if (mods == NativeMethods.MOD_ALT && keyCode == Keys.F4)
            return true;

        _value = new HotkeyConfig
        {
            Modifiers = mods,
            KeyCode = (int)keyCode
        };
        _recording = false;
        Invalidate();
        HotkeyChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.TopBarBg);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.CreateRoundedRect(rect, 7);
        using var bg = new SolidBrush(_recording ? Color.FromArgb(24, 34, 52) : Theme.InputBg);
        using var border = new Pen(
            _recording ? Theme.Accent : (_hovered ? Color.FromArgb(84, 96, 118) : Theme.InputBorder),
            _recording ? 1.5f : 1f);

        g.FillPath(bg, path);
        g.DrawPath(border, path);

        string display = _recording
            ? "Tastenkombination drücken … (Esc = Abbruch)"
            : (_value.IsSet ? _value.ToDisplayString(compact: false) : "Nicht festgelegt");

        Color textColor = _recording
            ? Theme.AccentHover
            : (_value.IsSet ? Theme.TextPrimary : Theme.TextMuted);

        using var font = new Font("Segoe UI Semibold", _recording ? 8.6f : 9.3f);
        TextRenderer.DrawText(
            g,
            display,
            font,
            new Rectangle(12, 0, Width - 24, Height),
            textColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class SettingsDialog : Form
{
    private readonly AppSettings _settings;
    private readonly bool _isFirstRun;
    private readonly Func<HotkeyConfig, string?> _validateAndApplyHotkey;
    private readonly Action<int> _onOpacityPreview;
    private readonly Action _onClearBrowserData;
    private readonly Action _onCheckForUpdates;

    private readonly HotkeyRecorderBox _toggleRecorder;
    private readonly TextBox _homeUrlInput;
    private readonly OpacitySliderControl _opacitySlider;
    private readonly Label _errorLabel;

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

    public SettingsDialog(
        AppSettings settings,
        bool isFirstRun,
        Func<HotkeyConfig, string?> validateAndApplyHotkey,
        Action<int> onOpacityPreview,
        Action onClearBrowserData,
        Action onCheckForUpdates)
    {
        _settings = settings;
        _isFirstRun = isFirstRun;
        _validateAndApplyHotkey = validateAndApplyHotkey;
        _onOpacityPreview = onOpacityPreview;
        _onClearBrowserData = onClearBrowserData;
        _onCheckForUpdates = onCheckForUpdates;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.TopBarBg;
        ForeColor = Theme.TextPrimary;
        Font = new Font("Segoe UI", 9.0f);
        ClientSize = new Size(460, isFirstRun ? 320 : 445);
        KeyPreview = false;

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
            Text = isFirstRun
                ? "Willkommen bei GlassPane"
                : $"GlassPane v{AutoUpdater.CurrentVersionString} — Einstellungen",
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

        int y = 14;

        if (isFirstRun)
        {
            var intro = new Label
            {
                Text = "GlassPane bleibt über allen Fenstern und erscheint nicht in der Taskleiste. Lege jetzt deine eigene Tastenkombination fest, um das Fenster jederzeit aus- und wieder einzublenden.\n\nSchließen kannst du GlassPane ausschließlich über Linksklick auf das Symbol im Infobereich (Pfeil ^ in der Taskleiste).",
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 8.6f),
                Location = new Point(22, y),
                Size = new Size(416, 86)
            };
            body.Controls.Add(intro);
            y += 94;
        }

        // Toggle hotkey section
        var toggleLabel = new Label
        {
            Text = "Fenster ein- / ausblenden (Eigene Tastenkombi)",
            ForeColor = Theme.TextPrimary,
            Font = new Font("Segoe UI Semibold", 9.0f),
            Location = new Point(22, y),
            AutoSize = true
        };
        body.Controls.Add(toggleLabel);
        y += 23;

        _toggleRecorder = new HotkeyRecorderBox
        {
            Location = new Point(22, y),
            Size = new Size(416, 36),
            Hotkey = _settings.ToggleHotkey
        };
        body.Controls.Add(_toggleRecorder);
        y += 40;

        var toggleHint = new Label
        {
            Text = "Klicke ins Feld und drücke z. B. Strg + Umschalt + H, Alt + Q oder F9.",
            ForeColor = Theme.TextMuted,
            Font = new Font("Segoe UI", 8.0f),
            Location = new Point(22, y),
            AutoSize = true
        };
        body.Controls.Add(toggleHint);
        y += 26;

        _homeUrlInput = new TextBox
        {
            Text = _settings.HomeUrl,
            BackColor = Theme.InputBg,
            ForeColor = Theme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9.2f),
            Location = new Point(22, y + 22),
            Size = new Size(416, 28)
        };

        _opacitySlider = new OpacitySliderControl
        {
            Value = _settings.OpacityPercent,
            Location = new Point(22, y + 72),
            Size = new Size(416, 28)
        };
        _opacitySlider.ValueChanged += (_, _) => _onOpacityPreview(_opacitySlider.Value);

        if (!isFirstRun)
        {
            var homeLabel = new Label
            {
                Text = "Startseite (für den Home-Button — die letzte URL wird automatisch gemerkt)",
                ForeColor = Theme.TextPrimary,
                Font = new Font("Segoe UI Semibold", 8.8f),
                Location = new Point(22, y),
                AutoSize = true
            };
            body.Controls.Add(homeLabel);
            body.Controls.Add(_homeUrlInput);
            y += 58;

            var opacityLabel = new Label
            {
                Text = "Transparenz des Browser-Fensters",
                ForeColor = Theme.TextPrimary,
                Font = new Font("Segoe UI Semibold", 9.0f),
                Location = new Point(22, y),
                AutoSize = true
            };
            body.Controls.Add(opacityLabel);
            _opacitySlider.Location = new Point(22, y + 22);
            body.Controls.Add(_opacitySlider);
            y += 58;

            var divider = new Panel
            {
                Location = new Point(22, y),
                Size = new Size(416, 1),
                BackColor = Theme.Divider
            };
            body.Controls.Add(divider);
            y += 12;

            var trayHint = new Label
            {
                Text = "Tipp: Komplett beenden geht nur per Linksklick auf das GlassPane-Symbol im Infobereich (Pfeil ^ rechts in der Taskleiste).",
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 8.1f),
                Location = new Point(22, y),
                Size = new Size(416, 32)
            };
            body.Controls.Add(trayHint);
            y += 38;

            var clearDataBtn = new ModernButton
            {
                Text = "Logins & Cookies löschen",
                Location = new Point(22, y),
                Size = new Size(202, 34)
            };
            clearDataBtn.Click += (_, _) =>
            {
                var confirm = MessageBox.Show(
                    this,
                    "Möchtest du wirklich alle gespeicherten Logins, Cookies und Browser-Daten löschen?",
                    "Browser-Daten löschen",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm == DialogResult.Yes)
                {
                    _onClearBrowserData();
                }
            };
            body.Controls.Add(clearDataBtn);

            var checkUpdateBtn = new ModernButton
            {
                Text = "Nach Updates suchen",
                Location = new Point(236, y),
                Size = new Size(202, 34)
            };
            checkUpdateBtn.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
                _onCheckForUpdates();
            };
            body.Controls.Add(checkUpdateBtn);
            y += 42;
        }

        _errorLabel = new Label
        {
            Text = "",
            ForeColor = Color.FromArgb(245, 128, 134),
            Font = new Font("Segoe UI", 8.3f),
            Location = new Point(22, y),
            Size = new Size(416, 32)
        };
        body.Controls.Add(_errorLabel);

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            BackColor = Color.FromArgb(24, 28, 36)
        };

        var saveBtn = new ModernButton
        {
            Text = isFirstRun ? "Speichern & Starten" : "Speichern",
            IsPrimary = true,
            Size = new Size(isFirstRun ? 168 : 118, 34),
            Location = new Point(460 - 22 - (isFirstRun ? 168 : 118), 12)
        };
        saveBtn.Click += (_, _) => SaveAndClose();
        footer.Controls.Add(saveBtn);

        if (!isFirstRun)
        {
            var cancelBtn = new ModernButton
            {
                Text = "Abbrechen",
                Size = new Size(104, 34),
                Location = new Point(saveBtn.Left - 114, 12)
            };
            cancelBtn.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            footer.Controls.Add(cancelBtn);
        }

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

    private void SaveAndClose()
    {
        var toggle = _toggleRecorder.Hotkey;

        if (!toggle.IsSet)
        {
            _errorLabel.Text = "Bitte lege eine Tastenkombination zum Ein-/Ausblenden fest.";
            return;
        }

        string? error = _validateAndApplyHotkey(toggle);
        if (!string.IsNullOrEmpty(error))
        {
            _errorLabel.Text = error;
            return;
        }

        _settings.ToggleHotkey = toggle;
        _settings.HasCompletedSetup = true;

        if (!_isFirstRun)
        {
            var url = _homeUrlInput.Text.Trim();
            if (!string.IsNullOrEmpty(url))
            {
                if (!url.Contains("://", StringComparison.Ordinal))
                    url = "https://" + url;
                _settings.HomeUrl = url;
            }
            _settings.OpacityPercent = _opacitySlider.Value;
        }

        _settings.Save();
        DialogResult = DialogResult.OK;
        Close();
    }
}
