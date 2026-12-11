using Microsoft.Win32;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VpsControlWidget;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--self-test", StringComparer.Ordinal)) return SelfTest.Run(args);
        ApplicationConfiguration.Initialize();
        // One process owns the credential/config files and the tray lifecycle.
        using var mutex = new Mutex(true, @"Local\VpsControlWidget-" + PrivateFiles.User.Value, out bool first);
        if (!first) { MessageBox.Show("Widget đã chạy. Mở lại từ khay hệ thống.", "VPS Control"); return 0; }
        try
        {
            using var form = new WidgetForm(new Store());
            Application.Run(form);
            return 0;
        }
        catch { MessageBox.Show("Không thể mở kho dữ liệu riêng của người dùng. Kiểm tra quyền LocalAppData.", "VPS Control"); return 1; }
    }
}

internal readonly record struct Theme(bool Dark, bool HighContrast, Color Background, Color Foreground, Color Surface, Color Muted, Color Accent)
{
    internal static readonly string[] PaletteNames = ["Ngọc lục bảo", "Tím violet", "Xanh đại dương", "Hồng ruby", "Hổ phách", "Xanh lam", "Hồng fuchsia", "Xanh teal"];
    private static readonly int[] LightAccents = [0x007D59, 0x6B49C2, 0x0071A1, 0xB42348, 0x875B00, 0x245DCA, 0xA0248B, 0x007775];
    private static readonly int[] DarkAccents = [0x64DFB2, 0xB79FFF, 0x68CAF5, 0xFF91AD, 0xF4CC64, 0x93B8FF, 0xED9DE0, 0x6CD5CE];
    internal static Theme Resolve(string mode, int palette)
    {
        bool dark = mode == "dark";
        if (mode == "system")
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                dark = key?.GetValue("AppsUseLightTheme") is int value && value == 0;
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }
        if (SystemInformation.HighContrast)
            return new Theme(false, true, SystemColors.Window, SystemColors.WindowText, SystemColors.Window,
                SystemColors.WindowText, SystemColors.Highlight);
        Color Rgb(int rgb) => Color.FromArgb(0xFF, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        return new Theme(dark, false, Rgb(dark ? 0x141B27 : 0xF1F5FA), Rgb(dark ? 0xEFF4FC : 0x172437),
            Rgb(dark ? 0x1F2837 : 0xFFFFFF), Rgb(dark ? 0xADB9C9 : 0x4D5B6F),
            Rgb((dark ? DarkAccents : LightAccents)[Math.Clamp(palette, 0, PaletteNames.Length - 1)]));
    }
    internal void Apply(Control control)
    {
        control.BackColor = control is MetricList ? Background : control is TextBoxBase or ListBox or ComboBox or NumericUpDown ? Surface : Background;
        control.ForeColor = Foreground;
        if (control is TabPage page) page.UseVisualStyleBackColor = false;
        if (control is Button button)
        {
            button.FlatStyle = HighContrast ? FlatStyle.Standard : FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Accent;
            button.FlatAppearance.MouseOverBackColor = Surface;
        }
        foreach (Control child in control.Controls) Apply(child);
    }
}

