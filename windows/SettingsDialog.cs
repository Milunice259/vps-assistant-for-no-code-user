using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VpsControlWidget;

// Native buttons retain focus/keyboard/accessibility; paint the same surface as the widget.
internal sealed class SettingsButton : Button
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Chosen { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Color? Swatch { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Theme Colors { get; set; }
    internal SettingsButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand;
        Size = new Size(100, 36); Margin = new Padding(0, 0, 8, 0);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        using var shape = MetricList.Rounded(rect, 9);
        using var fill = new SolidBrush(Chosen ? Color.FromArgb(Colors.Dark ? 52 : 225, Colors.Dark ? 64 : 236, Colors.Dark ? 82 : 245) : Colors.Surface);
        using var line = new Pen(Chosen || Focused ? Colors.Accent : Colors.Surface, Chosen ? 2 : 1);
        e.Graphics.FillPath(fill, shape); e.Graphics.DrawPath(line, shape);
        if (Swatch is Color color)
        {
            using var brush = new SolidBrush(color);
            e.Graphics.FillEllipse(brush, Width / 2 - 10, Height / 2 - 10, 20, 20);
            if (Chosen) TextRenderer.DrawText(e.Graphics, "✓", Font, rect, color.GetBrightness() > .6 ? Color.Black : Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        else TextRenderer.DrawText(e.Graphics, Text, Font, rect, Enabled ? Colors.Foreground : Colors.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (Focused) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(rect, -5, -5), Colors.Foreground, BackColor);
    }
}

internal sealed class SettingsToggle : CheckBox
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Theme Colors { get; set; }
    internal SettingsToggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Height = 44; Width = 392; Dock = DockStyle.Top; Cursor = Cursors.Hand;
        CheckedChanged += (_, _) => Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(Width - 46, Height / 2 - 11, 42, 22);
        using var shape = MetricList.Rounded(rect, 11);
        using var fill = new SolidBrush(Checked ? Colors.Accent : Colors.Muted);
        e.Graphics.FillPath(fill, shape);
        using var knob = new SolidBrush(Colors.Dark && Checked ? Colors.Background : Color.White);
        e.Graphics.FillEllipse(knob, rect.X + (Checked ? 23 : 3), rect.Y + 3, 16, 16);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width - 60, Height), Colors.Foreground, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(0, 2, Width - 1, Height - 4), Colors.Foreground, BackColor);
    }
}

