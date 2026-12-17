using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Floatube;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length > 0 && args[0].StartsWith("chrome-extension://", StringComparison.Ordinal))
        {
            Environment.ExitCode = NativeHost.Run(args[0]);
            return;
        }
        VideoLink? startupVideo = null;
        int urlIndex = Array.IndexOf(args, "--url");
        if (urlIndex >= 0 && (urlIndex + 1 >= args.Length || !VideoLink.TryParse(args[urlIndex + 1], out startupVideo)))
        {
            MessageBox.Show("請使用有效的 YouTube 影片網址。", "Floatube");
            Environment.ExitCode = 1;
            return;
        }
        ApplicationConfiguration.Initialize();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => File.AppendAllText(
            Path.Combine(AppContext.BaseDirectory, "crash.log"), e.ExceptionObject + Environment.NewLine);
        bool closeTest = args.Contains("--self-test-fill-close");
        bool test = args.Contains("--self-test") || closeTest;
        if (test)
        {
            Application.Run(new PlayerWindow(true, testClose: closeTest));
            return;
        }
        using var singleton = new Mutex(false, PlayerInstance.MutexName);
        bool owner;
        try { owner = singleton.WaitOne(0); }
        catch (AbandonedMutexException) { owner = true; }
        if (!owner)
        {
            try
            {
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    if (PlayerInstance.TryForward(startupVideo, args.Contains("--play"), out _)) return;
                    Thread.Sleep(50);
                }
                MessageBox.Show("執行中的 Floatube 尚未就緒，請稍後再試。", "Floatube");
            }
            catch (IOException e) { MessageBox.Show(e.Message, "Floatube"); }
            Environment.ExitCode = 1;
            return;
        }
        try { Application.Run(new PlayerWindow(false, startupVideo, args.Contains("--play"))); }
        finally { singleton.ReleaseMutex(); }
    }
}

internal sealed class Preferences
{
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
    public int Width { get; set; } = 720;
    public int Height { get; set; } = 570;
    public int Opacity { get; set; } = 100;
    public bool Pinned { get; set; } = true;
    public string Dock { get; set; } = "float";
}