internal sealed record DisplayRow(Server Server, string State, double? Cpu, double? Memory, double? Disk)
{
    internal static DisplayRow Create(Snapshot snapshot, Server server, long now)
    {
        string current = snapshot.State(server, now);
        bool show = current == "online";
        return new DisplayRow(server, current, show ? server.Cpu : null, show ? server.Memory : null, show ? server.Disk : null);
    }
    internal string Observation => Server.ObservedAt is long time
        ? DateTimeOffset.FromUnixTimeMilliseconds(time).ToLocalTime().ToString("dd/MM HH:mm:ss") : "chưa có";
    public override string ToString() => $"{Server.Name} — {Policy.StateLabel(State)}. CPU {Policy.Metric(Cpu)}, RAM {Policy.Metric(Memory)}, Ổ đĩa {Policy.Metric(Disk)}. Quan sát: {Observation}";
}
internal sealed class MetricList : ListBox
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Color Accent { get; set; } = Color.MediumSeaGreen;
    private Font? strongFont, numberFont;
    internal MetricList()
    {
        DrawMode = DrawMode.OwnerDrawFixed; ItemHeight = 126; IntegralHeight = false;
        AccessibleName = "Danh sách máy chủ, trạng thái và CPU RAM ổ đĩa";
        AccessibleDescription = "Dùng phím mũi tên để đọc từng máy chủ. Dấu gạch nghĩa là chưa rõ, không phải 0 phần trăm.";
        BorderStyle = BorderStyle.None; ResizeRedraw = true;
    }
    protected override void OnFontChanged(EventArgs e)
    {
        strongFont?.Dispose(); strongFont = null; numberFont?.Dispose(); numberFont = null;
        base.OnFontChanged(e);
        ItemHeight = Math.Min(255, Math.Max(126 * DeviceDpi / 96, Font.Height * 7));
    }
    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ItemHeight = Math.Min(255, Math.Max(126 * DeviceDpi / 96, Font.Height * 7));
    }
    internal static GraphicsPath Rounded(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        int diameter = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure(); return path;
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var row = (DisplayRow)Items[e.Index];
        int S(int value) => Math.Max(1, value * DeviceDpi / 96);
        bool dark = BackColor.GetBrightness() < .5f;
        bool highContrast = SystemInformation.HighContrast;
        Color muted = highContrast ? SystemColors.WindowText : dark ? Color.FromArgb(173, 185, 201) : Color.FromArgb(77, 91, 111);
        Color surface = highContrast ? SystemColors.Window : dark ? Color.FromArgb(31, 40, 55) : Color.White;
        using var background = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(background, e.Bounds);
        var card = new Rectangle(e.Bounds.X + 1, e.Bounds.Y + 1, Math.Max(2, e.Bounds.Width - 3), Math.Max(2, e.Bounds.Height - S(9)));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = Rounded(card, S(12));
        using var fill = new SolidBrush(surface);
        using var border = new Pen((e.State & DrawItemState.Selected) != 0 ? Accent : highContrast ? SystemColors.WindowText : dark ? Color.FromArgb(52, 65, 84) : Color.FromArgb(219, 226, 236));
        e.Graphics.FillPath(fill, shape); e.Graphics.DrawPath(border, shape);
        var textFlags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        void Text(string value, Rectangle bounds, Font font, Color color) => TextRenderer.DrawText(e.Graphics, value, font, bounds, color, surface, textFlags);
        int x = card.X + S(14), width = card.Width - S(28);
        var strong = strongFont ??= new Font(Font, FontStyle.Bold);
        var number = numberFont ??= new Font(Font.FontFamily, 16, FontStyle.Bold);
        int stateWidth = Math.Min(S(128), width / 2);
        Text(row.Server.Name, new Rectangle(x, card.Y + S(9), width - stateWidth - S(8), S(25)), strong, ForeColor);
        Color dot = highContrast ? SystemColors.WindowText : row.State switch { "online" => Accent, "offline" => dark ? Color.Salmon : Color.Firebrick, "stale" => dark ? Color.Khaki : Color.FromArgb(133, 93, 0), _ => muted };
        using var dotBrush = new SolidBrush(dot);
        e.Graphics.FillEllipse(dotBrush, card.Right - S(14) - stateWidth, card.Y + S(19), S(6), S(6));
        Text(Policy.StateLabel(row.State), new Rectangle(card.Right - S(14) - stateWidth + S(12), card.Y + S(9), stateWidth - S(12), S(25)), Font, muted);
        var values = new[] { row.Cpu, row.Memory, row.Disk };
        string[] names = ["CPU", "RAM", "Ổ ĐĨA"];
        for (int i = 0; i < 3; i++)
        {
            int column = width / 3, left = x + i * column, usable = column - S(12);
            Text(names[i], new Rectangle(left, card.Y + S(34), usable, S(18)), Font, muted);
            Text(values[i] is double value ? Policy.Metric(value) : "—", new Rectangle(left, card.Y + S(52), usable, S(29)), number, ForeColor);
            var bar = new Rectangle(left, card.Y + S(84), Math.Max(1, usable), S(3));
            using var track = new SolidBrush(highContrast ? SystemColors.GrayText : dark ? Color.FromArgb(65, 78, 97) : Color.FromArgb(220, 228, 237));
            using var progress = new SolidBrush(Accent);
            e.Graphics.FillRectangle(track, bar);
            if (values[i] is double percent) e.Graphics.FillRectangle(progress, bar.X, bar.Y, (float)(bar.Width * Math.Clamp(percent, 0, 100) / 100), bar.Height);
        }
        Text("Quan sát · " + row.Observation, new Rectangle(x, card.Y + S(94), width, S(20)), Font, muted);
        if (Focused && (e.State & DrawItemState.Selected) != 0)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(card, -S(4), -S(4)), ForeColor, surface);
        base.OnDrawItem(e);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { strongFont?.Dispose(); numberFont?.Dispose(); }
        base.Dispose(disposing);
    }
}

