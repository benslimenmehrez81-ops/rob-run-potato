using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using RobRun.Core;

namespace RobRun;

public partial class MainWindow : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    HardwareInfo? hw;
    readonly ObservableCollection<GameInfo> games = new();
    OptimizationPlan? plan;
    BitmapSource? screenshot;
    Grid[] pages = Array.Empty<Grid>();

    public MainWindow()
    {
        InitializeComponent();
        pages = new[] { Page0, Page1, Page2, Page3, Page4, Page5, Page6, Page7 };
        GameList.ItemsSource = games;
        LogList.ItemsSource = Log.Lines;
    }

    void Window_SourceInitialized(object? s, EventArgs e)
    {
        try { int v = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref v, sizeof(int)); } catch { }
    }

    async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Paths.EnsureAll();
        var st = AppSettings.Current;
        SetLanguage(st.Language);
        PmPath.Text = st.PresentMonPath; ManifestUrl.Text = st.ManifestUrl; AllowedHosts.Text = string.Join(",", st.AllowedHosts);
        Log.Info("ROB RUN started.");
        await Task.WhenAll(ScanHardware(), ScanGames());
        RefreshDashboard();
        RefreshBench();
    }

    // ---------- navigation / language ----------
    void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        ShowPage(int.Parse((string)((RadioButton)sender).Tag));
    }

    void ShowPage(int i)
    {
        for (int k = 0; k < pages.Length; k++) pages[k].Visibility = k == i ? Visibility.Visible : Visibility.Collapsed;
        pages[i].BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        var g = Game;
        string sel = g == null ? "No game selected — choose one on the Games page." : $"Selected game: {g.Name}";
        SelGameOpt.Text = sel; SelGameBench.Text = sel; SelGameFiles.Text = sel;
        if (i == 3) PrepareBench();
        if (i == 4) RefreshRequirements();
        if (i == 5) PkgGrid.ItemsSource = PotatoFileService.List();
        if (i == 6) BackupGrid.ItemsSource = BackupService.List();
    }


    void SelectNav(int i)
    {
        foreach (var rb in FindNav(this)) if ((string)rb.Tag == i.ToString()) { rb.IsChecked = true; return; }
    }

    static IEnumerable<RadioButton> FindNav(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is RadioButton rb && rb.GroupName == "nav") yield return rb;
            foreach (var x in FindNav(c)) yield return x;
        }
    }

    void Lang_Click(object sender, RoutedEventArgs e) => SetLanguage((string)((Button)sender).Tag);

    void SetLanguage(string lang)
    {
        Loc.I.Lang = lang;
        FlowDirection = Loc.I.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        AppSettings.Current.Language = lang; AppSettings.Current.Save();
    }

    static void Info(string m, MessageBoxImage img = MessageBoxImage.Information) => MessageBox.Show(m, "ROB RUN", MessageBoxButton.OK, img);
    GameInfo? Game => GameList.SelectedItem as GameInfo;

    // ---------- detection ----------
    async Task ScanHardware()
    {
        HwText.Text = "Detecting hardware (DirectX query can take a few seconds)…";
        hw = await HardwareService.DetectAsync();
        RefreshDashboard();
    }

    async Task ScanGames()
    {
        var found = await Task.Run(GameDetector.Detect);
        games.Clear();
        foreach (var g in found.OrderBy(g => g.Id.Contains('_') ? 1 : 0).ThenBy(g => g.Name)) games.Add(g);
        if (games.Count > 0) GameList.SelectedIndex = 0;
        RefreshDashboard();
    }

    void RefreshDashboard()
    {
        if (hw != null)
        {
            ScoreText.Text = hw.Score.ToString(); ScoreBar.Value = hw.Score; TierText.Text = Names.TierName(hw.Tier);
            HwText.Text = $"CPU: {hw.CpuName} ({hw.Cores}C/{hw.Threads}T, {hw.CpuMhz / 1000.0:0.0} GHz)\n" +
                          $"GPU: {hw.GpuName} — {hw.VramGb} GB VRAM, driver {hw.GpuDriver}\n" +
                          $"RAM: {hw.RamGb} GB @ {(hw.RamSpeedMhz > 0 ? hw.RamSpeedMhz + " MHz" : "speed unknown")}\n" +
                          $"Windows: {hw.WindowsVersion}\nDirectX: {hw.DirectX}\n" +
                          $"Display: {hw.Resolution} @ {hw.RefreshHz} Hz\nStorage: {hw.Storage}   Free (system drive): {hw.SystemFreeGb} GB";
            var lvl = HardwareService.Recommend(hw.Tier);
            RecoText.Text = $"Your GPU: {hw.GpuName}\nYour RAM: {hw.RamGb} GB\nRecommended profile: {Names.LevelName(lvl)}\nEvery change is explained and needs your approval.";
        }
        DashGames.Text = games.Count == 0 ? "No games detected yet. Add one manually on the Games page." : string.Join("\n", games.Take(12).Select(g => "• " + g.Name)) + (games.Count > 12 ? $"\n… and {games.Count - 12} more" : "");
    }

    void OptimizeNow_Click(object sender, RoutedEventArgs e)
    {
        if (hw != null)
        {
            var l = HardwareService.Recommend(hw.Tier);
            if (l == Level.NormalLow) RbBalanced.IsChecked = true;
            else if (l == Level.SuperPotato) RbExtreme.IsChecked = true;
            else if (l == Level.ExtremePotato) RbUltra.IsChecked = true;
            else { RbCustom.IsChecked = true; RbL1.IsChecked = true; }
        }
        SelectNav(2);
        if (Game == null) Info("Select a game on the Games page first.");
    }

    void GoBench_Click(object sender, RoutedEventArgs e) => SelectNav(3);

    // ---------- games ----------
    async void Rescan_Click(object sender, RoutedEventArgs e) => await ScanGames();

    void AddGame_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Select the game's install folder" };
        if (dlg.ShowDialog() != true) return;
        AppSettings.Current.ManualGames.Add(new ManualGame { Name = System.IO.Path.GetFileName(dlg.FolderName.TrimEnd('\\')), Path = dlg.FolderName });
        AppSettings.Current.Save();
        _ = ScanGames();
    }

    async void GameList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var g = Game; if (g == null) return;
        GameDetails.Text = "Analyzing…";
        var a = Adapters.For(g.Id);
        var cfg = a?.LocateConfig(g);
        var an = await Task.Run(() => GameAnalyzer.Analyze(g));
        if (Game != g) return;
        var t = $"{g.Name}\nSource: {g.Source}\nInstall folder: {g.InstallPath}\nEngine: {an.Engine}\nFiles scanned: {an.FilesScanned}\n\n";
        t += a == null ? "Optimization support: none (analysis only; ROB RUN will not guess at settings).\n"
                       : $"Optimization support: yes\nConfig format: {a.Format}\nSettings file: {cfg ?? "not found — launch the game once"}\nSafe to optimize: {(cfg ?? "—")}\nRunning now: {(a.IsRunning() ? "YES (close before optimizing)" : "no")}\n{a.Note}\n";
        t += "\nAsset formats found: " + (an.AssetFormats.Count == 0 ? "none recognized" : string.Join(", ", an.AssetFormats.Select(k => $"{k.Key} ({k.Value})"))) + "\n";
        t += "Other config-like files (read-only, never modified): " + (an.ConfigFiles.Count == 0 ? "none" : "\n  " + string.Join("\n  ", an.ConfigFiles.Take(10))) + "\n";
        GameDetails.Text = t;
        SelGameOpt.Text = SelGameBench.Text = SelGameFiles.Text = $"Selected game: {g.Name}";
        BenchProc.Text = DefaultProcess(g);
    }

    static string DefaultProcess(GameInfo g) => g.Id switch
    {
        "roblox" => "RobloxPlayerBeta", "fivem" => "FiveM_GTAProcess", "gta5" => "GTA5", "minecraft" => "javaw",
        "fortnite" => "FortniteClient-Win64-Shipping", "cs2" => "cs2", "valorant" => "VALORANT-Win64-Shipping", _ => ""
    };

    // ---------- optimize ----------
    Level CurrentLevel()
    {
        if (RbBalanced.IsChecked == true) return Names.ModeToLevel(Mode.BalancedFps, Level.Potato);
        if (RbExtreme.IsChecked == true) return Names.ModeToLevel(Mode.ExtremeLow, Level.Potato);
        if (RbUltra.IsChecked == true) return Names.ModeToLevel(Mode.UltraPotato, Level.Potato);
        var l = RbL0.IsChecked == true ? Level.NormalLow : RbL1.IsChecked == true ? Level.Potato : RbL2.IsChecked == true ? Level.SuperPotato : RbL3.IsChecked == true ? Level.ExtremePotato : Level.UltraExtremePotato;
        return Names.ModeToLevel(Mode.Custom, l);
    }

    void Mode_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        LevelPanel.Visibility = RbCustom.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    async void BuildPlan_Click(object sender, RoutedEventArgs e)
    {
        var g = Game; if (g == null) { Info("Select a game on the Games page first."); return; }
        var lvl = CurrentLevel();
        plan = await Task.Run(() => OptimizationEngine.BuildPlan(g, lvl));
        var disc = await Task.Run(() => Discovery.Discover(g, hw));
        PlanGrid.ItemsSource = plan.Changes;
        BtnApply.IsEnabled = plan.Changes.Any(c => c.Status == "Ready");
        OptReport.Text = plan.Message + "\n\n" + disc.Text;
        BuildPreview(lvl);
    }

    async void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (plan == null) return;
        int n = plan.Changes.Count(c => c.Approved && c.Status == "Ready");
        if (n == 0) { Info("No approved changes."); return; }
        if (MessageBox.Show($"Apply {n} change(s) to {plan.Game.Name}?\nA backup is created first and you can undo it anytime.", "ROB RUN", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var p = plan;
        var r = await Task.Run(() => OptimizationEngine.Apply(p));
        PlanGrid.Items.Refresh();
        OptReport.Text = (r.Success ? "SUCCESS: " : "NOT APPLIED: ") + r.Message;
        BtnApply.IsEnabled = !r.Success;
    }

    void Shot_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp" };
        if (d.ShowDialog() != true) return;
        var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(d.FileName); bi.DecodePixelWidth = 1280; bi.EndInit(); bi.Freeze();
        screenshot = bi;
        BuildPreview(CurrentLevel());
    }

    static readonly double[] PreviewScale = { 1.0, 0.85, 0.70, 0.55, 0.40 };

    void BuildPreview(Level selected)
    {
        PreviewPanel.Children.Clear();
        if (screenshot == null) return;
        foreach (Level l in Enum.GetValues(typeof(Level)))
        {
            double s = PreviewScale[(int)l];
            var tb = new TransformedBitmap(screenshot, new ScaleTransform(s, s)); tb.Freeze();
            var img = new Image { Source = tb, Width = 220, Height = 124, Stretch = Stretch.Fill, Margin = new Thickness(4) };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            var sp = new StackPanel { Margin = new Thickness(4) };
            sp.Children.Add(img);
            sp.Children.Add(new TextBlock { Text = $"{Names.LevelName(l)} (~{s * 100:0}% res){(l == selected ? "  ◀" : "")}", FontSize = 11, FontWeight = l == selected ? FontWeights.Bold : FontWeights.Normal });
            PreviewPanel.Children.Add(sp);
        }
    }

    // ---------- benchmark ----------
    BenchResult? lastBefore, lastAfter;

    void PrepareBench() { RefreshBench(); }

    void RefreshBench()
    {
        var all = BenchmarkService.LoadAll().OrderByDescending(b => b.Time).ToList();
        BenchGrid.ItemsSource = all;
        var g = Game?.Name;
        lastBefore = all.FirstOrDefault(b => b.Label == "before" && (g == null || b.Game == g));
        lastAfter = all.FirstOrDefault(b => b.Label == "after" && (g == null || b.Game == g));
        var latest = all.FirstOrDefault();
        FpsText.Text = latest == null ? "Not measured yet — run a benchmark" : latest.FpsMeasured ? $"{latest.AvgFps:0.0} FPS (measured, {latest.Label}, {latest.When})" : "FPS not measured (no PresentMon)";
        DrawChart();
    }

    void PmBrowse_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "PresentMon|PresentMon*.exe|Executables|*.exe" };
        if (d.ShowDialog() == true) { PmPath.Text = d.FileName; SaveSettings_Click(sender, e); }
    }

    CancellationTokenSource? benchCts;

    async void RunBench_Click(object sender, RoutedEventArgs e)
    {
        var g = Game; if (g == null) { Info("Select a game first."); return; }
        if (!int.TryParse(BenchSecs.Text, out var secs) || secs < 10 || secs > 300) { Info("Duration must be 10–300 seconds."); return; }
        if (string.IsNullOrWhiteSpace(BenchProc.Text)) { Info("Enter the game's process name (without .exe)."); return; }
        SaveSettings_Click(sender, e);
        var label = RbBefore.IsChecked == true ? "before" : "after";
        BenchStatus.Text = $"Benchmarking '{label}' for {secs}s… stay in the same scene in the game.";
        benchCts = new CancellationTokenSource();
        var prog = new Progress<int>(p => BenchProgress.Value = p);
        var r = await BenchmarkService.RunAsync(label, g.Name, BenchProc.Text.Trim().Replace(".exe", ""), secs, hw?.RamGb ?? 0, prog, benchCts.Token);
        BenchStatus.Text = r.Notes.Trim();
        BenchNotes.Text = r.Bottleneck;
        BenchProgress.Value = 0;
        RefreshBench();
    }

    void Chart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawChart();

    void DrawChart()
    {
        ChartCanvas.Children.Clear();
        double w = ChartCanvas.ActualWidth, h = ChartCanvas.ActualHeight;
        if (w < 100 || h < 80) return;
        var metrics = new List<(string Name, double? B, double? A)>
        {
            ("Avg FPS", lastBefore?.FpsMeasured == true ? lastBefore.AvgFps : null, lastAfter?.FpsMeasured == true ? lastAfter.AvgFps : null),
            ("1% low FPS", lastBefore?.FpsMeasured == true ? lastBefore.Low1Fps : null, lastAfter?.FpsMeasured == true ? lastAfter.Low1Fps : null),
            ("CPU %", lastBefore?.Cpu, lastAfter?.Cpu), ("GPU %", lastBefore?.Gpu, lastAfter?.Gpu), ("RAM %", lastBefore?.RamPct, lastAfter?.RamPct)
        };
        if (lastBefore == null && lastAfter == null)
        {
            var t = new TextBlock { Text = "Run a BEFORE benchmark, optimize, then run an AFTER benchmark to see the comparison.", Foreground = (Brush)FindResource("Muted") };
            Canvas.SetLeft(t, 10); Canvas.SetTop(t, 10); ChartCanvas.Children.Add(t); return;
        }
        double gw = w / metrics.Count, plotH = h - 36;
        for (int i = 0; i < metrics.Count; i++)
        {
            var m = metrics[i];
            double max = Math.Max(m.B ?? 0, m.A ?? 0); if (max <= 0) max = 1;
            void Bar(double? v, int slot, Brush br)
            {
                if (v == null) return;
                double bh = Math.Max(2, v.Value / max * (plotH - 18));
                var r = new System.Windows.Shapes.Rectangle { Width = gw * 0.3, Height = bh, Fill = br, RadiusX = 4, RadiusY = 4 };
                Canvas.SetLeft(r, i * gw + gw * (0.17 + slot * 0.34)); Canvas.SetTop(r, plotH - bh);
                ChartCanvas.Children.Add(r);
                var lb = new TextBlock { Text = v.Value.ToString("0.#"), FontSize = 11 };
                Canvas.SetLeft(lb, i * gw + gw * (0.17 + slot * 0.34)); Canvas.SetTop(lb, plotH - bh - 16);
                ChartCanvas.Children.Add(lb);
            }
            Bar(m.B, 0, (Brush)FindResource("Muted")); Bar(m.A, 1, (Brush)FindResource("Accent"));
            var name = new TextBlock { Text = m.Name, FontSize = 12 + 0 };
            Canvas.SetLeft(name, i * gw + gw * 0.2); Canvas.SetTop(name, plotH + 6);
            ChartCanvas.Children.Add(name);
        }
        var lg = new TextBlock { Text = "■ BEFORE (grey)   ■ AFTER (purple) — bars scaled per metric", FontSize = 11, Foreground = (Brush)FindResource("Muted") };
        Canvas.SetRight(lg, 6); Canvas.SetTop(lg, 0); ChartCanvas.Children.Add(lg);
    }

    // ---------- requirements ----------
    void RefreshRequirements()
    {
        var g = Game;
        if (g == null || hw == null) { ReqSummary.Text = "Select a game and wait for hardware detection."; ReqGrid.ItemsSource = null; return; }
        var db = RequirementsService.Load();
        var key = g.Id;
        var req = db.FirstOrDefault(r => r.GameId == key);
        if (req == null) { ReqSummary.Text = $"No requirements data for {g.Name}. Add it through a profile update or the Data\\requirements.json file."; ReqGrid.ItemsSource = null; ReqMissing.Text = ""; return; }
        var res = RequirementsService.Evaluate(req, hw);
        ReqGrid.ItemsSource = res.Rows;
        ReqSummary.Text = $"{g.Name}: compatibility {res.MinPct}% of minimum, {res.RecPct}% of recommended — {res.Category}\n" +
                          (res.Verified ? "" : "Requirement values are marked UNVERIFIED — check them against the publisher's page: ") + res.Source;
        ReqMissing.Text = res.Missing.Count == 0 ? "" : "Missing requirements:\n" + string.Join("\n", res.Missing);
    }

    // ---------- potato files ----------
    async void Generate_Click(object sender, RoutedEventArgs e)
    {
        var g = Game; if (g == null) { Info("Select a game first."); return; }
        var lvl = CurrentLevel();
        FileLog.Text = "Generating…";
        var (pkg, msg, log) = await Task.Run(() => PotatoFileService.Generate(g, lvl));
        FileLog.Text = msg + "\n\n" + string.Join("\n", log);
        PkgGrid.ItemsSource = PotatoFileService.List();
    }

    PotatoPackage? SelPkg => PkgGrid.SelectedItem as PotatoPackage;

    void Install_Click(object sender, RoutedEventArgs e)
    {
        if (SelPkg == null) { Info("Select a package."); return; }
        if (MessageBox.Show("Install this package? Your current settings file is backed up first.", "ROB RUN", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        FileLog.Text = PotatoFileService.Install(SelPkg);
        PkgGrid.ItemsSource = PotatoFileService.List();
    }
    void RemovePkg_Click(object sender, RoutedEventArgs e)
    {
        if (SelPkg == null) return;
        FileLog.Text = PotatoFileService.Remove(SelPkg);
        PkgGrid.ItemsSource = PotatoFileService.List();
    }
    void Works_Click(object sender, RoutedEventArgs e) { if (SelPkg != null) { PotatoFileService.SetTested(SelPkg, true); PkgGrid.ItemsSource = PotatoFileService.List(); } }
    void Failed_Click(object sender, RoutedEventArgs e) { if (SelPkg != null) { PotatoFileService.SetTested(SelPkg, false); PkgGrid.ItemsSource = PotatoFileService.List(); } }
    void OpenPotato_Click(object sender, RoutedEventArgs e) { try { System.Diagnostics.Process.Start("explorer.exe", Paths.PotatoFiles); } catch { } }

    // ---------- backups ----------
    void RestoreSel_Click(object sender, RoutedEventArgs e)
    {
        if (BackupGrid.SelectedItem is not BackupSession s) { Info("Select a backup."); return; }
        DoRestore(s);
    }

    void Undo_Click(object sender, RoutedEventArgs e)
    {
        var s = BackupService.Last();
        if (s == null) { Info("There is nothing to undo."); return; }
        DoRestore(s);
    }

    void DoRestore(BackupSession s)
    {
        if (s.Restored) { Info("This backup was already restored."); return; }
        var r = BackupService.Restore(s, false);
        if (!r.Success && r.Conflicts.Count > 0)
        {
            if (MessageBox.Show(string.Join("\n", r.Conflicts) + "\n\nRestore anyway and overwrite those later changes?", "Conflict", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            r = BackupService.Restore(s, true);
        }
        Info(r.Message, r.Success ? MessageBoxImage.Information : MessageBoxImage.Error);
        BackupGrid.ItemsSource = BackupService.List();
    }

    void DeleteBackup_Click(object sender, RoutedEventArgs e)
    {
        if (BackupGrid.SelectedItem is not BackupSession s) return;
        if (!s.Restored && MessageBox.Show("This backup has NOT been restored; deleting it removes your only copy of the original. Delete anyway?", "ROB RUN", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        BackupService.Delete(s);
        BackupGrid.ItemsSource = BackupService.List();
    }

    // ---------- tools ----------
    void BgApps_Click(object sender, RoutedEventArgs e) => ToolsOut.Text = SystemTweaks.BackgroundApps() + "\n" + SystemTweaks.SecurityNote;
    void Startup_Click(object sender, RoutedEventArgs e) => ToolsOut.Text = SystemTweaks.StartupApps();
    void Power_Click(object sender, RoutedEventArgs e) => ToolsOut.Text = SystemTweaks.PowerPlan();
    void GameMode_Click(object sender, RoutedEventArgs e) => ToolsOut.Text = SystemTweaks.EnableGameMode();

    void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        var st = AppSettings.Current;
        st.PresentMonPath = PmPath.Text.Trim(); st.ManifestUrl = ManifestUrl.Text.Trim();
        st.AllowedHosts = AllowedHosts.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        st.Save();
    }

    async void CheckProfiles_Click(object sender, RoutedEventArgs e) => await RunProfiles(false);
    async void ApplyProfiles_Click(object sender, RoutedEventArgs e) => await RunProfiles(true);

    async Task RunProfiles(bool apply)
    {
        SaveSettings_Click(this, new RoutedEventArgs());
        ProfileOut.Text = "Working…";
        try { ProfileOut.Text = await ProfileDb.CheckAsync(apply); }
        catch (Exception ex) { ProfileOut.Text = "Failed: " + ex.Message; Log.Error(ex.Message); }
    }
}