internal sealed class SettingsDialog : Form
{
    private readonly Font uiFont = new("Segoe UI", 10);
    private readonly Font headingFont = new("Segoe UI Semibold", 15);
    private readonly SettingsToggle all = new() { Text = "Tất cả VPS được cấp quyền" };
    private readonly SettingsToggle top = new() { Text = "Luôn ở trên cùng" };
    private readonly SettingsToggle autorun = new() { Text = "Mở cùng Windows" };
    private readonly CheckedListBox servers = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, CheckOnClick = true, IntegralHeight = false, AccessibleName = "Chọn VPS hiển thị" };
    private readonly Panel[] pages = new Panel[3];
    private readonly List<SettingsButton> nav = [], themes = [], accents = [], intervals = [];
    private readonly List<SettingsToggle> toggles = [];
    private readonly Label opacity = new() { TextAlign = ContentAlignment.MiddleCenter, Width = 150, Height = 36 };
    private readonly string[] modes = ["system", "light", "dark"];
    private readonly int[] seconds = [15, 30, 60, 180, 300];
    private readonly ToolTip tips = new();
    private string mode;
    private int palette, blend, refresh;
    private int pageIndex;
    internal bool Autorun => autorun.Checked;
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    internal SettingsDialog(Settings settings, List<Server> available)
    {
        mode = settings.ThemeMode; palette = settings.Palette; blend = settings.Blend; refresh = settings.RefreshSeconds;
        Text = "Cài đặt widget"; AccessibleName = "Cài đặt VPS Control";
        Font = uiFont; AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None; ClientSize = new Size(440, 520); Padding = new Padding(20);
        StartPosition = FormStartPosition.CenterParent; KeyPreview = true;
        var header = new Panel { Dock = DockStyle.Top, Height = 54 };
        var title = new Label { Text = "Cài đặt", Font = headingFont, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        void Drag(object? sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } }
        header.MouseDown += Drag; title.MouseDown += Drag;
        var close = Button("×", "Đóng cài đặt", (_, _) => { DialogResult = DialogResult.Cancel; Close(); }); close.Dock = DockStyle.Right; close.Width = 36;
        header.Controls.Add(title); header.Controls.Add(close);
        var navigation = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, WrapContents = false };
        string[] names = ["Giao diện", "Hoạt động", "Máy chủ"];
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            var button = Button(names[i], names[i], (_, _) => ShowPage(index));
            button.Width = 124; nav.Add(button); navigation.Controls.Add(button);
        }
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var save = Button("Lưu", "Lưu cài đặt", (_, _) =>
        {
            if (!all.Checked && servers.CheckedItems.Count == 0) { ShowPage(2); servers.Focus(); return; }
            DialogResult = DialogResult.OK;
        });
        var cancel = Button("Hủy", "Hủy thay đổi", (_, _) => { DialogResult = DialogResult.Cancel; Close(); });
        save.Chosen = true; cancel.DialogResult = DialogResult.Cancel;
        footer.Controls.AddRange([save, cancel]); AcceptButton = save; CancelButton = cancel;
        var body = new Panel { Dock = DockStyle.Fill };
        for (int i = 0; i < pages.Length; i++) { pages[i] = new Panel { Dock = DockStyle.Fill, AutoScroll = true }; body.Controls.Add(pages[i]); }
        var appearance = Stack(pages[0]);
        Caption(appearance, "CHẾ ĐỘ HIỂN THỊ");
        var themeRow = Row(appearance, 42);
        string[] themeNames = ["Theo Windows", "Sáng", "Tối"];
        for (int i = 0; i < modes.Length; i++)
        {
            int index = i; var button = Button(themeNames[i], themeNames[i], (_, _) => { mode = modes[index]; RefreshTheme(); });
            button.Width = 120; themes.Add(button); themeRow.Controls.Add(button);
        }
        Caption(appearance, "MÀU NHẤN");
        var colors = Row(appearance, 48);
        for (int i = 0; i < Theme.PaletteNames.Length; i++)
        {
            int index = i; var button = Button("", Theme.PaletteNames[i], (_, _) => { palette = index; RefreshTheme(); });
            button.Size = new Size(42, 38); button.Margin = new Padding(0, 0, 6, 0); accents.Add(button); colors.Controls.Add(button);
        }
        Caption(appearance, "ĐỘ ĐỤC CỬA SỔ");
        var alpha = Row(appearance, 40);
        var less = Button("−", "Giảm độ đục", (_, _) => { blend = Math.Min(40, blend + 4); RefreshTheme(); }); less.Width = 44;
        var more = Button("+", "Tăng độ đục", (_, _) => { blend = Math.Max(0, blend - 4); RefreshTheme(); }); more.Width = 44;
        alpha.Controls.AddRange([less, opacity, more]);
        var note = new Label { Text = "Giảm độ đục sẽ làm cả chữ trong hơn.", AutoSize = true, Margin = new Padding(0, 4, 0, 16) }; appearance.Controls.Add(note);
        var behavior = Stack(pages[1]); Caption(behavior, "LÀM MỚI DỮ LIỆU");
        var rates = Row(behavior, 44); string[] rateNames = ["15 giây", "30 giây", "1 phút", "3 phút", "5 phút"];
        for (int i = 0; i < seconds.Length; i++)
        {
            int index = i; var button = Button(rateNames[i], rateNames[i], (_, _) => { refresh = seconds[index]; RefreshTheme(); });
            button.Width = 72; button.Margin = new Padding(0, 0, 6, 0); intervals.Add(button); rates.Controls.Add(button);
        }
        behavior.Controls.Add(new Label { Text = "Đọc snapshot có sẵn; không quét thêm máy chủ.", AutoSize = true, Margin = new Padding(0, 4, 0, 18) });
        top.Checked = settings.Topmost; autorun.Checked = VpsControlWidget.Autorun.Enabled();
        toggles.AddRange([top, autorun, all]); behavior.Controls.Add(top); behavior.Controls.Add(autorun);
        var serverPanel = pages[2]; all.Dock = DockStyle.Top; all.Checked = settings.SelectAll;
        foreach (var server in available) servers.Items.Add(new Choice(server.Id, server.Name), settings.Selected.Contains(server.Id, StringComparer.Ordinal));
        servers.Enabled = !all.Checked; all.CheckedChanged += (_, _) => servers.Enabled = !all.Checked;
        serverPanel.Controls.Add(servers); serverPanel.Controls.Add(all);
        if (available.Count == 0) serverPanel.Controls.Add(new Label { Text = "Ghép nối và làm mới để có danh sách VPS.", Dock = DockStyle.Bottom, Height = 40 });
        Controls.Add(body); Controls.Add(footer); Controls.Add(navigation); Controls.Add(header);
        ShowPage(0);
        Shown += (_, _) => { var work = Screen.FromControl(this).WorkingArea; if (Height > work.Height) Height = work.Height; };
    }
    private SettingsButton Button(string text, string accessible, EventHandler clicked)
    {
        var button = new SettingsButton { Text = text, AccessibleName = accessible };
        button.Click += clicked; tips.SetToolTip(button, accessible); return button;
    }
    private static FlowLayoutPanel Stack(Control page)
    {
        var stack = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.TopDown };
        page.Controls.Add(stack); return stack;
    }
    private static FlowLayoutPanel Row(FlowLayoutPanel stack, int height)
    {
        var row = new FlowLayoutPanel { Width = 392, Height = height, WrapContents = false, Margin = Padding.Empty };
        stack.Controls.Add(row); return row;
    }
    private static void Caption(FlowLayoutPanel stack, string text) => stack.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(0, 12, 0, 10) });
    private void ShowPage(int index)
    {
        pageIndex = index;
        for (int i = 0; i < pages.Length; i++) { pages[i].Visible = i == index; nav[i].Chosen = i == index; }
        pages[index].BringToFront(); RefreshTheme();
    }
    internal void RefreshTheme()
    {
        if (IsDisposed) return;
        var colors = Theme.Resolve(mode, palette); colors.Apply(this);
        for (int i = 0; i < themes.Count; i++) themes[i].Chosen = modes[i] == mode;
        for (int i = 0; i < accents.Count; i++) { accents[i].Chosen = i == palette; accents[i].Swatch = Theme.Resolve(mode, i).Accent; }
        for (int i = 0; i < intervals.Count; i++) intervals[i].Chosen = seconds[i] == refresh;
        opacity.Text = $"{100 - blend * .75:0.##}%";
        void Style(Control c)
        {
            if (c is SettingsButton button) button.Colors = colors;
            if (c is SettingsToggle toggle) toggle.Colors = colors;
            c.Invalidate(); foreach (Control child in c.Controls) Style(child);
        }
        Style(this);
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e); int rounded = 2, border = unchecked((int)0xFFFFFFFE);
        DwmSetWindowAttribute(Handle, 33, ref rounded, 4); DwmSetWindowAttribute(Handle, 34, ref border, 4);
    }
    internal void Apply(Settings settings)
    {
        settings.ThemeMode = mode; settings.Dark = Theme.Resolve(mode, palette).Dark; settings.Palette = palette;
        settings.Blend = blend; settings.RefreshSeconds = refresh; settings.Topmost = top.Checked;
        settings.SelectAll = all.Checked; settings.Selected = servers.CheckedItems.Cast<Choice>().Select(x => x.Id).ToArray();
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing); if (disposing) { tips.Dispose(); uiFont.Dispose(); headingFont.Dispose(); }
    }
    private sealed record Choice(string Id, string Name) { public override string ToString() => Name; }
}
