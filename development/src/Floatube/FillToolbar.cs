namespace Floatube;

// A small owned tool window can extend beyond the WebView without covering
// YouTube's own controls. The player and its iframe keep their original bounds.
internal sealed class FillToolbar : Form
{
    readonly Dictionary<string, Button> buttons = new();
    readonly ToolTip tips = new();

    internal FillToolbar(Action<string> command)
    {
        Text = "Floatube 視窗控制";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(17, 25, 34);
        ForeColor = Color.FromArgb(214, 232, 226);
        foreach (var item in new[] {
            ("restore", "↙ 還原", "恢復操作介面（Esc）"),
            ("collapse", "⌃", "收合並暫停"),
            ("minimize", "−", "最小化並暫停"),
            ("close", "×", "關閉") })
        {
            var button = new Button {
                Text = item.Item2, AccessibleName = item.Item3,
                FlatStyle = FlatStyle.Flat, ForeColor = ForeColor,
                BackColor = BackColor, TabStop = false, Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = item.Item1 == "close"
                ? Color.FromArgb(163, 61, 70) : Color.FromArgb(41, 50, 63);
            string action = item.Item1;
            button.Click += (_, _) => command(action);
            tips.SetToolTip(button, item.Item3);
            buttons.Add(action, button);
            Controls.Add(button);
        }
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams {
        get { var value = base.CreateParams; value.ExStyle |= 0x08000080; return value; }
    }
    internal void ScaleFor(int dpi)
    {
        int U(int value) => (int)Math.Round(value * dpi / 96.0);
        Size = new Size(U(174), U(36));
        buttons["restore"].Bounds = new Rectangle(U(4), U(3), U(68), U(30));
        int x = 73;
        foreach (string action in new[] { "collapse", "minimize", "close" }) {
            buttons[action].Bounds = new Rectangle(U(x), U(3), U(32), U(30));
            x += 32;
        }
    }

    internal bool PlaceOutside(Rectangle player, Rectangle work)
    {
        int x = Math.Clamp(player.Right - Width - 8, work.Left, Math.Max(work.Left, work.Right - Width));
        var candidates = new[] {
            new Rectangle(x, player.Top - Height, Width, Height),
            new Rectangle(x, player.Bottom, Width, Height),
            new Rectangle(player.Right, Math.Clamp(player.Top, work.Top, Math.Max(work.Top, work.Bottom-Height)), Width, Height),
            new Rectangle(player.Left-Width, Math.Clamp(player.Top, work.Top, Math.Max(work.Top, work.Bottom-Height)), Width, Height)
        };
        foreach (var candidate in candidates) {
            if (!work.Contains(candidate) || candidate.IntersectsWith(player)) continue;
            Bounds = candidate;
            return true;
        }
        return false;
    }
    internal void ClickAction(string action) => buttons[action].PerformClick();
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        using var pen = new Pen(Color.FromArgb(83, 101, 115));
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
    protected override void Dispose(bool disposing) {
        if (disposing) tips.Dispose();
        base.Dispose(disposing);
    }
}
