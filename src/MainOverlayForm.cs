using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GlassPane;

internal sealed class MainOverlayForm : Form
{
    private const int HotkeyToggleId = 0x5101;
    private const int HotkeyQuitId = 0x5102;
    private const int ResizeBorder = 6;

    private readonly uint _showMessageId;
    private readonly AppSettings _settings;
    private readonly ToolTip _toolTip = new();

    private readonly Panel _topBar;
    private readonly DragGripControl _dragGrip;
    private readonly ToolbarIconButton _backBtn;
    private readonly ToolbarIconButton _forwardBtn;
    private readonly ToolbarIconButton _reloadBtn;
    private readonly ToolbarIconButton _homeBtn;
    private readonly Panel _urlContainer;
    private readonly TextBox _urlBox;
    private readonly OpacitySliderControl _opacitySlider;
    private readonly HotkeyBadgeButton _hotkeyBadge;
    private readonly ToolbarIconButton _settingsBtn;

    private readonly Panel _browserHost;
    private readonly WebView2 _webView;
    private readonly System.Windows.Forms.Timer _topMostTimer;
    private readonly System.Windows.Forms.Timer _saveDebounceTimer;

    private CoreWebView2Environment? _webViewEnvironment;
    private bool _allowExit;
    private bool _dialogOpen;
    private bool _isUpdatingUrlFromBrowser;
    private bool _isLoading;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // WS_EX_TOOLWINDOW hides the window from Windows taskbar and Alt+Tab
            // WS_EX_TOPMOST keeps it above all standard windows
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
            cp.ExStyle &= ~NativeMethods.WS_EX_APPWINDOW;
            return cp;
        }
    }

    public MainOverlayForm(uint showMessageId)
    {
        _showMessageId = showMessageId;
        _settings = AppSettings.Load();

        Text = "GlassPane";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        MinimumSize = new Size(460, 320);
        BackColor = Theme.WindowBorder;
        Padding = new Padding(3, 3, 3, 3);
        DoubleBuffered = true;
        AllowDrop = true;
        KeyPreview = true;

        ApplySavedWindowBounds();
        Opacity = _settings.OpacityPercent / 100.0;

        // Top control bar (doubles as drag handle + drag-and-drop target)
        _topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = Theme.TopBarBg,
            AllowDrop = true
        };
        _topBar.MouseDown += OnTopBarMouseDown;
        _topBar.DragEnter += OnDragEnterHandler;
        _topBar.DragDrop += OnDragDropHandler;

        _dragGrip = new DragGripControl();
        _dragGrip.MouseDown += OnTopBarMouseDown;
        _toolTip.SetToolTip(_dragGrip, "Ziehen, um das Fenster zu verschieben");

        _backBtn = new ToolbarIconButton(ToolbarIconKind.Back, "Zurück") { Enabled = false };
        _backBtn.Click += (_, _) =>
        {
            if (_webView?.CoreWebView2?.CanGoBack == true)
                _webView.CoreWebView2.GoBack();
        };
        _toolTip.SetToolTip(_backBtn, "Zurück");

        _forwardBtn = new ToolbarIconButton(ToolbarIconKind.Forward, "Vorwärts") { Enabled = false };
        _forwardBtn.Click += (_, _) =>
        {
            if (_webView?.CoreWebView2?.CanGoForward == true)
                _webView.CoreWebView2.GoForward();
        };
        _toolTip.SetToolTip(_forwardBtn, "Vorwärts");

        _reloadBtn = new ToolbarIconButton(ToolbarIconKind.Reload, "Neu laden");
        _reloadBtn.Click += (_, _) =>
        {
            if (_webView?.CoreWebView2 is null) return;
            if (_isLoading)
                _webView.CoreWebView2.Stop();
            else
                _webView.CoreWebView2.Reload();
        };
        _toolTip.SetToolTip(_reloadBtn, "Neu laden");

        _homeBtn = new ToolbarIconButton(ToolbarIconKind.Home, "Startseite");
        _homeBtn.Click += (_, _) => NavigateToInput(_settings.HomeUrl);
        _toolTip.SetToolTip(_homeBtn, "Startseite");

        // URL / Search input container
        _urlContainer = new Panel
        {
            Height = 28,
            BackColor = Theme.InputBg,
            Padding = new Padding(10, 5, 10, 3),
            AllowDrop = true
        };
        _urlContainer.Paint += (_, e) =>
        {
            var borderColor = _urlBox?.Focused == true ? Theme.Accent : Theme.InputBorder;
            using var pen = new Pen(borderColor, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _urlContainer.Width - 1, _urlContainer.Height - 1);
        };
        _urlContainer.DragEnter += OnDragEnterHandler;
        _urlContainer.DragDrop += OnDragDropHandler;

        _urlBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.InputBg,
            ForeColor = Theme.TextPrimary,
            Font = new Font("Segoe UI", 9.0f),
            Text = _settings.LastUrl,
            AllowDrop = true
        };
        _urlBox.GotFocus += (_, _) =>
        {
            _urlContainer.Invalidate();
            BeginInvoke(() => _urlBox.SelectAll());
        };
        _urlBox.LostFocus += (_, _) => _urlContainer.Invalidate();
        _urlBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                NavigateToInput(_urlBox.Text);
                _webView?.Focus();
            }
        };
        _urlBox.DragEnter += OnDragEnterHandler;
        _urlBox.DragDrop += OnDragDropHandler;
        _urlContainer.Controls.Add(_urlBox);

        // Opacity slider
        _opacitySlider = new OpacitySliderControl
        {
            Value = _settings.OpacityPercent
        };
        _opacitySlider.ValueChanged += (_, _) =>
        {
            ApplyOpacity(_opacitySlider.Value, persist: true);
        };
        _toolTip.SetToolTip(_opacitySlider, "Transparenz anpassen (auch mit Mausrad)");

        // Hotkey pill badge (click to customize)
        _hotkeyBadge = new HotkeyBadgeButton
        {
            LabelText = _settings.ToggleHotkey.ToDisplayString(compact: true)
        };
        _hotkeyBadge.Click += (_, _) => OpenSettingsDialog(isFirstRun: false);
        _toolTip.SetToolTip(_hotkeyBadge, "Aktive Ein-/Ausblenden-Tastenkombi — Klicken zum Ändern");

        // Settings gear button (note: intentionally NO close or minimize button!)
        _settingsBtn = new ToolbarIconButton(ToolbarIconKind.Settings, "Einstellungen & Hotkeys");
        _settingsBtn.Click += (_, _) => OpenSettingsDialog(isFirstRun: false);
        _toolTip.SetToolTip(_settingsBtn, "Einstellungen & eigene Tastenkombination");

        _topBar.Controls.AddRange(new Control[]
        {
            _dragGrip,
            _backBtn,
            _forwardBtn,
            _reloadBtn,
            _homeBtn,
            _urlContainer,
            _opacitySlider,
            _hotkeyBadge,
            _settingsBtn
        });
        _topBar.Resize += (_, _) => LayoutTopBar();

        // Browser host panel
        _browserHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.TopBarBg,
            AllowDrop = true
        };
        _browserHost.DragEnter += OnDragEnterHandler;
        _browserHost.DragDrop += OnDragDropHandler;

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Theme.TopBarBg,
            AllowExternalDrop = true
        };
        _browserHost.Controls.Add(_webView);

        // Add fill first, then top bar (WinForms docking order)
        Controls.Add(_browserHost);
        Controls.Add(_topBar);

        LayoutTopBar();

        // Always-on-top reinforcement timer (keeps overlay above other apps without stealing focus)
        _topMostTimer = new System.Windows.Forms.Timer { Interval = 1200 };
        _topMostTimer.Tick += (_, _) =>
        {
            if (Visible && !_dialogOpen && IsHandleCreated)
            {
                EnsureTopMost(activate: false);
            }
        };
        _topMostTimer.Start();

        // Debounced settings persistence for resize/move/opacity drags
        _saveDebounceTimer = new System.Windows.Forms.Timer { Interval = 450 };
        _saveDebounceTimer.Tick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
            SaveCurrentState();
        };

        Move += (_, _) => QueueSaveState();
        Resize += (_, _) => QueueSaveState();
        DragEnter += OnDragEnterHandler;
        DragDrop += OnDragDropHandler;

        Shown += async (_, _) =>
        {
            EnsureTopMost(activate: true);
            await InitializeBrowserAsync();

            if (!_settings.HasCompletedSetup)
            {
                // Prompt user on first launch to choose their personal hide/show hotkey
                OpenSettingsDialog(isFirstRun: true);
            }
        };
    }

    private void ApplySavedWindowBounds()
    {
        Size = new Size(_settings.WindowWidth, _settings.WindowHeight);

        if (_settings.WindowX >= 0 && _settings.WindowY >= 0)
        {
            var candidate = new Rectangle(_settings.WindowX, _settings.WindowY, Width, Height);
            bool visibleOnAnyScreen = Screen.AllScreens.Any(s =>
            {
                var inter = Rectangle.Intersect(s.WorkingArea, candidate);
                return inter.Width >= 120 && inter.Height >= 80;
            });

            if (visibleOnAnyScreen)
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(_settings.WindowX, _settings.WindowY);
                return;
            }
        }

        StartPosition = FormStartPosition.CenterScreen;
    }

    private void LayoutTopBar()
    {
        const int padX = 6;
        const int gap = 4;
        int cy = _topBar.Height / 2;

        int leftX = padX;
        _dragGrip.Location = new Point(leftX, cy - _dragGrip.Height / 2);
        leftX += _dragGrip.Width + 2;

        _backBtn.Location = new Point(leftX, cy - _backBtn.Height / 2);
        leftX += _backBtn.Width + 2;

        _forwardBtn.Location = new Point(leftX, cy - _forwardBtn.Height / 2);
        leftX += _forwardBtn.Width + 2;

        _reloadBtn.Location = new Point(leftX, cy - _reloadBtn.Height / 2);
        leftX += _reloadBtn.Width + 2;

        _homeBtn.Location = new Point(leftX, cy - _homeBtn.Height / 2);
        leftX += _homeBtn.Width + 8;

        int rightX = _topBar.ClientSize.Width - padX;

        rightX -= _settingsBtn.Width;
        _settingsBtn.Location = new Point(rightX, cy - _settingsBtn.Height / 2);
        rightX -= gap;

        rightX -= _hotkeyBadge.Width;
        _hotkeyBadge.Location = new Point(rightX, cy - _hotkeyBadge.Height / 2);
        rightX -= gap + 2;

        rightX -= _opacitySlider.Width;
        _opacitySlider.Location = new Point(rightX, cy - _opacitySlider.Height / 2);
        rightX -= 8;

        int urlWidth = Math.Max(80, rightX - leftX);
        _urlContainer.Bounds = new Rectangle(leftX, cy - _urlContainer.Height / 2, urlWidth, _urlContainer.Height);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ApplyModernWindowStyle(Handle);
        RegisterConfiguredHotkeys(out _);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UnregisterAllHotkeys();
        base.OnHandleDestroyed(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Prevent accidental closing via Alt+F4 or external user-close unless explicitly allowed
        if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            return;
        }

        _topMostTimer.Stop();
        _saveDebounceTimer.Stop();
        UnregisterAllHotkeys();
        SaveCurrentState();
        base.OnFormClosing(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Block Alt+F4 completely so the window can only be dismissed with the user's custom hotkey
        if (!_allowExit && keyData == (Keys.Alt | Keys.F4))
            return true;

        // Focus address bar with Ctrl+L
        if (keyData == (Keys.Control | Keys.L))
        {
            _urlBox.Focus();
            _urlBox.SelectAll();
            return true;
        }

        // Quick transparency shortcuts while focused (Ctrl+Alt+Up / Ctrl+Alt+Down)
        if (keyData == (Keys.Control | Keys.Alt | Keys.Up))
        {
            _opacitySlider.Value += 5;
            return true;
        }

        if (keyData == (Keys.Control | Keys.Alt | Keys.Down))
        {
            _opacitySlider.Value -= 5;
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == _showMessageId && _showMessageId != 0)
        {
            RevealWindow();
            return;
        }

        if (m.Msg == NativeMethods.WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HotkeyToggleId)
            {
                ToggleVisibility();
                return;
            }

            if (id == HotkeyQuitId)
            {
                ExitApplication();
                return;
            }
        }

        if (m.Msg == NativeMethods.WM_SYSCOMMAND && !_allowExit)
        {
            int cmd = m.WParam.ToInt32() & 0xFFF0;
            if (cmd == NativeMethods.SC_CLOSE || cmd == NativeMethods.SC_MINIMIZE)
            {
                return;
            }
        }

        // Frameless edge & corner resizing
        if (m.Msg == NativeMethods.WM_NCHITTEST)
        {
            base.WndProc(ref m);
            var screenPt = new Point(
                unchecked((short)(long)m.LParam),
                unchecked((short)((long)m.LParam >> 16)));
            var pt = PointToClient(screenPt);

            bool left = pt.X <= ResizeBorder;
            bool right = pt.X >= ClientSize.Width - ResizeBorder;
            bool top = pt.Y <= ResizeBorder;
            bool bottom = pt.Y >= ClientSize.Height - ResizeBorder;

            if (top && left) { m.Result = new IntPtr(NativeMethods.HTTOPLEFT); return; }
            if (top && right) { m.Result = new IntPtr(NativeMethods.HTTOPRIGHT); return; }
            if (bottom && left) { m.Result = new IntPtr(NativeMethods.HTBOTTOMLEFT); return; }
            if (bottom && right) { m.Result = new IntPtr(NativeMethods.HTBOTTOMRIGHT); return; }
            if (left) { m.Result = new IntPtr(NativeMethods.HTLEFT); return; }
            if (right) { m.Result = new IntPtr(NativeMethods.HTRIGHT); return; }
            if (top) { m.Result = new IntPtr(NativeMethods.HTTOP); return; }
            if (bottom) { m.Result = new IntPtr(NativeMethods.HTBOTTOM); return; }
            return;
        }

        base.WndProc(ref m);
    }

    private static void ConfigureWebView2LoaderPath()
    {
        try
        {
            var baseDir = AppContext.BaseDirectory;
            var rootDll = Path.Combine(baseDir, "WebView2Loader.dll");
            if (File.Exists(rootDll))
            {
                CoreWebView2Environment.SetLoaderDllFolderPath(baseDir);
                return;
            }

            var ridNativeDir = Path.Combine(baseDir, "runtimes", "win-x64", "native");
            if (File.Exists(Path.Combine(ridNativeDir, "WebView2Loader.dll")))
            {
                CoreWebView2Environment.SetLoaderDllFolderPath(ridNativeDir);
            }
        }
        catch
        {
            // Fall back to WebView2's built-in loader discovery
        }
    }

    private async Task InitializeBrowserAsync()
    {
        try
        {
            ConfigureWebView2LoaderPath();
            Directory.CreateDirectory(AppSettings.ProfileDirectory);

            // Use default Microsoft Edge WebView2 Chromium profile & genuine Edge User-Agent
            // so Google Login & OAuth stay trusted and persist permanently in ProfileDirectory.
            _webViewEnvironment = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: AppSettings.ProfileDirectory);

            await _webView.EnsureCoreWebView2Async(_webViewEnvironment);
            var core = _webView.CoreWebView2;
            if (core is null) return;

            var settings = core.Settings;
            settings.AreDefaultContextMenusEnabled = true;
            settings.AreBrowserAcceleratorKeysEnabled = true;
            settings.AreDevToolsEnabled = true;
            settings.IsPasswordAutosaveEnabled = true;
            settings.IsGeneralAutofillEnabled = true;
            settings.IsStatusBarEnabled = false;
            settings.IsZoomControlEnabled = true;

            core.NavigationStarting += (_, args) =>
            {
                _isLoading = true;
                UpdateUrlDisplay(args.Uri);
            };

            core.NavigationCompleted += (_, _) =>
            {
                _isLoading = false;
                UpdateNavButtons();
                UpdateUrlDisplay(core.Source);
                QueueSaveState();
            };

            core.SourceChanged += (_, _) =>
            {
                UpdateNavButtons();
                UpdateUrlDisplay(core.Source);
                QueueSaveState();
            };

            core.HistoryChanged += (_, _) => UpdateNavButtons();

            // Handle popups cleanly: OAuth login popups open in a shared-session topmost tool window
            // (off the taskbar), while normal target="_blank" links stay inside GlassPane.
            core.NewWindowRequested += async (_, args) =>
            {
                bool isAuthOrPopup =
                    args.WindowFeatures.HasSize
                    || args.WindowFeatures.HasPosition
                    || IsLikelyAuthPopup(args.Uri);

                if (isAuthOrPopup && _webViewEnvironment is not null)
                {
                    var deferral = args.GetDeferral();
                    try
                    {
                        var popup = new PopupBrowserForm(Opacity);
                        if (args.WindowFeatures.HasSize)
                        {
                            popup.Size = new Size(
                                Math.Clamp((int)args.WindowFeatures.Width, 400, 900),
                                Math.Clamp((int)args.WindowFeatures.Height, 450, 860));
                        }

                        popup.Show(this);
                        await popup.InitializeAsync(_webViewEnvironment);
                        args.NewWindow = popup.WebView.CoreWebView2;
                        args.Handled = true;
                    }
                    finally
                    {
                        deferral.Complete();
                    }
                }
                else
                {
                    args.Handled = true;
                    if (!string.IsNullOrWhiteSpace(args.Uri))
                    {
                        core.Navigate(args.Uri);
                    }
                }
            };

            NavigateToInput(_settings.LastUrl);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            ShowRuntimeMissingFallback();
        }
        catch (Exception ex)
        {
            ShowBrowserErrorFallback(ex.Message);
        }
    }

    private static bool IsLikelyAuthPopup(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
            return false;

        var lower = uri.ToLowerInvariant();
        return lower.Contains("accounts.google.")
            || lower.Contains("login.microsoftonline.")
            || lower.Contains("login.live.")
            || lower.Contains("appleid.apple.")
            || lower.Contains("oauth")
            || lower.Contains("signin")
            || lower.Contains("/auth");
    }

    private void ShowRuntimeMissingFallback()
    {
        _browserHost.Controls.Clear();

        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.TopBarBg,
            Padding = new Padding(32)
        };

        var title = new Label
        {
            Text = "Microsoft Edge WebView2 Runtime benötigt",
            Font = new Font("Segoe UI Semibold", 13f),
            ForeColor = Theme.TextPrimary,
            Location = new Point(32, 40),
            AutoSize = true
        };

        var desc = new Label
        {
            Text = "Auf diesem Windows-System ist die Microsoft Edge WebView2 Runtime noch nicht installiert.\nWindows 11 hat sie standardmäßig dabei — für ältere Windows-10-Installationen kannst du sie direkt bei Microsoft herunterladen.",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = Theme.TextMuted,
            Location = new Point(32, 78),
            Size = new Size(560, 72)
        };

        var downloadBtn = new ModernButton
        {
            Text = "WebView2 Runtime herunterladen",
            IsPrimary = true,
            Location = new Point(32, 160),
            Size = new Size(250, 38)
        };
        downloadBtn.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://developer.microsoft.com/en-us/microsoft-edge/webview2/#download-section",
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore shell launch errors
            }
        };

        panel.Controls.AddRange(new Control[] { title, desc, downloadBtn });
        _browserHost.Controls.Add(panel);
    }

    private void ShowBrowserErrorFallback(string errorMessage)
    {
        _browserHost.Controls.Clear();
        var label = new Label
        {
            Text = $"Browser konnte nicht initialisiert werden:\n{errorMessage}",
            ForeColor = Color.FromArgb(245, 130, 136),
            Font = new Font("Segoe UI", 9.5f),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        _browserHost.Controls.Add(label);
    }

    private void NavigateToInput(string rawInput)
    {
        if (_webView.CoreWebView2 is null)
            return;

        var input = rawInput.Trim();
        if (string.IsNullOrEmpty(input))
            return;

        string targetUrl;
        if (Uri.TryCreate(input, UriKind.Absolute, out var absoluteUri)
            && (absoluteUri.Scheme is "http" or "https" or "file" or "edge" or "about"))
        {
            targetUrl = absoluteUri.AbsoluteUri;
        }
        else if (File.Exists(input))
        {
            targetUrl = new Uri(Path.GetFullPath(input)).AbsoluteUri;
        }
        else if (!input.Contains(' ') && input.Contains('.'))
        {
            targetUrl = "https://" + input;
        }
        else
        {
            targetUrl = "https://www.google.com/search?q=" + Uri.EscapeDataString(input);
        }

        try
        {
            _webView.CoreWebView2.Navigate(targetUrl);
        }
        catch
        {
            // Ignore invalid navigation input
        }
    }

    private void UpdateUrlDisplay(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || _urlBox.Focused)
            return;

        _isUpdatingUrlFromBrowser = true;
        try
        {
            _urlBox.Text = url;
        }
        finally
        {
            _isUpdatingUrlFromBrowser = false;
        }
    }

    private void UpdateNavButtons()
    {
        var core = _webView.CoreWebView2;
        _backBtn.Enabled = core?.CanGoBack == true;
        _forwardBtn.Enabled = core?.CanGoForward == true;
    }

    private void ApplyOpacity(int percent, bool persist)
    {
        int clamped = Math.Clamp(percent, 15, 100);
        _settings.OpacityPercent = clamped;
        Opacity = clamped / 100.0;
        if (_opacitySlider.Value != clamped)
            _opacitySlider.Value = clamped;
        if (persist)
            QueueSaveState();
    }

    private void OnTopBarMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
        }
    }

    private void OnDragEnterHandler(object? sender, DragEventArgs e)
    {
        if (e.Data is null)
        {
            e.Effect = DragDropEffects.None;
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop)
            || e.Data.GetDataPresent(DataFormats.UnicodeText)
            || e.Data.GetDataPresent(DataFormats.Text))
        {
            e.Effect = DragDropEffects.Copy;
        }
        else
        {
            e.Effect = DragDropEffects.None;
        }
    }

    private void OnDragDropHandler(object? sender, DragEventArgs e)
    {
        if (e.Data is null) return;

        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                var path = files[0];
                if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                {
                    var extracted = TryExtractUrlShortcut(path);
                    if (!string.IsNullOrWhiteSpace(extracted))
                    {
                        NavigateToInput(extracted);
                        return;
                    }
                }

                NavigateToInput(path);
                return;
            }
        }

        var text = (e.Data.GetData(DataFormats.UnicodeText) ?? e.Data.GetData(DataFormats.Text)) as string;
        if (!string.IsNullOrWhiteSpace(text))
        {
            NavigateToInput(text.Trim());
        }
    }

    private static string? TryExtractUrlShortcut(string path)
    {
        try
        {
            foreach (var line in File.ReadAllLines(path))
            {
                if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                    return line[4..].Trim();
            }
        }
        catch
        {
            // Ignore malformed .url files
        }
        return null;
    }

    private void ToggleVisibility()
    {
        if (_dialogOpen)
            return;

        if (Visible)
        {
            SaveCurrentState();
            Hide();
        }
        else
        {
            RevealWindow();
        }
    }

    private void RevealWindow()
    {
        if (!Visible)
            Show();

        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;

        EnsureTopMost(activate: true);
    }

    private void EnsureTopMost(bool activate)
    {
        if (!IsHandleCreated) return;
        TopMost = true;
        uint flags = NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW;
        if (!activate)
            flags |= NativeMethods.SWP_NOACTIVATE;

        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, flags);
        if (activate)
        {
            Activate();
            NativeMethods.SetForegroundWindow(Handle);
        }
    }

    private void OpenSettingsDialog(bool isFirstRun)
    {
        if (_dialogOpen) return;
        _dialogOpen = true;

        // Temporarily unregister global hotkeys while user records a new combination
        UnregisterAllHotkeys();

        var previousOpacity = _settings.OpacityPercent;
        try
        {
            using var dialog = new SettingsDialog(
                _settings,
                isFirstRun,
                ValidateAndRegisterHotkeys,
                previewOpacity => ApplyOpacity(previewOpacity, persist: false),
                ClearBrowserDataAsync,
                ExitApplication);

            var result = dialog.ShowDialog(this);
            if (result != DialogResult.OK)
            {
                // Restore previous opacity and hotkeys if user canceled
                ApplyOpacity(previousOpacity, persist: false);
                RegisterConfiguredHotkeys(out _);
            }
            else
            {
                _hotkeyBadge.LabelText = _settings.ToggleHotkey.ToDisplayString(compact: true);
                LayoutTopBar();
                ApplyOpacity(_settings.OpacityPercent, persist: true);
            }
        }
        finally
        {
            _dialogOpen = false;
            if (Visible && !_allowExit)
            {
                EnsureTopMost(activate: true);
            }
        }
    }

    private string? ValidateAndRegisterHotkeys(HotkeyConfig toggle, HotkeyConfig? quit)
    {
        UnregisterAllHotkeys();

        if (!NativeMethods.RegisterHotKey(
            Handle,
            HotkeyToggleId,
            toggle.Modifiers | NativeMethods.MOD_NOREPEAT,
            (uint)toggle.KeyCode))
        {
            return $"Die Tastenkombination „{toggle.ToDisplayString()}“ wird bereits von Windows oder einer anderen App verwendet. Bitte wähle eine andere.";
        }

        if (quit is not null && quit.IsSet)
        {
            if (!NativeMethods.RegisterHotKey(
                Handle,
                HotkeyQuitId,
                quit.Modifiers | NativeMethods.MOD_NOREPEAT,
                (uint)quit.KeyCode))
            {
                NativeMethods.UnregisterHotKey(Handle, HotkeyToggleId);
                return $"Die Beenden-Tastenkombination „{quit.ToDisplayString()}“ ist bereits belegt. Bitte wähle eine andere oder leere sie.";
            }
        }

        return null;
    }

    private bool RegisterConfiguredHotkeys(out string? error)
    {
        error = ValidateAndRegisterHotkeys(
            _settings.ToggleHotkey,
            _settings.QuitHotkey.IsSet ? _settings.QuitHotkey : null);

        // If default toggle hotkey was already taken on first boot, try fallback Ctrl+Alt+G
        if (error is not null && !_settings.HasCompletedSetup)
        {
            var fallback = new HotkeyConfig
            {
                Modifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT,
                KeyCode = (int)Keys.G
            };
            if (ValidateAndRegisterHotkeys(fallback, null) is null)
            {
                _settings.ToggleHotkey = fallback;
                _settings.QuitHotkey = new HotkeyConfig();
                _hotkeyBadge.LabelText = fallback.ToDisplayString(compact: true);
                LayoutTopBar();
                error = null;
                return true;
            }
        }

        return error is null;
    }

    private void UnregisterAllHotkeys()
    {
        if (!IsHandleCreated) return;
        NativeMethods.UnregisterHotKey(Handle, HotkeyToggleId);
        NativeMethods.UnregisterHotKey(Handle, HotkeyQuitId);
    }

    private async void ClearBrowserDataAsync()
    {
        try
        {
            if (_webView.CoreWebView2?.Profile is not null)
            {
                await _webView.CoreWebView2.Profile.ClearBrowsingDataAsync();
                _webView.CoreWebView2.Navigate(_settings.HomeUrl);
                MessageBox.Show(
                    this,
                    "Alle gespeicherten Logins, Cookies und Browser-Daten wurden gelöscht.",
                    "GlassPane",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }
        catch
        {
            // Ignore if profile API unavailable
        }
    }

    private void ExitApplication()
    {
        _allowExit = true;
        SaveCurrentState();
        Close();
        Application.Exit();
    }

    private void QueueSaveState()
    {
        if (_isUpdatingUrlFromBrowser || !IsHandleCreated) return;
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private void SaveCurrentState()
    {
        if (WindowState == FormWindowState.Normal)
        {
            _settings.WindowX = Location.X;
            _settings.WindowY = Location.Y;
            _settings.WindowWidth = Size.Width;
            _settings.WindowHeight = Size.Height;
        }

        var currentUrl = _webView.CoreWebView2?.Source;
        if (!string.IsNullOrWhiteSpace(currentUrl)
            && !currentUrl.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
        {
            _settings.LastUrl = currentUrl;
        }

        _settings.Save();
    }
}
