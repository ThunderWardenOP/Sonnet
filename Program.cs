using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

ApplicationConfiguration.Initialize();
Application.Run(new Browser());

class Browser : Form
{
    readonly Panel content = new() { Dock = DockStyle.Fill };
    readonly FlowLayoutPanel side = new() { Dock = DockStyle.Left, Width = 52, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = false };
    readonly TextBox address = new() { Dock = DockStyle.Top, Font = new Font("Segoe UI", 12), PlaceholderText = "Search or enter address" };
    readonly List<(WebView2 View, Button Tab)> tabs = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 3000 };
    CoreWebView2Environment env;
    WebView2 active;
    string game;

    const string Home = "<body style='margin:0;height:100vh;display:grid;place-items:center;background:#0b1030;font:16px Segoe UI'><form action='https://www.google.com/search'><input name='q' autofocus placeholder='Search the web' style='width:520px;padding:14px;border-radius:8px;border:0'></form></body>";

    public Browser()
    {
        Text = "Sonnet"; Width = 1280; Height = 800; WindowState = FormWindowState.Maximized;
        BackColor = Color.FromArgb(20, 20, 30);
        side.BackColor = BackColor;
        var bar = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(56, 6, 8, 4) };
        bar.Controls.Add(address);
        Controls.Add(content); Controls.Add(side); Controls.Add(bar);
        side.Controls.Add(MakeButton("+", async () => await NewTab()));
        address.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter || active == null) return;
            e.SuppressKeyPress = true;
            var t = address.Text.Trim();
            if (t.Length == 0) return;
            var url = t.StartsWith("http://") || t.StartsWith("https://") ? t
                : t.Contains('.') && !t.Contains(' ') ? "https://" + t
                : "https://www.google.com/search?q=" + Uri.EscapeDataString(t);
            try { active.CoreWebView2.Navigate(url); active.Focus(); } catch (ArgumentException) { }
        };
        address.PreviewKeyDown += (s, e) => Shortcut(e.KeyData);
        Load += async (s, e) =>
        {
            var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SonnetGaming");
            env = await CoreWebView2Environment.CreateAsync(null, data);
            await NewTab();
            timer.Tick += async (a, b) => await CheckGame();
            timer.Start();
        };
    }

    static Button MakeButton(string text, Action click)
    {
        var b = new Button { Text = text, Width = 40, Height = 40, FlatStyle = FlatStyle.Flat, ForeColor = Color.White };
        b.Click += (s, e) => click();
        return b;
    }

    async Task<WebView2> NewTab(bool home = true)
    {
        var view = new WebView2 { Dock = DockStyle.Fill };
        var tab = MakeButton("⌂", () => Select(view));
        tabs.Add((view, tab));
        side.Controls.Add(tab);
        side.Controls.SetChildIndex(tab, 1);   // newest on top, under "+"
        content.Controls.Add(view);
        Select(view);
        await view.EnsureCoreWebView2Async(env);
        var core = view.CoreWebView2;
        core.SourceChanged += (s, e) => { if (view == active) ShowUrl(); };   // also fires on Shorts scroll
        core.DocumentTitleChanged += (s, e) =>
        {
            var t = core.DocumentTitle;
            tab.Text = string.IsNullOrEmpty(t) ? "⌂" : t[..1].ToUpper();
        };
        core.NewWindowRequested += async (s, e) =>
        {
            var wait = e.GetDeferral();
            var popup = await NewTab(false);
            e.NewWindow = popup.CoreWebView2;
            e.Handled = true;
            wait.Complete();
        };
        view.KeyDown += (s, e) => e.Handled = Shortcut(e.KeyData);
        if (home) core.NavigateToString(Home);
        return view;
    }

    void Select(WebView2 view)
    {
        active = view;
        foreach (var (v, b) in tabs)
        {
            v.Visible = v == view;
            b.BackColor = v == view ? Color.SlateBlue : BackColor;
        }
        view.Focus();
        ShowUrl();
    }

    void ShowUrl()
    {
        var url = active?.CoreWebView2?.Source ?? "";
        address.Text = url.StartsWith("http") ? url : "";
    }

    bool Shortcut(Keys k)
    {
        int i = tabs.FindIndex(t => t.View == active), n = tabs.Count;
        if (k == (Keys.Control | Keys.T)) BeginInvoke(async () => await NewTab());
        else if (k == (Keys.Control | Keys.Tab) && n > 0) BeginInvoke(() => Select(tabs[(i + 1) % n].View));
        else if (k == (Keys.Control | Keys.Shift | Keys.Tab) && n > 0) BeginInvoke(() => Select(tabs[(i + n - 1) % n].View));
        else if (k == (Keys.Control | Keys.W) || k == (Keys.Control | Keys.F4)) BeginInvoke(() => Close(i));
        else return false;
        return true;
    }

    void Close(int i)
    {
        if (i < 0 || i >= tabs.Count) return;
        var (v, b) = tabs[i];
        tabs.RemoveAt(i);
        side.Controls.Remove(b); b.Dispose();
        content.Controls.Remove(v); v.Dispose();
        if (tabs.Count == 0) Application.Exit();
        else Select(tabs[Math.Max(0, i - 1)].View);
    }

    static string FindGame()
    {
        var games = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["RobloxPlayerBeta"] = "Roblox", ["VALORANT-Win64-Shipping"] = "Valorant",
            ["GTA5"] = "GTA V", ["GTA5_Enhanced"] = "GTA V",
            ["Minecraft.Windows"] = "Minecraft", ["javaw"] = "Minecraft"
        };
        string found = null;
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                if (found != null || !games.TryGetValue(p.ProcessName, out var name)) continue;
                if (p.ProcessName.Equals("javaw", StringComparison.OrdinalIgnoreCase) && !p.MainWindowTitle.Contains("Minecraft")) continue;
                found = name;
            }
        }
        return found;
    }

    async Task CheckGame()
    {
        var now = FindGame();
        if (now != game)
        {
            game = now;
            Text = game == null ? "Sonnet" : $"Sonnet - Gaming Mode: {game}";
            using var me = Process.GetCurrentProcess();
            me.PriorityClass = game == null ? ProcessPriorityClass.Normal : ProcessPriorityClass.BelowNormal;
        }
        foreach (var (v, _) in tabs.ToList())
        {
            var core = v.CoreWebView2;
            if (core == null || v.IsDisposed) continue;
            core.MemoryUsageTargetLevel = game == null || v == active
                ? CoreWebView2MemoryUsageTargetLevel.Normal : CoreWebView2MemoryUsageTargetLevel.Low;
            // Suspend hidden, silent tabs. Showing a tab again wakes it.
            if (game != null && v != active && !core.IsSuspended && !core.IsDocumentPlayingAudio)
                try { await core.TrySuspendAsync(); } catch (Exception) { }
        }
    }
}