internal sealed class WidgetForm : Form
{
    private readonly Store store;
    private readonly Settings settings;
    private readonly MobileApi api = new();
    private readonly SessionState state = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 60000 };
    private readonly TextBox origin = new() { PlaceholderText = "https://panel.example.com", Width = 260, AccessibleName = "URL HTTPS gốc của panel" };
    private readonly TextBox code = new() { UseSystemPasswordChar = true, Width = 260, MaxLength = 36, AccessibleName = "Mã ghép nối một lần, hiệu lực 5 phút" };
    private readonly Button pair = new() { Text = "Ghép nối", AutoSize = true };
    private readonly Button disconnect = new() { Text = "Ngắt kết nối", AutoSize = true };
    private readonly Label status = new() { AutoSize = false, Height = 36, Dock = DockStyle.Bottom, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Trạng thái kết nối" };
    private readonly MetricList list = new() { Dock = DockStyle.Fill, TabIndex = 2 };
    private readonly FlowLayoutPanel pairing = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 0, 8, 8), FlowDirection = FlowDirection.TopDown, WrapContents = false, TabIndex = 1 };
    private readonly Panel header = new() { Dock = DockStyle.Top, Height = 44, TabIndex = 0 };
    private readonly ToolTip tips = new() { AutoPopDelay = 20000 };
    private readonly Button refresh = new() { Text = "↻", AccessibleName = "Làm mới", TabIndex = 0 };
    private readonly Label empty = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, AccessibleName = "Danh sách trống", TabStop = false };
    private readonly System.Windows.Forms.Timer freshness = new() { Interval = 5000 };
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip trayMenu = new();
    private CancellationTokenSource lifetime = new();
    private SettingsDialog? activeSettings;
    private bool busy, closing;
    private bool themePending;
    private Theme? appliedTheme;
    private readonly Font uiFont = new("Segoe UI", 9);
    private readonly Font symbolFont = new("Segoe UI Symbol", 14);
    private string statusMessage = "";
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseCapture();
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo { public Point Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize; }
    protected override CreateParams CreateParams
    {
        // No sizing/caption border, even when WinForms recreates a layered handle.
        get { var cp = base.CreateParams; cp.Style = (cp.Style & ~0xC40000) | 0x80000; return cp; }
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Windows 11 rounds the native surface; older Windows keeps a clean square frame.
        int rounded = 2;
        DwmSetWindowAttribute(Handle, 33, ref rounded, sizeof(int));
        int noBorder = unchecked((int)0xFFFFFFFE);
        DwmSetWindowAttribute(Handle, 34, ref noBorder, sizeof(int));
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg is 0x1A or 0x31A) QueueThemeChange(); // WM_SETTINGCHANGE / WM_THEMECHANGED
        if (m.Msg == 0x83) { m.Result = IntPtr.Zero; return; } // WM_NCCALCSIZE: no ordinary frame.
        if (m.Msg == 0xA3) { m.Result = IntPtr.Zero; return; } // No caption double-click maximize.
        base.WndProc(ref m);
        if (m.Msg == 0x84 && WindowState == FormWindowState.Normal)
        {
            long packed = m.LParam.ToInt64();
            Point p = PointToClient(new Point(unchecked((short)packed), unchecked((short)(packed >> 16))));
            int edge = Math.Max(6, 8 * DeviceDpi / 96);
            bool left = p.X < edge, right = p.X >= ClientSize.Width - edge;
            bool topEdge = p.Y < edge, bottom = p.Y >= ClientSize.Height - edge;
            int hit = topEdge ? (left ? 13 : right ? 14 : 12) : bottom ? (left ? 16 : right ? 17 : 15) : left ? 10 : right ? 11 : 1;
            m.Result = (IntPtr)hit;
        }
        else if (m.Msg == 0x24) // Native sizing remains inside the current monitor work area.
        {
            var info = Marshal.PtrToStructure<MinMaxInfo>(m.LParam);
            var work = Screen.FromHandle(Handle).WorkingArea;
            info.MinTrackSize = new Point(Math.Min(MinimumSize.Width, work.Width), Math.Min(MinimumSize.Height, work.Height));
            info.MaxTrackSize = new Point(work.Width, work.Height);
            Marshal.StructureToPtr(info, m.LParam, false);
        }
        else if (m.Msg == 0x232 && !closing) ClampBounds(); // WM_EXITSIZEMOVE
    }
    private void QueueThemeChange()
    {
        if (themePending || closing || !IsHandleCreated) return;
        themePending = true;
        BeginInvoke((Action)(() =>
        {
            themePending = false;
            if (closing || IsDisposed) return;
            // Defer owner opacity/style changes until the modal window is gone.
            if (activeSettings is not null) { activeSettings.RefreshTheme(); return; }
            ApplyStyle();
        }));
    }
    private void ClampBounds()
    {
        var bounded = Policy.Bounds(Bounds, Screen.FromRectangle(Bounds).WorkingArea);
        if (Bounds != bounded) Bounds = bounded;
    }

    internal WidgetForm(Store store)
    {
        this.store = store; settings = store.LoadSettings(); settings.Normalize();
        Text = "VPS Control · Desktop"; Icon = SystemIcons.Application;
        Font = uiFont; AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.None; Padding = new Padding(8);
        DoubleBuffered = true; KeyPreview = true;
        AccessibleName = "VPS Control · Widget máy chủ";
        AccessibleDescription = "Kéo vùng trống ở đầu để di chuyển; kéo cạnh để đổi kích thước. Alt+F4 để thoát, F5 để làm mới.";
        MinimumSize = new Size(360, 280); StartPosition = FormStartPosition.Manual;
        bool firstRun = !File.Exists(Path.Combine(store.DirectoryPath, "settings.json"));
        var requested = new Rectangle(settings.X, settings.Y, firstRun ? 360 : settings.Width, firstRun ? 280 : settings.Height);
        Bounds = Policy.Bounds(requested, Screen.FromRectangle(requested).WorkingArea);
        var options = new Button { Text = "⚙", AccessibleName = "Cài đặt", TabIndex = 1 };
        var hide = new Button { Text = "−", AccessibleName = "Thu khay", TabIndex = 2 };
        var close = new Button { Text = "×", AccessibleName = "Thoát widget", TabIndex = 3 };
        var actions = new FlowLayoutPanel { TabIndex = 0, Dock = DockStyle.Right, Width = 144, WrapContents = false, Padding = new Padding(0, 4, 0, 4), Margin = Padding.Empty };
        foreach (var button in new[] { refresh, options, hide, close })
        {
            button.Size = new Size(32, 32); button.Margin = new Padding(2, 0, 2, 0);
            button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = 0;
            button.Font = symbolFont;
            tips.SetToolTip(button, button.AccessibleName);
            actions.Controls.Add(button);
        }
        header.Controls.Add(actions);
        header.Paint += (_, e) => TextRenderer.DrawText(e.Graphics, "VPS CONTROL", Font,
            new Rectangle(8, 0, Math.Max(1, header.Width - actions.Width - 16), header.Height), ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        header.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // Native caption drag, header only.
        };
        pairing.Controls.AddRange([
            new Label { Text = "HTTPS origin của panel", AutoSize = true }, origin,
            new Label { Text = "Mã Mobile Devices · một lần / 5 phút", AutoSize = true }, code, pair]);
        var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 2, 4, 0), TabIndex = 2 };
        content.Controls.Add(list); content.Controls.Add(empty);
        Controls.Add(content); Controls.Add(status); Controls.Add(pairing); Controls.Add(header);
        AcceptButton = pair; close.Click += (_, _) => Close();
        KeyDown += async (_, e) => { if (e.KeyCode == Keys.F5) { e.Handled = true; await RefreshSnapshot(); } };
        trayMenu.Items.Add("Mở widget", null, (_, _) => ShowWidget());
        trayMenu.Items.Add("Làm mới", null, async (_, _) => await RefreshSnapshot());
        trayMenu.Items.Add("Cài đặt", null, (_, _) => Options());
        trayMenu.Items.Add("Ngắt kết nối", null, (_, _) => Disconnect("Đã ngắt kết nối. Thu hồi thiết bị trên panel nếu cần."));
        trayMenu.Items.Add("Thoát", null, (_, _) => Close());
        ContextMenuStrip = trayMenu;
        tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "VPS Control", ContextMenuStrip = trayMenu, Visible = true };
        tray.DoubleClick += (_, _) => ShowWidget();
        pair.Click += async (_, _) => await Pair();
        disconnect.Click += (_, _) => Disconnect("Đã ngắt kết nối. Thu hồi thiết bị trên panel nếu cần.");
        refresh.Click += async (_, _) => await RefreshSnapshot();
        options.Click += (_, _) => Options(); hide.Click += (_, _) => Hide();
        timer.Tick += async (_, _) => { Render(); await RefreshSnapshot(); };
        freshness.Tick += (_, _) =>
        {
            if (state.Credential is not Credential credential) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (credential.Expires <= now) { Disconnect("Ghép nối đã hết hạn. Hãy ghép lại."); return; }
            if (state.Snapshot is Snapshot snapshot && list.Items.Cast<DisplayRow>().Any(row => row.State != snapshot.State(row.Server, now))) Render();
        };
        Resize += (_, _) => { if (WindowState == FormWindowState.Minimized) Hide(); };
        FormClosing += (_, _) => Shutdown();
        ApplyStyle();
        try
        {
            var saved = store.LoadCredential();
            if (saved is not null) state.Pair(state.Generation, saved);
        }
        catch { Disconnect("Thông tin ghép nối không đọc được hoặc đã hết hạn. Hãy ghép lại."); }
        Render();
        if (state.Credential is null) SetStatus("Tạo mã trên panel: Settings → Mobile Devices, rồi ghép nối ở đây.");
        else SetStatus("Đã có ghép nối. Đang chờ snapshot…");
        Shown += async (_, _) => { ClampBounds(); freshness.Start(); if (state.Credential is not null) { timer.Start(); await RefreshSnapshot(); } };
    }
    private void SetStatus(string message)
    {
        statusMessage = message;
        UpdateStatus();
    }
    private void UpdateStatus()
    {
        string message = $"↻ {settings.RefreshSeconds} giây · " + statusMessage;
        status.Text = message; status.AccessibleDescription = message; tips.SetToolTip(status, message);
    }
    private void ShowWidget() { Show(); WindowState = FormWindowState.Normal; ClampBounds(); Render(); Activate(); }
    private void ApplyStyle()
    {
        var theme = Theme.Resolve(settings.ThemeMode, settings.Palette);
        if (appliedTheme != theme)
        {
            SuspendLayout();
            try
            {
                theme.Apply(this); list.Accent = theme.Accent; status.ForeColor = theme.Muted;
                appliedTheme = theme;
            }
            finally { ResumeLayout(false); }
            header.Invalidate(); list.Invalidate();
        }
        // ponytail: native whole-window opacity; surface-only translucency needs a different compositor.
        double opacity = theme.HighContrast ? 1 : 1 - Math.Clamp(settings.Blend, 0, 40) * .0075;
        if (Opacity != opacity) Opacity = opacity;
        if (TopMost != settings.Topmost) TopMost = settings.Topmost;
        int interval = settings.RefreshSeconds * 1000;
        if (timer.Interval != interval) { timer.Interval = interval; UpdateStatus(); }
    }
    private void Render()
    {
        if (closing) return;
        pairing.Visible = state.Credential is null;
        disconnect.Enabled = state.Credential is not null || busy;
        pair.Enabled = !busy;
        origin.Enabled = code.Enabled = !busy;
        refresh.Enabled = !busy && state.Credential is not null;
        AcceptButton = pairing.Visible ? pair : null;
        int previous = list.SelectedIndex, first = list.TopIndex;
        list.BeginUpdate(); list.Items.Clear();
        if (state.Snapshot is Snapshot snapshot && state.Credential is not null)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            foreach (var s in snapshot.Servers.Where(s => settings.SelectAll || settings.Selected.Contains(s.Id, StringComparer.Ordinal)))
            {
                list.Items.Add(DisplayRow.Create(snapshot, s, now));
            }
        }
        if (list.Items.Count > 0)
        {
            list.SelectedIndex = Math.Clamp(previous, 0, list.Items.Count - 1);
            list.TopIndex = Math.Clamp(first, 0, list.Items.Count - 1);
        }
        list.EndUpdate();
        list.Visible = state.Credential is not null && list.Items.Count > 0;
        empty.Visible = state.Credential is not null && list.Items.Count == 0;
        empty.Text = state.Snapshot is null ? "Đang chờ dữ liệu máy chủ…" : "Chưa có VPS hiển thị.\nChọn máy chủ trong Cài đặt.";
    }
    private async Task Pair()
    {
        if (busy || closing) return;
        string baseUrl, oneTime = code.Text;
        code.Clear();
        try { baseUrl = Policy.Origin(origin.Text); if (!Policy.Code(oneTime)) throw new FormatException(); }
        catch { SetStatus("URL phải là HTTPS gốc; mã phải đúng nguyên dạng mp1_… (36 ký tự)."); return; }
        long generation = state.Generation;
        var cancel = lifetime.Token;
        busy = true; Render(); SetStatus("Đang ghép nối…");
        try
        {
            byte[] bytes = await api.Call(baseUrl, null, oneTime, cancel);
            if (closing || generation != state.Generation) return;
            var credential = MobileApi.ParsePair(baseUrl, bytes, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            store.SaveCredential(credential); // UI-thread commit: disk and state have the same generation.
            if (!state.Pair(generation, credential)) return;
            timer.Start(); SetStatus("Đã ghép nối. Đang chờ snapshot…");
        }
        catch (Exception e) { HandleFailure(e, generation, cancel); }
        finally { oneTime = ""; busy = false; if (!closing) Render(); }
        if (!closing && state.Credential is not null) await RefreshSnapshot();
    }
    private async Task RefreshSnapshot()
    {
        if (busy || closing || state.Credential is not Credential credential) return;
        if (credential.Expires <= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) { Disconnect("Ghép nối đã hết hạn. Hãy ghép lại."); return; }
        busy = true; Render(); long generation = state.Generation; var cancel = lifetime.Token;
        try
        {
            var bytes = await api.Call(credential.Origin, credential.Token, null, cancel);
            if (closing || generation != state.Generation) return;
            var snapshot = Snapshot.Parse(bytes, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            if (state.Accept(generation, snapshot))
                SetStatus($"Đã nhận lúc {DateTime.Now:HH:mm:ss} · {snapshot.Servers.Count} VPS được phép" +
                    (snapshot.Servers.Count == 0 ? " · chưa có VPS" : ""));
        }
        catch (Exception e) { HandleFailure(e, generation, cancel); }
        finally { busy = false; if (!closing) Render(); }
    }
    private void HandleFailure(Exception error, long generation, CancellationToken cancel)
    {
        if (closing || generation != state.Generation || cancel.IsCancellationRequested) return;
        if (error is ApiFailure { Kind: "auth" }) { Disconnect("Thiết bị bị từ chối (401/403). Dữ liệu đã xóa; hãy ghép lại."); return; }
        SetStatus(error is ApiFailure { Kind: "rate" }
            ? "Panel giới hạn tần suất. Chờ lần cập nhật kế tiếp theo chu kỳ đã chọn."
            : error is ApiFailure { Kind: "redirect" } ? "Panel trả chuyển hướng; không tự đi theo. Kiểm tra URL HTTPS gốc."
            : "Không lấy được dữ liệu (mạng/TLS/định dạng). Không suy ra VPS offline. Dữ liệu giữ trong RAM và sẽ hết độ mới.");
    }
    private void Disconnect(string message)
    {
        timer.Stop(); state.Clear(); lifetime.Cancel(); lifetime.Dispose(); lifetime = new CancellationTokenSource();
        if (activeSettings is not null) { activeSettings.DialogResult = DialogResult.Cancel; activeSettings.Close(); }
        code.Clear(); origin.Clear();
        try { store.ClearCredential(); }
        catch { message += " Không xóa được tệp credential.dpapi; kiểm tra quyền/khóa tệp trước khi mở lại ứng dụng."; }
        Render(); SetStatus(message);
    }
    private void Options()
    {
        if (closing) return;
        bool selectionChanged = false;
        try
        {
            bool run;
            using (var dialog = new SettingsDialog(settings, state.Snapshot?.Servers ?? []))
            {
                activeSettings = dialog;
                long generation = state.Generation;
                if (dialog.ShowDialog(this) != DialogResult.OK || closing || generation != state.Generation) return;
                bool previousAll = settings.SelectAll;
                var previousSelection = settings.Selected;
                dialog.Apply(settings); run = dialog.Autorun;
                selectionChanged = previousAll != settings.SelectAll || !previousSelection.SequenceEqual(settings.Selected);
            }
            Autorun.Set(run);
            store.SaveSettings(settings);
        }
        catch { SetStatus("Không lưu được cài đặt/quyền HKCU. Kiểm tra lại; một phần thay đổi có thể đã được lưu."); }
        finally
        {
            // The modal HWND must be disposed before touching the owner's layered styles.
            activeSettings = null;
            if (!closing) { ApplyStyle(); if (selectionChanged) Render(); }
        }
    }
    private void Shutdown()
    {
        if (closing) return;
        closing = true; timer.Stop(); timer.Dispose(); freshness.Stop(); freshness.Dispose(); tips.Dispose(); disconnect.Dispose(); state.Clear(); lifetime.Cancel();
        tray.Visible = false; tray.Dispose(); trayMenu.Dispose(); api.Dispose();
        Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        settings.X = b.X; settings.Y = b.Y; settings.Width = b.Width; settings.Height = b.Height;
        try { store.SaveSettings(settings); } catch { /* No secret or exception text in UI/logs. */ }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { Shutdown(); lifetime.Dispose(); }
        base.Dispose(disposing);
        if (disposing) { uiFont.Dispose(); symbolFont.Dispose(); }
    }
}

internal static class Autorun
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "VpsControlWidget";
    internal static bool Enabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue(Name) is string;
    }
    internal static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key, true);
        if (enabled)
        {
            string exe = Environment.ProcessPath ?? throw new IOException();
            if (!exe.EndsWith("VpsControlWidget.exe", StringComparison.OrdinalIgnoreCase)) throw new IOException("apphost required");
            key.SetValue(Name, "\"" + exe + "\"", RegistryValueKind.String);
        }
        else key.DeleteValue(Name, false);
        if (Enabled() != enabled) throw new IOException("autorun readback");
    }
}
internal sealed class SettingsDialog : Form
{
    private readonly CheckedListBox servers = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, AccessibleName = "Chọn một hoặc nhiều VPS" };
    private readonly CheckBox all = new() { Text = "Tất cả VPS được phép, kể cả VPS mới", AutoSize = true };
    private readonly CheckBox top = new() { Text = "Luôn ở trên cùng", AutoSize = true };
    private readonly CheckBox autorun = new() { Text = "Mở cùng Windows · chỉ tài khoản hiện tại", AutoSize = true };
    private readonly ComboBox theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, AccessibleName = "Chế độ giao diện" };
    private readonly ComboBox palette = new() { DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, AccessibleName = "Màu nhấn" };
    private readonly NumericUpDown blend = new() { Minimum = 70, Maximum = 100, DecimalPlaces = 2, Increment = .75m, Width = 120, AccessibleName = "Độ đục toàn cửa sổ, 70 đến 100 phần trăm" };
    private readonly ComboBox refresh = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Chu kỳ làm mới dữ liệu" };
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill, AccessibleName = "Nhóm cài đặt" };
    private readonly Font uiFont = new("Segoe UI", 10);
    private Theme? appliedTheme;
    private static readonly int[] RefreshIntervals = [15, 30, 60, 180, 300];
    private static readonly string[] ThemeModes = ["system", "light", "dark"];
    internal bool Autorun => autorun.Checked;
    internal SettingsDialog(Settings settings, List<Server> available)
    {
        Text = "Cài đặt widget"; StartPosition = FormStartPosition.CenterParent; MinimizeBox = false; MaximizeBox = false;
        Font = uiFont; AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.Sizable; ClientSize = new Size(460, 390); MinimumSize = new Size(420, 360);
        AccessibleName = "Cài đặt VPS Control";
        TabPage Page(string name)
        {
            var page = new TabPage(name) { Padding = new Padding(12), AutoScroll = true };
            tabs.TabPages.Add(page); return page;
        }
        TableLayoutPanel Grid(TabPage page)
        {
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, GrowStyle = TableLayoutPanelGrowStyle.AddRows };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            page.Controls.Add(grid); return grid;
        }
        void Row(TableLayoutPanel grid, string label, Control control)
        {
            int row = grid.RowCount++;
            var caption = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 10) };
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right; control.Margin = new Padding(0, 0, 0, 12);
            caption.TabIndex = row * 2; control.TabIndex = row * 2 + 1;
            grid.Controls.Add(caption, 0, row); grid.Controls.Add(control, 1, row);
        }
        void Full(TableLayoutPanel grid, Control control)
        {
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right; control.Margin = new Padding(0, 4, 0, 12);
            control.TabIndex = grid.RowCount * 2;
            grid.Controls.Add(control, 0, grid.RowCount++); grid.SetColumnSpan(control, 2);
        }
        var appearance = Grid(Page("Giao diện"));
        Row(appearance, "Chế độ", theme); Row(appearance, "Màu nhấn", palette);
        Row(appearance, "Độ đục (%)", blend);
        Full(appearance, new Label { Text = "70–100%. Giảm độ đục làm cả chữ trong hơn.", AutoSize = true });
        Full(appearance, top);
        var behavior = Grid(Page("Hoạt động"));
        Row(behavior, "Làm mới mỗi", refresh); Full(behavior, autorun);
        var serverPage = Page("Máy chủ");
        var serverGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        serverGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        serverGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); serverGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        all.Margin = new Padding(0, 0, 0, 10);
        serverGrid.Controls.Add(all, 0, 0); serverGrid.Controls.Add(servers, 0, 1); serverPage.Controls.Add(serverGrid);
        if (available.Count == 0)
        {
            servers.AccessibleDescription = "Ghép nối và làm mới để có danh sách VPS.";
            var note = new Label { Text = "Ghép nối và làm mới để chọn VPS.", AutoSize = true, Dock = DockStyle.Bottom };
            serverPage.Controls.Add(note);
        }
        foreach (var combo in new[] { theme, refresh })
        {
            combo.DrawMode = DrawMode.OwnerDrawFixed; combo.ItemHeight = Math.Max(Font.Height + 6, 24);
            combo.DrawItem += (_, e) =>
            {
                if (e.Index < 0) return;
                var colors = appliedTheme ?? Theme.Resolve(Mode, palette.SelectedIndex);
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using var fill = new SolidBrush(selected ? SystemColors.Highlight : colors.Surface);
                e.Graphics.FillRectangle(fill, e.Bounds);
                TextRenderer.DrawText(e.Graphics, combo.Items[e.Index]?.ToString() ?? "", e.Font ?? Font, Rectangle.Inflate(e.Bounds, -5, 0), selected ? SystemColors.HighlightText : colors.Foreground, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                e.DrawFocusRectangle();
            };
        }
        theme.Items.AddRange(["Theo Windows", "Sáng", "Tối"]);
        int modeIndex = Array.IndexOf(ThemeModes, settings.ThemeMode);
        theme.SelectedIndex = modeIndex < 0 ? 0 : modeIndex;
        palette.Items.AddRange(Theme.PaletteNames);
        palette.SelectedIndex = Math.Clamp(settings.Palette, 0, Theme.PaletteNames.Length - 1);
        palette.ItemHeight = Math.Max(Font.Height + 6, 24);
        palette.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var colors = appliedTheme ?? Theme.Resolve(Mode, palette.SelectedIndex);
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color background = selected ? SystemColors.Highlight : colors.Surface;
            Color foreground = selected ? SystemColors.HighlightText : colors.Foreground;
            using var backgroundBrush = new SolidBrush(background);
            e.Graphics.FillRectangle(backgroundBrush, e.Bounds);
            int size = Math.Max(8, e.Bounds.Height - 10);
            var swatch = new Rectangle(e.Bounds.X + 6, e.Bounds.Y + 5, size, size);
            using var fill = new SolidBrush(Theme.Resolve(colors.Dark ? "dark" : "light", e.Index).Accent);
            using var border = new Pen(foreground);
            e.Graphics.FillRectangle(fill, swatch); e.Graphics.DrawRectangle(border, swatch);
            TextRenderer.DrawText(e.Graphics, Theme.PaletteNames[e.Index], e.Font ?? Font,
                new Rectangle(swatch.Right + 8, e.Bounds.Y, Math.Max(1, e.Bounds.Width - size - 22), e.Bounds.Height), foreground,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.DrawFocusRectangle();
        };
        foreach (int seconds in RefreshIntervals) refresh.Items.Add($"{seconds} giây");
        int intervalIndex = Array.IndexOf(RefreshIntervals, settings.RefreshSeconds);
        refresh.SelectedIndex = intervalIndex < 0 ? 2 : intervalIndex;
        all.Checked = settings.SelectAll; top.Checked = settings.Topmost;
        blend.Value = 100 - Math.Clamp(settings.Blend, 0, 40) * .75m;
        autorun.Checked = VpsControlWidget.Autorun.Enabled();
        foreach (var server in available) servers.Items.Add(new Choice(server.Id, server.Name), settings.Selected.Contains(server.Id, StringComparer.Ordinal));
        servers.Enabled = !all.Checked;
        all.CheckedChanged += (_, _) => servers.Enabled = !all.Checked;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 64, Padding = new Padding(12, 8, 12, 12), FlowDirection = FlowDirection.RightToLeft, WrapContents = false, TabIndex = 1 };
        var save = new Button { Text = "Lưu", AccessibleName = "Lưu cài đặt", Width = 96, Height = 36, TabIndex = 0 };
        var cancel = new Button { Text = "Hủy", AccessibleName = "Hủy thay đổi", DialogResult = DialogResult.Cancel, Width = 96, Height = 36, TabIndex = 1 };
        save.Click += (_, _) =>
        {
            if (!all.Checked && servers.CheckedItems.Count == 0)
            {
                tabs.SelectedTab = serverPage;
                MessageBox.Show(this, "Chọn ít nhất một VPS hoặc bật tất cả VPS."); servers.Focus(); return;
            }
            DialogResult = DialogResult.OK;
        };
        foreach (var check in new[] { all, top, autorun }) { check.MinimumSize = new Size(0, 28); check.AccessibleName = check.Text; }
        buttons.Controls.AddRange([save, cancel]); Controls.Add(tabs); Controls.Add(buttons);
        theme.SelectedIndexChanged += (_, _) => RefreshTheme();
        palette.SelectedIndexChanged += (_, _) => RefreshTheme();
        RefreshTheme(); AcceptButton = save; CancelButton = cancel;
        Shown += (_, _) => { var work = Screen.FromControl(this).WorkingArea; if (Height > work.Height) Height = work.Height; };
    }
    private string Mode => ThemeModes[Math.Clamp(theme.SelectedIndex, 0, ThemeModes.Length - 1)];
    internal void RefreshTheme()
    {
        if (IsDisposed) return;
        var colors = Theme.Resolve(Mode, palette.SelectedIndex);
        if (appliedTheme == colors) return;
        SuspendLayout();
        try { colors.Apply(this); appliedTheme = colors; }
        finally { ResumeLayout(false); }
        palette.Invalidate();
    }
    internal void Apply(Settings settings)
    {
        settings.ThemeMode = Mode; settings.Dark = Theme.Resolve(Mode, palette.SelectedIndex).Dark;
        settings.Topmost = top.Checked; settings.Palette = palette.SelectedIndex;
        settings.Blend = Math.Clamp((int)Math.Round((100 - blend.Value) / .75m, MidpointRounding.AwayFromZero), 0, 40);
        settings.SelectAll = all.Checked;
        settings.Selected = servers.CheckedItems.Cast<Choice>().Select(s => s.Id).ToArray();
        settings.RefreshSeconds = RefreshIntervals[Math.Clamp(refresh.SelectedIndex, 0, RefreshIntervals.Length - 1)];
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) uiFont.Dispose();
    }
    private sealed record Choice(string Id, string Name) { public override string ToString() => Name; }
}

