using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GlassPane;

/// <summary>
/// Frameless topmost popup window without taskbar entry used for OAuth login popups
/// (e.g., "Sign in with Google") so window.opener and shared cookies work seamlessly.
/// </summary>
internal sealed class PopupBrowserForm : Form
{
    private readonly WebView2 _webView;
    private readonly Label _titleLabel;

    public WebView2 WebView => _webView;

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

    public PopupBrowserForm(double parentOpacity)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.TopBarBg;
        Size = new Size(520, 660);
        Opacity = Math.Clamp(parentOpacity, 0.35, 1.0);
        Padding = new Padding(1);

        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Theme.TopBarBg,
            Padding = new Padding(12, 0, 8, 0)
        };
        topBar.MouseDown += DragWindow;

        _titleLabel = new Label
        {
            Text = "Anmeldung",
            ForeColor = Theme.TextMuted,
            Font = new Font("Segoe UI Semibold", 8.8f),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _titleLabel.MouseDown += DragWindow;

        var closeBtn = new Button
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 34,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.TopBarBg,
            Cursor = Cursors.Hand,
            TabStop = false
        };
        closeBtn.FlatAppearance.BorderSize = 0;
        closeBtn.FlatAppearance.MouseOverBackColor = Theme.SurfaceHover;
        closeBtn.Click += (_, _) => Close();

        topBar.Controls.Add(_titleLabel);
        topBar.Controls.Add(closeBtn);

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Theme.TopBarBg,
            AllowExternalDrop = true
        };

        Controls.Add(_webView);
        Controls.Add(topBar);

        Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.WindowBorder, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ApplyModernWindowStyle(Handle);
    }

    public async Task InitializeAsync(CoreWebView2Environment environment)
    {
        await _webView.EnsureCoreWebView2Async(environment);
        if (_webView.CoreWebView2 is null)
            return;

        _webView.CoreWebView2.DocumentTitleChanged += (_, _) =>
        {
            if (!IsDisposed)
                _titleLabel.Text = string.IsNullOrWhiteSpace(_webView.CoreWebView2.DocumentTitle)
                    ? "Anmeldung"
                    : _webView.CoreWebView2.DocumentTitle;
        };

        _webView.CoreWebView2.WindowCloseRequested += (_, _) =>
        {
            if (!IsDisposed)
                BeginInvoke(Close);
        };
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
        }
    }
}