internal sealed class PlayerWindow : Form
{
    const string Origin = "https://local.floatube";
    readonly WebView2 browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(17, 21, 27) };
    readonly string data = Path.Combine(AppContext.BaseDirectory, "Data");
    readonly bool selfTest;
    readonly bool testFillClose;
    bool startupPlay;
    Preferences preferences = new();
    bool ready, collapsed, changingBounds, fullScreen, fillBeforeCollapse;
    nint instanceWindow;
    FillToolbar? fillToolbar;
    bool syncingToolbar;
    Rectangle? preToolbarBounds;
    Rectangle expanded; Point? dragStart; Point dragLocation; Rectangle resizeBounds; string resizeEdge = "";
    string dockSide = "float";
    VideoLink? currentVideo;
    readonly TaskCompletionSource pageReady = new();
    readonly TaskCompletionSource browserReady = new();

    public PlayerWindow(bool test, VideoLink? startupVideo = null, bool play = false, bool testClose = false)
    {
        selfTest = test;
        testFillClose = testClose;
        currentVideo = startupVideo;
        startupPlay = play;
        Directory.CreateDirectory(data);
        if (!test)
        {
            try
            {
                preferences = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Path.Combine(data, "settings.json"))) ?? new();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        }
        Text = "Floatube · YouTube 浮動播放器";
        Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "Assets", "floatube.ico"));
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(44, 53, 66);
        Padding = new Padding(0);
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(460, 470);
        var work = Screen.PrimaryScreen!.WorkingArea;
        var size = new Size(Math.Clamp(preferences.Width, 460, work.Width), Math.Clamp(preferences.Height, 470, work.Height));
        Bounds = new Rectangle(preferences.X < 0 ? work.Right - size.Width - 32 : preferences.X,
            preferences.Y < 0 ? work.Top + 72 : preferences.Y, size.Width, size.Height);
        FitOnScreen();
        TopMost = preferences.Pinned;
        Opacity = Math.Clamp(preferences.Opacity, 35, 100) / 100.0;
        Controls.Add(browser);
        Shown += async (_, _) =>
        {
            await InitializeBrowser();
            if (selfTest)
            {
                if (testFillClose) await RunFillCloseTest();
                else await RunSelfTests();
            }
        };
        ResizeEnd += (_, _) =>
        {
            if (collapsed || changingBounds || fullScreen) return;
            dockSide = "float";
            PushState();
        };
        FormClosing += (_, _) =>
        {
            if (selfTest) return;
            var b = collapsed ? expanded : Bounds;
            preferences.X = b.X; preferences.Y = b.Y;
            preferences.Width = b.Width; preferences.Height = b.Height;
            preferences.Dock = dockSide; preferences.Pinned = TopMost;
            try { File.WriteAllText(Path.Combine(data, "settings.json"), JsonSerializer.Serialize(preferences, new JsonSerializerOptions { WriteIndented = true })); }
            catch (IOException e) { Log("settings-save-failed", e.Message); }
        };
        SizeChanged += (_, _) => {
            if (WindowState == FormWindowState.Minimized && ready) Send(new { type = "pause" });
            SyncFillToolbar();
        };
        LocationChanged += (_, _) => SyncFillToolbar();
        VisibleChanged += (_, _) => SyncFillToolbar();
        DpiChanged += (_, _) => SyncFillToolbar();
        FormClosed += (_, _) => fillToolbar?.Dispose();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (!selfTest)
        {
            instanceWindow = Handle;
            PlayerInstance.Publish(instanceWindow);
        }
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (instanceWindow != 0)
        {
            PlayerInstance.Unpublish(instanceWindow);
            instanceWindow = 0;
        }
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == PlayerInstance.CopyDataMessage)
        {
            if (PlayerInstance.TryRead(message.LParam, out var video, out bool play))
            {
                AcceptExternalVideo(video, play);
                message.Result = 1;
            }
            else message.Result = 0;
            return;
        }
        base.WndProc(ref message);
    }

    void AcceptExternalVideo(VideoLink? video, bool play)
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (collapsed) ToggleCollapse();
        Show();
        BringToFront();
        Activate();
        if (video is not null)
        {
            currentVideo = video;
            startupPlay = play;
            Send(new { type = "video", id = video.Id, start = video.Start, play });
            Log("external-video", $"{video.Id} start={video.Start} play={play}");
        }
    }

    int U(int value) => (int)Math.Round(value * DeviceDpi / 96.0);

    async Task InitializeBrowser()
    {
        try
        {
            string fixedRuntime = Path.Combine(AppContext.BaseDirectory, "WebView2Runtime");
            bool portable = File.Exists(Path.Combine(AppContext.BaseDirectory, "portable-runtime.json"));
            bool bundled = File.Exists(Path.Combine(fixedRuntime, "msedgewebview2.exe"));
            if (portable && !bundled)
                throw new FileNotFoundException("攜帶版缺少 WebView2Runtime，請將整個 ZIP 完整解壓後再開啟。");
            if (bundled) PrepareFixedRuntimePermissions(fixedRuntime);
            var environment = await CoreWebView2Environment.CreateAsync(bundled ? fixedRuntime : null,
                Path.Combine(data, selfTest ? "TestWebView2" : "WebView2"));
            await browser.EnsureCoreWebView2Async(environment);
            var core = browser.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping("local.floatube", Path.Combine(AppContext.BaseDirectory, "Assets"), CoreWebView2HostResourceAccessKind.DenyCors);
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsBuiltInErrorPageEnabled = false;
            core.NewWindowRequested += (_, e) => { e.Handled = true; Send(new { type = "notice", text = "外部連結請用「在 YouTube 開啟」。" }); };
            core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_, e) => e.Cancel = true;
            core.NavigationStarting += (_, e) =>
            {
                if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.GetLeftPart(UriPartial.Authority) != Origin)
                    e.Cancel = true;
            };
            core.ProcessFailed += (_, e) => { Log("webview-process-failed", e.ProcessFailedKind.ToString()); Send(new { type = "notice", text = "播放器程序中斷，請關閉後重新開啟。" }); };
            core.WebMessageReceived += OnWebMessage;
            core.ContainsFullScreenElementChanged += (_, _) =>
            {
                if (!core.ContainsFullScreenElement) return;
                // Treat YouTube's button as window-fill. Leave browser fullscreen
                // because that rendering path drops captions in this embedded view.
                SetFullScreen(!fullScreen);
                Send(new { type = "leave-browser-fullscreen" });
            };
            browser.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape && fullScreen)
                {
                    e.Handled = true;
                    BeginInvoke((Action)(() =>
                    {
                        SetFullScreen(false);
                        Send(new { type = "leave-browser-fullscreen" });
                    }));
                }
            };
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) Log("navigation-failed", e.WebErrorStatus.ToString());
            };
            await core.AddScriptToExecuteOnDocumentCreatedAsync(
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assets", "captions-bridge.js")));
            core.Navigate(Origin + "/index.html");
            browserReady.TrySetResult();
            Log("startup", "WebView2 " + environment.BrowserVersionString + (bundled ? " bundled" : " installed"));
            Log("dotnet-runtime", typeof(object).Assembly.Location);
        }
        catch (Exception e)
        {
            Log("startup-failed", e.ToString());
            browserReady.TrySetException(e);
            MessageBox.Show(this, "播放器無法啟動。\n\n請確認 Microsoft Edge WebView2 Runtime 已安裝。\n\n" + e.Message,
                "Floatube", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    static void PrepareFixedRuntimePermissions(string runtimePath)
    {
        // Microsoft requires these two read/execute grants for unpackaged Fixed
        // Version WebView2 on Windows 10. They apply only to our bundled runtime.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        var directory = new DirectoryInfo(runtimePath);
        var security = directory.GetAccessControl();
        bool changed = false;
        foreach (string sid in new[] { "S-1-15-2-1", "S-1-15-2-2" })
        {
            var identity = new SecurityIdentifier(sid);
            bool present = security.GetAccessRules(true, true, typeof(SecurityIdentifier))
                .OfType<FileSystemAccessRule>().Any(rule =>
                    rule.IdentityReference.Equals(identity) &&
                    rule.AccessControlType == AccessControlType.Allow &&
                    (rule.FileSystemRights & FileSystemRights.ReadAndExecute) == FileSystemRights.ReadAndExecute &&
                    (rule.InheritanceFlags & (InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit)) ==
                        (InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit));
            if (present) continue;
            security.AddAccessRule(new FileSystemAccessRule(identity,
                FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
            changed = true;
        }
        if (changed) directory.SetAccessControl(security);
    }

    void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var source) || source.GetLeftPart(UriPartial.Authority) != Origin) return;
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var message = document.RootElement;
            string command = message.GetProperty("type").GetString() ?? "";
            switch (command)
            {
                case "ready":
                    ready = true;
                    SetDock(preferences.Dock);
                    PushState();
                    pageReady.TrySetResult();
                    if (currentVideo is not null)
                    {
                        Send(new { type = "video", id = currentVideo.Id, start = currentVideo.Start, play = startupPlay });
                        Log("startup-video", $"{currentVideo.Id} start={currentVideo.Start} play={startupPlay}");
                    }
                    break;
                case "load":
                    if (!VideoLink.TryParse(message.GetProperty("url").GetString() ?? "", out var video))
                        Send(new { type = "notice", text = "請貼上有效的 YouTube 影片網址（支援 watch、youtu.be、Shorts、直播網址）。", error = true });
                    else
                    {
                        currentVideo = video;
                        Send(new { type = "video", id = video!.Id, start = video.Start });
                    }
                    break;
                case "opacity":
                    preferences.Opacity = Math.Clamp(message.GetProperty("value").GetInt32(), 35, 100);
                    if (!collapsed) Opacity = preferences.Opacity / 100.0;
                    break;
                case "pin":
                    TopMost = !TopMost;
                    PushState(); Log("pin", TopMost.ToString());
                    break;
                case "dock": SetDock(message.GetProperty("value").GetString() ?? "float"); break;
                case "collapse": HandleWindowCommand(command); break;
                case "fill": SetFullScreen(!fullScreen); break;
                case "restore":
                case "minimize":
                case "close": HandleWindowCommand(command); break;
                case "drag-start":
                    dragStart = Cursor.Position;
                    dragLocation = Location;
                    dockSide = "float";
                    PushState();
                    Log("drag", "start");
                    break;
                case "drag-move":
                    if (dragStart is Point start)
                    {
                        var cursor = new Point(start.X + message.GetProperty("dx").GetInt32(), start.Y + message.GetProperty("dy").GetInt32());
                        Location = new Point(dragLocation.X + cursor.X - start.X, dragLocation.Y + cursor.Y - start.Y);
                    }
                    break;
                case "drag-end":
                    dragStart = null;
                    FitOnScreen();
                    Log("drag", $"end {Left},{Top}");
                    break;
                case "resize-start":
                    resizeBounds = Bounds;
                    resizeEdge = message.GetProperty("edge").GetString() ?? "";
                    dockSide = "float"; PushState();
                    break;
                case "resize-move":
                    if (!collapsed && resizeEdge.Length > 0)
                        ApplyResize(message.GetProperty("dx").GetInt32(), message.GetProperty("dy").GetInt32());
                    break;
                case "resize-end":
                    resizeEdge = "";
                    FitOnScreen();
                    Log("resize", $"{Width}x{Height}");
                    break;
                case "external":
                    if (currentVideo != null)
                        Process.Start(new ProcessStartInfo("https://www.youtube.com/watch?v=" + currentVideo.Id + (currentVideo.Start > 0 ? "&t=" + currentVideo.Start : "")) { UseShellExecute = true });
                    break;
                case "diagnostic":
                    Log("player", message.GetProperty("value").ToString());
                    break;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            Log("command-failed", ex.Message);
            Send(new { type = "notice", text = "操作未完成，請再試一次。", error = true });
        }
    }

    void Send(object value)
    {
        if (ready && browser.CoreWebView2 != null) browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(value));
    }

    void PushState() => Send(new
    {
        type = "settings", pinned = TopMost, opacity = preferences.Opacity,
        dock = dockSide, collapsed, fullscreen = fullScreen
    });

    void FitOnScreen()
    {
        var work = Screen.FromRectangle(Bounds).WorkingArea;
        Bounds = new Rectangle(Math.Clamp(Left, work.Left, Math.Max(work.Left, work.Right - Width)),
            Math.Clamp(Top, work.Top, Math.Max(work.Top, work.Bottom - Height)),
            Math.Min(Width, work.Width), Math.Min(Height, work.Height));
    }

    void SetDock(string side)
    {
        if (fullScreen || side is not ("left" or "right" or "top" or "bottom" or "float")) return;
        dockSide = side;
        if (side != "float")
        {
            var work = Screen.FromRectangle(Bounds).WorkingArea;
            changingBounds = true;
            Location = side switch
            {
                "left" => new Point(work.Left, Math.Clamp(Top, work.Top, Math.Max(work.Top, work.Bottom - Height))),
                "right" => new Point(work.Right - Width, Math.Clamp(Top, work.Top, Math.Max(work.Top, work.Bottom - Height))),
                "bottom" => new Point(Math.Clamp(Left, work.Left, Math.Max(work.Left, work.Right - Width)), work.Bottom - Height),
                _ => new Point(Math.Clamp(Left, work.Left, Math.Max(work.Left, work.Right - Width)), work.Top)
            };
            changingBounds = false;
        }
        PushState(); Log("dock", side);
    }

    void HandleWindowCommand(string command)
    {
        switch (command) {
            case "restore":
                SetFullScreen(false);
                Send(new { type = "leave-browser-fullscreen" });
                break;
            case "collapse": ToggleCollapse(); break;
            case "minimize": Send(new { type = "pause" }); WindowState = FormWindowState.Minimized; break;
            case "close": Close(); break;
        }
    }

    void SyncFillToolbar()
    {
        if (syncingToolbar || IsDisposed) return;
        syncingToolbar = true;
        try {
            if (!fullScreen || collapsed || WindowState == FormWindowState.Minimized || !Visible) {
                fillToolbar?.Hide();
                return;
            }
            fillToolbar ??= new FillToolbar(HandleWindowCommand);
            fillToolbar.ScaleFor(DeviceDpi);
            fillToolbar.Opacity = Opacity;
            fillToolbar.TopMost = TopMost;
            var work = Screen.FromRectangle(Bounds).WorkingArea;
            if (!fillToolbar.PlaceOutside(Bounds, work)) {
                // If the player occupies every edge, make one strip of room.
                preToolbarBounds ??= Bounds;
                Bounds = new Rectangle(Left, work.Top + fillToolbar.Height,
                    Width, Math.Min(Height, work.Height - fillToolbar.Height));
                fillToolbar.PlaceOutside(Bounds, work);
            }
            if (!fillToolbar.Visible) fillToolbar.Show(this);
        }
        finally { syncingToolbar = false; }
    }

    async Task CaptureFillPreview()
    {
        using var stream = new MemoryStream();
        await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
        stream.Position = 0;
        using var player = Image.FromStream(stream);
        var area = Rectangle.Union(Bounds, fillToolbar!.Bounds);
        using var preview = new Bitmap(area.Width, area.Height);
        using var graphics = Graphics.FromImage(preview);
        graphics.Clear(Color.FromArgb(38, 44, 53));
        graphics.DrawImage(player, Left-area.Left, Top-area.Top, Width, Height);
        using var toolbar = new Bitmap(fillToolbar.Width, fillToolbar.Height);
        fillToolbar.DrawToBitmap(toolbar, new Rectangle(Point.Empty, toolbar.Size));
        graphics.DrawImageUnscaled(toolbar, fillToolbar.Left-area.Left, fillToolbar.Top-area.Top);
        preview.Save(Path.Combine(data, "fill-controls-preview.png"));
    }

    void SetFullScreen(bool enabled)
    {
        if (enabled == fullScreen) return;
        // Keep both the native bounds and the existing iframe unchanged.
        // Expand its normal playback layout, retaining YouTube's caption layer.
        fullScreen = enabled;
        if (!enabled && preToolbarBounds is Rectangle original) {
            preToolbarBounds = null;
            Bounds = original;
        }
        SyncFillToolbar();
        PushState();
        Log("window-fill", $"{enabled} {Width}x{Height}");
    }

    void ToggleCollapse()
    {
        changingBounds = true;
        if (!collapsed)
        {
            fillBeforeCollapse = fullScreen;
            if (fullScreen) SetFullScreen(false);
            Send(new { type = "pause" });
            expanded = Bounds;
            collapsed = true;
            MinimumSize = new Size(U(240), U(54));
            Size = new Size(U(264), U(54));
            Opacity = 1;
        }
        else
        {
            collapsed = false;
            MinimumSize = new Size(U(460), U(470));
            Bounds = new Rectangle(Left, Top, expanded.Width, expanded.Height);
            Opacity = preferences.Opacity / 100.0;
            FitOnScreen();
        }
        changingBounds = false;
        SetDock(dockSide);
        if (!collapsed && fillBeforeCollapse)
        {
            fillBeforeCollapse = false;
            SetFullScreen(true);
        }
        PushState(); Log("collapsed", collapsed.ToString());
    }

    void ApplyResize(int dx, int dy)
    {
        int left = resizeBounds.Left, right = resizeBounds.Right;
        int top = resizeBounds.Top, bottom = resizeBounds.Bottom;
        if (resizeEdge.Contains('w')) left += dx;
        if (resizeEdge.Contains('e')) right += dx;
        if (resizeEdge.Contains('n')) top += dy;
        if (resizeEdge.Contains('s')) bottom += dy;
        if (right - left < MinimumSize.Width)
        {
            if (resizeEdge.Contains('w')) left = right - MinimumSize.Width;
            else right = left + MinimumSize.Width;
        }
        if (bottom - top < MinimumSize.Height)
        {
            if (resizeEdge.Contains('n')) top = bottom - MinimumSize.Height;
            else bottom = top + MinimumSize.Height;
        }
        Bounds = Rectangle.FromLTRB(left, top, right, bottom);
    }
    void Log(string kind, string detail)
    {
        try { File.AppendAllText(Path.Combine(data, selfTest ? "self-test-session.log" : "session.log"), $"{DateTimeOffset.Now:O} {kind} {detail}{Environment.NewLine}"); }
        catch (IOException) { }
    }

    async Task RunFillCloseTest()
    {
        await browserReady.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await pageReady.Task.WaitAsync(TimeSpan.FromSeconds(20));
        SetFullScreen(true);
        await Task.Delay(150);
        FormClosing += (_, _) => File.WriteAllText(Path.Combine(data, "fill-close-test.json"),
            JsonSerializer.Serialize(new { pass = fullScreen, closedFromFill = true }));
        try { fillToolbar!.ClickAction("close"); }
        catch (Exception) when (IsDisposed || Disposing) { }
    }

    async Task RunSelfTests()
    {
        var results = new List<object>();
        void Check(string name, bool pass) => results.Add(new { name, pass });
        try
        {
            await browserReady.Task.WaitAsync(TimeSpan.FromSeconds(20));
            await pageReady.Task.WaitAsync(TimeSpan.FromSeconds(20));
            foreach (var fixture in new (string input, string? id, int start)[]
            {
                ("https://www.youtube.com/watch?v=M7lc1UVf-VE&t=1m30s", "M7lc1UVf-VE", 90),
                ("https://youtu.be/M7lc1UVf-VE?t=25", "M7lc1UVf-VE", 25),
                ("https://www.youtube.com/shorts/M7lc1UVf-VE", "M7lc1UVf-VE", 0),
                ("https://www.youtube.com/live/M7lc1UVf-VE?start=60", "M7lc1UVf-VE", 60),
                ("M7lc1UVf-VE", "M7lc1UVf-VE", 0),
                ("https://youtube.com.evil.test/watch?v=M7lc1UVf-VE", null, 0),
                ("file:///C:/secret.txt", null, 0),
                ("https://youtu.be/bad", null, 0),
                ("https://example.com/M7lc1UVf-VE", null, 0),
                ("https://youtube.com/watch?v=M7lc1UVf-VE&t=-10", "M7lc1UVf-VE", 0)
            })
            {
                bool accepted = VideoLink.TryParse(fixture.input, out var v);
                Check("URL " + fixture.input, fixture.id is null ? !accepted : accepted && v!.Id == fixture.id && v.Start == fixture.start);
            }
            TopMost = false; Check("Native unpin", !TopMost);
            TopMost = true; Check("Native pin", TopMost);
            preferences.Opacity = 55; Opacity = .55;
            Check("Native opacity property", Math.Abs(Opacity - .55) < .01);
            bool layered = GetLayeredWindowAttributes(Handle, out _, out byte alpha, out uint flags);
            Check("Win32 layered alpha", layered && (flags & 2) != 0 && Math.Abs(alpha - 140) <= 1);
            Opacity = 1; preferences.Opacity = 100;
            foreach (string side in new[] { "left", "right", "top", "bottom" })
            {
                SetDock(side); var area = Screen.FromRectangle(Bounds).WorkingArea;
                Check("Native dock " + side, side == "left" ? Left == area.Left : side == "right" ? Right == area.Right : side == "top" ? Top == area.Top : Bottom == area.Bottom);
            }
            SetDock("float");
            var initialSize = Size;
            resizeBounds = Bounds; resizeEdge = "se";
            ApplyResize(32, 24);
            Check("Native southeast resize", Width == initialSize.Width + 32 && Height == initialSize.Height + 24);
            resizeBounds = Bounds; resizeEdge = "nw";
            var oldRight = Right; var oldBottom = Bottom;
            ApplyResize(10000, 10000);
            Check("Resize minimum and opposite anchor", Size == MinimumSize && Right == oldRight && Bottom == oldBottom);
            resizeEdge = "";
            Size = initialSize;
            SetDock("bottom");
            var before = Size;
            ToggleCollapse(); Check("Native collapse", collapsed && Height == U(54) && Opacity == 1);
            Check("Bottom dock survives collapse", Bottom == Screen.FromRectangle(Bounds).WorkingArea.Bottom);
            ToggleCollapse(); Check("Native expand restores size", !collapsed && Size == before);
            Check("Bottom dock survives expand", Bottom == Screen.FromRectangle(Bounds).WorkingArea.Bottom);
            preferences.Opacity = 55; Opacity = .55;
            var normalBounds = Bounds;
            await browser.CoreWebView2.ExecuteScriptAsync("""
                const fixture = document.createElement('iframe');
                fixture.id = 'player'; fixture.src = 'about:blank';
                document.querySelector('#player').replaceWith(fixture);
                document.querySelector('#player-wrap').hidden = false;
                window.fillFixture = fixture;
                """);
            SetFullScreen(true);
            await Task.Delay(200);
            using var fillLayout = JsonDocument.Parse(await browser.CoreWebView2.ExecuteScriptAsync("""
                (() => {
                    const frame = document.querySelector('#player'), rect = frame.getBoundingClientRect();
                    return {sameFrame: frame === window.fillFixture,
                        fillsViewport: Math.abs(rect.width - innerWidth) < 1 && Math.abs(rect.height - innerHeight) < 1,
                        normalBrowserMode: document.fullscreenElement === null};
                })()
                """));
            Check("Fill retains same iframe and playback context", fillLayout.RootElement.GetProperty("sameFrame").GetBoolean());
            Check("Fill iframe covers small viewport", fillLayout.RootElement.GetProperty("fillsViewport").GetBoolean());
            Check("Fill avoids browser fullscreen and offers restore", fillLayout.RootElement.GetProperty("normalBrowserMode").GetBoolean() && fillToolbar?.Visible == true);
            await browser.CoreWebView2.ExecuteScriptAsync("""
                window.dispatchEvent(new MessageEvent('message', {origin:'https://www.youtube.com',
                    source:document.querySelector('#player').contentWindow,
                    data:{type:'floatube-cc',text:'字幕測試',bottom:14,fontSize:14}}));
                """);
            var ccShown = await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#cc-overlay').textContent === '字幕測試' && !document.querySelector('#cc-overlay').hidden");
            Check("Fill displays active YouTube captions", ccShown == "true");
            Size = new Size(U(460), U(470));
            await Task.Delay(150);
            Check("Native fill toolbar lies outside video at minimum size", fillToolbar!.Visible && !Bounds.IntersectsWith(fillToolbar.Bounds));
            Check("Native fill toolbar protrudes above player", fillToolbar.Bounds.Bottom == Top);
            await CaptureFillPreview();
            var smallBounds = Bounds;
            Location = new Point(Left-9, Top-9);
            Check("Native fill toolbar follows player movement", fillToolbar.Bounds.Bottom == Top && !Bounds.IntersectsWith(fillToolbar.Bounds));
            var workForToolbar = Screen.FromRectangle(Bounds).WorkingArea;
            Location = new Point(Left, workForToolbar.Top);
            Check("Screen-top fallback remains outside video", !Bounds.IntersectsWith(fillToolbar.Bounds) && workForToolbar.Contains(fillToolbar.Bounds));
            Bounds = normalBounds;
            fillToolbar.ClickAction("restore");
            await Task.Delay(150);
            Check("Native restore hides external toolbar", !fullScreen && !fillToolbar.Visible);
            SetFullScreen(true);
            fillToolbar.ClickAction("collapse");
            await Task.Delay(150);
            Check("Fill collapse button restores compact titlebar", collapsed && !fullScreen && Height == U(54) && !fillToolbar.Visible);
            await browser.CoreWebView2.ExecuteScriptAsync("document.getElementById('collapse').click()");
            await Task.Delay(150);
            Check("Expand returns to filled player without changing opacity", !collapsed && fullScreen && Bounds == normalBounds && Math.Abs(Opacity-.55)<.01 && fillToolbar.Visible);
            fillToolbar.ClickAction("minimize");
            await Task.Delay(150);
            Check("Fill minimize button minimizes native window", WindowState == FormWindowState.Minimized && fullScreen && !fillToolbar.Visible);
            WindowState = FormWindowState.Normal;
            Check("Restoring minimized fill retains fill mode", fullScreen && Bounds == normalBounds && fillToolbar.Visible);
            await browser.CoreWebView2.ExecuteScriptAsync("""
                window.dispatchEvent(new MessageEvent('message', {origin:'https://untrusted.example',
                    source:document.querySelector('#player').contentWindow,
                    data:{type:'floatube-cc',text:'untrusted',bottom:14,fontSize:14}}));
                """);
            var ccTrusted = await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#cc-overlay').textContent === '字幕測試'");
            Check("Caption bridge rejects other origins", ccTrusted == "true");
            await browser.CoreWebView2.ExecuteScriptAsync("""
                window.dispatchEvent(new MessageEvent('message', {origin:'https://www.youtube.com',
                    source:document.querySelector('#player').contentWindow,
                    data:{type:'floatube-cc',text:'',bottom:14,fontSize:14}}));
                """);
            var ccCleared = await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#cc-overlay').hidden");
            Check("Caption overlay clears when YouTube CC clears", ccCleared == "true");
            Check("Player fill keeps floating window bounds", fullScreen && Bounds == normalBounds);
            Check("Player fill preserves opacity", Math.Abs(Opacity - .55) < .01);
            SetFullScreen(false);
            Check("Player fill exit keeps normal bounds", !fullScreen && Bounds == normalBounds);
            Check("Player fill exit preserves dock and pin", dockSide == "bottom" && TopMost);
            preferences.Opacity = 100; Opacity = 1;
            PushState();
            await Task.Delay(200);
            var html = await browser.CoreWebView2.ExecuteScriptAsync("JSON.stringify({title:document.title,bridge:!!window.chrome.webview,input:!!document.querySelector('#url'),slider:!!document.querySelector('#opacity'),body:document.body.className})");
            Check("Local UI loaded with native bridge", html.Contains("Floatube") && html.Contains("bridge") && html.Contains("true"));
            Send(new { type = "notice", text = "self-test-notice", error = true });
            await Task.Delay(100);
            var notice = await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#status').textContent");
            Check("Native to renderer notice", notice.Contains("self-test-notice"));
            Check("Isolated virtual HTTPS origin", browser.Source.GetLeftPart(UriPartial.Authority) == Origin);
            if (File.Exists(Path.Combine(AppContext.BaseDirectory, "portable-runtime.json")))
            {
                Check("Portable .NET loaded from app folder",
                    Path.GetDirectoryName(typeof(object).Assembly.Location)!.Equals(
                        Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase));
                using var browserProcess = Process.GetProcessById((int)browser.CoreWebView2.BrowserProcessId);
                string actualBrowser = browserProcess.MainModule!.FileName;
                Check("Portable WebView2 process uses bundled runtime",
                    actualBrowser.StartsWith(Path.Combine(AppContext.BaseDirectory, "WebView2Runtime") +
                        Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            }
            var beforeExternal = Bounds;
            preferences.Opacity = 55; Opacity = .55;
            ToggleCollapse();
            AcceptExternalVideo(null, false);
            Check("External request expands collapsed window", !collapsed && Bounds == beforeExternal);
            Check("External request preserves opacity and pin", Math.Abs(Opacity - .55) < .01 && TopMost);
            WindowState = FormWindowState.Minimized;
            AcceptExternalVideo(null, false);
            Check("External request restores minimized window", WindowState == FormWindowState.Normal);
        }
        catch (Exception e) { results.Add(new { name = "exception", pass = false, detail = e.ToString() }); }
        var path = Path.Combine(data, "self-test.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        Environment.ExitCode = results.Any(r => JsonSerializer.Serialize(r).Contains("\"pass\":false")) ? 1 : 0;
        Close();
    }



    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(nint hwnd, out uint key, out byte alpha, out uint flags);
}







