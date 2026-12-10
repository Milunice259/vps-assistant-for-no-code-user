using Microsoft.Win32;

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
    internal Color Accent { get; set; } = Color.Turquoise;
    internal MetricList()
    {
        DrawMode = DrawMode.OwnerDrawFixed; ItemHeight = 148; IntegralHeight = false;
        AccessibleName = "Danh sách máy chủ, trạng thái và CPU RAM ổ đĩa";
        AccessibleDescription = "Dùng phím mũi tên để đọc từng máy chủ. Dấu gạch nghĩa là chưa rõ, không phải 0 phần trăm.";
        BorderStyle = BorderStyle.None;
        ResizeRedraw = true;
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var row = (DisplayRow)Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var background = new SolidBrush(selected ? ControlPaint.Light(BackColor, .12f) : BackColor);
        e.Graphics.FillRectangle(background, e.Bounds);
        var rect = e.Bounds;
        void Text(string text, int y, Color color, int height = 23) => TextRenderer.DrawText(e.Graphics, text, Font,
            new Rectangle(rect.X + 12, rect.Y + y, Math.Max(1, rect.Width - 24), height), color,
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        Text(row.Server.Name + " · " + Policy.StateLabel(row.State), 7, ForeColor);
        var values = new[] { row.Cpu, row.Memory, row.Disk };
        var names = new[] { "CPU", "RAM", "Ổ đĩa" };
        for (int i = 0; i < 3; i++)
        {
            int y = 34 + i * 28;
            Text(names[i] + "   " + Policy.Metric(values[i]), y, ForeColor, 20);
            var bar = new Rectangle(rect.X + 12, rect.Y + y + 21, Math.Max(1, rect.Width - 24), 4);
            using var track = new SolidBrush(ControlPaint.Light(BackColor, .3f));
            using var fill = new SolidBrush(Accent);
            e.Graphics.FillRectangle(track, bar);
            if (values[i] is double value) e.Graphics.FillRectangle(fill, bar.X, bar.Y, (float)(bar.Width * value / 100), bar.Height);
        }
        Text("Quan sát: " + row.Observation, 120, ForeColor, 22);
        if (selected) e.DrawFocusRectangle();
        base.OnDrawItem(e);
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
    private readonly Label status = new() { AutoSize = false, Height = 58, Dock = DockStyle.Top, Padding = new Padding(8), AccessibleName = "Trạng thái kết nối" };
    private readonly MetricList list = new() { Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel pairing = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8), FlowDirection = FlowDirection.TopDown, WrapContents = false };
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip trayMenu = new();
    private CancellationTokenSource lifetime = new();
    private SettingsDialog? activeSettings;
    private bool busy, closing;

    internal WidgetForm(Store store)
    {
        this.store = store; settings = store.LoadSettings(); settings.Normalize();
        Text = "VPS Control · Desktop"; Icon = SystemIcons.Application;
        MinimumSize = new Size(360, 280); StartPosition = FormStartPosition.Manual;
        var requested = new Rectangle(settings.X, settings.Y, settings.Width, settings.Height);
        Bounds = Policy.Bounds(requested, Screen.FromRectangle(requested).WorkingArea);
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
        var refresh = new Button { Text = "Làm mới", AutoSize = true };
        var options = new Button { Text = "Cài đặt", AutoSize = true };
        var hide = new Button { Text = "Thu khay", AutoSize = true };
        toolbar.Controls.AddRange([refresh, options, hide, disconnect]);
        pairing.Controls.AddRange([
            new Label { Text = "URL HTTPS gốc (không có đường dẫn)", AutoSize = true }, origin,
            new Label { Text = "Mã Mobile Devices · dùng một lần trong 5 phút", AutoSize = true }, code, pair]);
        Controls.Add(list); Controls.Add(status); Controls.Add(pairing); Controls.Add(toolbar);
        trayMenu.Items.Add("Mở widget", null, (_, _) => ShowWidget());
        trayMenu.Items.Add("Làm mới", null, async (_, _) => await RefreshSnapshot());
        trayMenu.Items.Add("Cài đặt", null, (_, _) => Options());
        trayMenu.Items.Add("Thoát", null, (_, _) => Close());
        tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "VPS Control", ContextMenuStrip = trayMenu, Visible = true };
        tray.DoubleClick += (_, _) => ShowWidget();
        pair.Click += async (_, _) => await Pair();
        disconnect.Click += (_, _) => Disconnect("Đã ngắt kết nối. Thu hồi thiết bị trên panel nếu cần.");
        refresh.Click += async (_, _) => await RefreshSnapshot();
        options.Click += (_, _) => Options(); hide.Click += (_, _) => Hide();
        timer.Tick += async (_, _) => { Render(); await RefreshSnapshot(); };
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
        Shown += async (_, _) => { if (state.Credential is not null) { timer.Start(); await RefreshSnapshot(); } };
    }
    private void SetStatus(string message) { status.Text = message; status.AccessibleDescription = message; }
    private void ShowWidget() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    private void ApplyStyle()
    {
        Color baseColor = settings.Dark ? Color.FromArgb(22, 28, 39) : Color.FromArgb(245, 247, 252);
        Color accent = settings.Palette switch { 1 => Color.FromArgb(149, 125, 238), 2 => Color.FromArgb(35, 157, 193), _ => Color.FromArgb(29, 155, 112) };
        // ponytail: bounded painted tint, NOT actual desktop transparency; text stays fully opaque.
        double blend = settings.Blend / 100.0;
        Color background = Color.FromArgb((int)(baseColor.R * (1 - blend) + accent.R * blend),
            (int)(baseColor.G * (1 - blend) + accent.G * blend), (int)(baseColor.B * (1 - blend) + accent.B * blend));
        Color foreground = settings.Dark ? Color.WhiteSmoke : Color.FromArgb(14, 20, 28);
        void Style(Control control)
        {
            control.BackColor = background; control.ForeColor = foreground;
            foreach (Control child in control.Controls) Style(child);
        }
        Style(this); list.Accent = settings.Dark ? Color.FromArgb(110, 229, 188) : accent;
        TopMost = settings.Topmost; list.Invalidate();
    }
    private void Render()
    {
        if (closing) return;
        pairing.Visible = state.Credential is null;
        disconnect.Enabled = state.Credential is not null || busy;
        pair.Enabled = !busy;
        int previous = list.SelectedIndex;
        list.BeginUpdate(); list.Items.Clear();
        if (state.Snapshot is Snapshot snapshot && state.Credential is not null)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            foreach (var s in snapshot.Servers.Where(s => settings.SelectAll || settings.Selected.Contains(s.Id, StringComparer.Ordinal)))
            {
                list.Items.Add(DisplayRow.Create(snapshot, s, now));
            }
        }
        if (list.Items.Count > 0) list.SelectedIndex = Math.Clamp(previous, 0, list.Items.Count - 1);
        list.EndUpdate();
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
        busy = true; long generation = state.Generation; var cancel = lifetime.Token;
        try
        {
            var bytes = await api.Call(credential.Origin, credential.Token, null, cancel);
            if (closing || generation != state.Generation) return;
            var snapshot = Snapshot.Parse(bytes, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            if (state.Accept(generation, snapshot))
                SetStatus($"Đã nhận lúc {DateTime.Now:HH:mm:ss} · {snapshot.Servers.Count} VPS được phép · tự cập nhật 60 giây" +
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
            ? "Panel giới hạn tần suất. Chờ lần cập nhật kế tiếp (60 giây)."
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
        try
        {
            using var dialog = new SettingsDialog(settings, state.Snapshot?.Servers ?? []);
            activeSettings = dialog;
            long generation = state.Generation;
            if (dialog.ShowDialog(this) != DialogResult.OK || closing || generation != state.Generation) return;
            dialog.Apply(settings);
            Autorun.Set(dialog.Autorun);
            store.SaveSettings(settings); ApplyStyle(); Render();
        }
        catch { SetStatus("Không lưu được cài đặt/quyền HKCU. Kiểm tra lại; một phần thay đổi có thể đã được lưu."); }
        finally { activeSettings = null; }
    }
    private void Shutdown()
    {
        if (closing) return;
        closing = true; timer.Stop(); timer.Dispose(); state.Clear(); lifetime.Cancel();
        tray.Visible = false; tray.Dispose(); trayMenu.Dispose(); api.Dispose();
        Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        settings.X = b.X; settings.Y = b.Y; settings.Width = b.Width; settings.Height = b.Height;
        try { store.SaveSettings(settings); } catch { /* No secret or exception text in UI/logs. */ }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { Shutdown(); lifetime.Dispose(); }
        base.Dispose(disposing);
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
    private readonly CheckedListBox servers = new() { Width = 365, Height = 140, CheckOnClick = true, AccessibleName = "Chọn một hoặc nhiều VPS" };
    private readonly CheckBox all = new() { Text = "Tất cả VPS được phép (kể cả VPS mới)", AutoSize = true };
    private readonly CheckBox dark = new() { Text = "Giao diện tối", AutoSize = true };
    private readonly CheckBox top = new() { Text = "Luôn ở trên cùng", AutoSize = true };
    private readonly CheckBox autorun = new() { Text = "Mở cùng Windows (HKCU, không cần admin)", AutoSize = true };
    private readonly ComboBox palette = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, AccessibleName = "Bảng màu nền" };
    private readonly NumericUpDown blend = new() { Minimum = 0, Maximum = 40, AccessibleName = "Độ pha nền, 0 đến 40 phần trăm" };
    internal bool Autorun => autorun.Checked;
    internal SettingsDialog(Settings settings, List<Server> available)
    {
        Text = "Cài đặt widget"; StartPosition = FormStartPosition.CenterParent; MinimizeBox = false; MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog; ClientSize = new Size(410, 540); AutoScroll = true;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        panel.Controls.AddRange([new Label { Text = "Máy chủ hiển thị (phạm vi do panel quyết định)", AutoSize = true }, all, servers, dark,
            new Label { Text = "Bảng màu", AutoSize = true }, palette,
            new Label { Text = "Pha nền 0–40% (không xuyên thấu desktop)", AutoSize = true }, blend, top, autorun]);
        palette.Items.AddRange(["Xanh lá", "Tím", "Xanh biển"]); palette.SelectedIndex = settings.Palette;
        all.Checked = settings.SelectAll; dark.Checked = settings.Dark; top.Checked = settings.Topmost; blend.Value = settings.Blend;
        autorun.Checked = VpsControlWidget.Autorun.Enabled();
        foreach (var server in available) servers.Items.Add(new Choice(server.Id, server.Name), settings.Selected.Contains(server.Id, StringComparer.Ordinal));
        servers.Enabled = !all.Checked;
        all.CheckedChanged += (_, _) => servers.Enabled = !all.Checked;
        var buttons = new FlowLayoutPanel { AutoSize = true };
        var save = new Button { Text = "Lưu", AutoSize = true };
        var cancel = new Button { Text = "Hủy", DialogResult = DialogResult.Cancel, AutoSize = true };
        save.Click += (_, _) =>
        {
            if (!all.Checked && servers.CheckedItems.Count == 0) { MessageBox.Show(this, "Chọn ít nhất một VPS hoặc bật tất cả VPS."); return; }
            DialogResult = DialogResult.OK;
        };
        buttons.Controls.AddRange([save, cancel]); panel.Controls.Add(buttons); Controls.Add(panel);
        AcceptButton = save; CancelButton = cancel;
    }
    internal void Apply(Settings settings)
    {
        settings.Dark = dark.Checked; settings.Topmost = top.Checked; settings.Palette = palette.SelectedIndex;
        settings.Blend = (int)blend.Value; settings.SelectAll = all.Checked;
        settings.Selected = servers.CheckedItems.Cast<Choice>().Select(s => s.Id).ToArray();
    }
    private sealed record Choice(string Id, string Name) { public override string ToString() => Name; }
}
