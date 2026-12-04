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

        // Ignore bare modifier presses until a main key is pressed
        if (NativeMethods.IsModifierOnlyKey(keyCode))
            return true;

        // Bare Escape cancels recording
        if (keyCode == Keys.Escape && (keyData & Keys.Modifiers) == Keys.None)
        {
            StopRecording();
            return true;
        }

        uint mods = NativeMethods.MOD_NONE;
        if ((keyData & Keys.Control) != 0) mods |= NativeMethods.MOD_CONTROL;
        if ((keyData & Keys.Alt) != 0) mods |= NativeMethods.MOD_ALT;
        if ((keyData & Keys.Shift) != 0) mods |= NativeMethods.MOD_SHIFT;

        // Require at least one modifier unless it's a function/special key (F1-F24, Pause, Insert, etc.)
        if (mods == NativeMethods.MOD_NONE && !NativeMethods.IsFunctionOrSpecialStandaloneKey(keyCode))
        {
            // Keep waiting; user needs a modifier like Strg/Alt/Umschalt + key, or a Function key (F1-F12)
            return true;
        }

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
            : (_value.IsSet ? _value.ToDisplayString(compact: false) : "Deaktiviert (Klicken zum Festlegen)");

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
    private readonly Func<HotkeyConfig, HotkeyConfig?, string?> _validateAndApplyHotkeys;
    private readonly Action<int> _onOpacityPreview;
    private readonly Action _onClearBrowserData;
    private readonly Action _onRequestQuit;

    private readonly HotkeyRecorderBox _toggleRecorder;
    private readonly HotkeyRecorderBox _quitRecorder;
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
        Func<HotkeyConfig, HotkeyConfig?, string?> validateAndApplyHotkeys,
        Action<int> onOpacityPreview,
        Action onClearBrowserData,
        Action onRequestQuit)
    {
        _settings = settings;
        _isFirstRun = isFirstRun;
        _validateAndApplyHotkeys = validateAndApplyHotkeys;
        _onOpacityPreview = onOpacityPreview;
        _onClearBrowserData = onClearBrowserData;
        _onRequestQuit = onRequestQuit;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.TopBarBg;
        ForeColor = Theme.TextPrimary;
        Font = new Font("Segoe UI", 9.0f);
        ClientSize = new Size(460, isFirstRun ? 355 : 495);
        KeyPreview = false;

        // Drag header bar
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = Color.FromArgb(24, 28, 36),
            Padding = new Padding(18, 0, 14, 0)
        };
        header.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
            }
        };

        var titleLabel = new Label
        {
            Text = isFirstRun ? "Willkommen bei GlassPane" : "GlassPane — Einstellungen & Hotkeys",
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        titleLabel.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
            }
        };
        header.Controls.Add(titleLabel);

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 16, 22, 16),
            BackColor = Theme.TopBarBg
        };

        int y = 14;

        if (isFirstRun)
        {
            var intro = new Label
            {
                Text = "GlassPane bleibt über allen Fenstern und erscheint nicht in der Taskleiste. Lege jetzt deine eigene Tastenkombination fest, um das Fenster jederzeit aus- und wieder einzublenden.",
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 8.8f),
                Location = new Point(22, y),
                Size = new Size(416, 52)
            };
            body.Controls.Add(intro);
            y += 60;
        }

        // Toggle hotkey section
        var toggleLabel = new Label
        {
            Text = "Fenster ein- / ausblenden (Pflicht-Tastenkombi)",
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

        // Quit hotkey section
        var quitLabel = new Label
        {
            Text = "App komplett beenden (Optionale Tastenkombi)",
            ForeColor = Theme.TextPrimary,
            Font = new Font("Segoe UI Semibold", 9.0f),
            Location = new Point(22, y),
            AutoSize = true
        };
        body.Controls.Add(quitLabel);
        y += 23;

        _quitRecorder = new HotkeyRecorderBox
        {
            Location = new Point(22, y),
            Size = new Size(326, 36),
            AllowClear = true,
            Hotkey = _settings.QuitHotkey
        };
        body.Controls.Add(_quitRecorder);

        var clearQuitBtn = new ModernButton
        {
            Text = "Leeren",
            Location = new Point(356, y + 1),
            Size = new Size(82, 34)
        };
        clearQuitBtn.Click += (_, _) => _quitRecorder.ClearHotkey();
        body.Controls.Add(clearQuitBtn);
        y += 46;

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
                Text = "Startseite",
                ForeColor = Theme.TextPrimary,
                Font = new Font("Segoe UI Semibold", 9.0f),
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
            y += 14;

            var profileNote = new Label
            {
                Text = "Gespeicherte Logins (z. B. Google) bleiben dauerhaft lokal erhalten.",
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 8.2f),
                Location = new Point(22, y),
                AutoSize = true
            };
            body.Controls.Add(profileNote);
            y += 24;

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

            var quitAppBtn = new ModernButton
            {
                Text = "GlassPane beenden",
                IsDanger = true,
                Location = new Point(236, y),
                Size = new Size(202, 34)
            };
            quitAppBtn.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
                _onRequestQuit();
            };
            body.Controls.Add(quitAppBtn);
            y += 44;
        }

        _errorLabel = new Label
        {
            Text = "",
            ForeColor = Color.FromArgb(245, 128, 134),
            Font = new Font("Segoe UI", 8.3f),
            Location = new Point(22, y),
            Size = new Size(416, 30)
        };
        body.Controls.Add(_errorLabel);

        // Footer buttons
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

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ApplyModernWindowStyle(Handle);
    }

    private void SaveAndClose()
    {
        var toggle = _toggleRecorder.Hotkey;
        var quit = _quitRecorder.Hotkey;

        if (!toggle.IsSet)
        {
            _errorLabel.Text = "Bitte lege eine Tastenkombination zum Ein-/Ausblenden fest.";
            return;
        }

        if (quit.IsSet && toggle.Matches(quit))
        {
            _errorLabel.Text = "Ein-/Ausblenden und Beenden dürfen nicht dieselbe Tastenkombination sein.";
            return;
        }

        string? error = _validateAndApplyHotkeys(toggle, quit.IsSet ? quit : null);
        if (!string.IsNullOrEmpty(error))
        {
            _errorLabel.Text = error;
            return;
        }

        _settings.ToggleHotkey = toggle;
        _settings.QuitHotkey = quit.IsSet ? quit : new HotkeyConfig();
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
