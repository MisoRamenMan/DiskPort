using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace RetroFDFormat;

public partial class MainWindow : Window
{
    static readonly Brush LedOff = Freeze(new SolidColorBrush(Color.FromRgb(0x4A, 0x25, 0x22)));
    static readonly Brush LedOn = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x5A, 0x45)));
    static readonly Brush PowerOff = Freeze(new SolidColorBrush(Color.FromRgb(0x24, 0x40, 0x2A)));
    static readonly Brush PowerOn = Freeze(new SolidColorBrush(Color.FromRgb(0x5C, 0xFF, 0x78)));
    static readonly Brush CellEmpty = Freeze(new SolidColorBrush(Color.FromRgb(0x24, 0x33, 0x26)));
    static readonly Brush CellFormatted = Freeze(new SolidColorBrush(Color.FromRgb(0x3F, 0x8F, 0x4C)));
    static readonly Brush CellVerified = Freeze(new SolidColorBrush(Color.FromRgb(0x7C, 0xF0, 0x8E)));
    static readonly Brush CellBad = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x50, 0x50)));
    static readonly Brush StatusOk = Freeze(new SolidColorBrush(Color.FromRgb(0x7C, 0xF0, 0x8E)));
    static readonly Brush StatusErr = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x7A)));

    static readonly Color MsxColor = Color.FromRgb(0x6E, 0x9A, 0xDA);
    static readonly Color Pc98Color = Color.FromRgb(0x4A, 0x4B, 0x50);
    static readonly Color GenericColor = Color.FromRgb(0x3A, 0x3A, 0x3E);

    static Brush Freeze(Brush b) { b.Freeze(); return b; }

    readonly DispatcherTimer _ledTimer = new() { Interval = TimeSpan.FromMilliseconds(90) };
    readonly DispatcherTimer _rescanTimer = new() { Interval = TimeSpan.FromMilliseconds(1200) };
    bool _busy;
    bool _ledState;
    CancellationTokenSource? _ejectCts;

    public MainWindow()
    {
        InitializeComponent();
        BuildTrackBar(80);
        _ledTimer.Tick += (_, _) => SetLed(_ledState = !_ledState);
        _rescanTimer.Tick += (_, _) => { _rescanTimer.Stop(); if (!_busy) RefreshDrives(); };
        Loaded += (_, _) => RefreshDrives();
        Closing += OnClosing;
    }

    string? SelectedDrive => DriveCombo.SelectedItem as string;

    // ---- USB FDD の抜き差しを検知して一覧を更新 ----
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_DEVICECHANGE = 0x0219;
        if (msg == WM_DEVICECHANGE) { _rescanTimer.Stop(); _rescanTimer.Start(); }
        return IntPtr.Zero;
    }

    void RefreshDrives()
    {
        var current = SelectedDrive;
        var drives = FloppyDevice.ListFloppyDrives();
        DriveCombo.ItemsSource = drives;
        if (drives.Count == 0)
        {
            UpdateReady(null);
            return;
        }
        DriveCombo.SelectedItem = current != null && drives.Contains(current) ? current : drives[0];
    }

    void DriveCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_busy) UpdateReady(SelectedDrive);
    }

    void UpdateReady(string? drive)
    {
        SetPower(drive != null, drive);
        if (drive == null)
        {
            MsxButton.IsEnabled = Pc98Button.IsEnabled = ReadButton.IsEnabled = false;
            DriveCombo.IsEnabled = false;
            SetStatus("USB FDD が見つかりません。つなぐと自動で認識します", false);
            FooterText.Text = "";
            return;
        }
        // USB FDD (sfloppy) は「入っているディスク」に応じて使える形式が変わるので、
        // ここではボタンを有効にするだけで、判定は実行するときに行う。
        DriveCombo.IsEnabled = true;
        MsxButton.IsEnabled = Pc98Button.IsEnabled = ReadButton.IsEnabled = true;
        FooterText.Text = "ディスクを押すとフォーマット ／ イメージをドライブにドラッグすると書き込み";
        SetStatus("フォーマットする機種のディスクを選ぶか、イメージをドラッグしてください", false);
    }

    // ---- フォーマット ----
    void MsxButton_Click(object sender, RoutedEventArgs e) => _ = StartFormat(FormatSpec.Msx2DD, MsxColor, "2DD");
    void Pc98Button_Click(object sender, RoutedEventArgs e) => _ = StartFormat(FormatSpec.Pc98_2HD, Pc98Color, "2HD");

    async Task StartFormat(FormatSpec spec, Color color, string media)
    {
        if (SelectedDrive is not string drive) return;
        if (!CheckMedia(drive, spec.Geometry, spec.Name)) return;

        var r = MessageBox.Show(this,
            $"ドライブ {drive} のディスクを「{spec.Name}」でフォーマットします。\n\n" +
            $"・{media} のディスクを入れてください\n・ディスクの内容はすべて消えます\n\nよろしいですか?",
            "フォーマットの確認", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (r != MessageBoxResult.OK) return;

        await RunJob(spec.Geometry.Cylinders, color,
            startText: $"{spec.Name} でフォーマット中...",
            secondPhaseText: "書き込んだ内容を確認中...",
            doneText: $"完了: {spec.Name} でフォーマットしました",
            work: (p, w) => FloppyDevice.Format(drive, spec, p, w));
    }

    // ---- イメージ書き込み ----
    void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (_busy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        DropHint.Visibility = Visibility.Visible;
        if (files.Length != 1)
        {
            DropHintTitle.Text = "ファイルは1つだけドロップしてください";
            DropHintSub.Text = "";
        }
        else if (!DiskImage.IsSupportedFile(files[0]))
        {
            DropHintTitle.Text = "対応していないファイルです";
            DropHintSub.Text = "DSK / IMG / HDM / XDF / FDI / D88 など";
        }
        else if (SelectedDrive == null)
        {
            DropHintTitle.Text = "USB FDD がつながっていません";
            DropHintSub.Text = "";
        }
        else
        {
            DropHintTitle.Text = "ここにドロップして書き込み";
            DropHintSub.Text = System.IO.Path.GetFileName(files[0]);
            e.Effects = DragDropEffects.Copy;
        }
    }

    void Window_DragLeave(object sender, DragEventArgs e) => DropHint.Visibility = Visibility.Collapsed;

    void Window_Drop(object sender, DragEventArgs e)
    {
        DropHint.Visibility = Visibility.Collapsed;
        if (_busy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        if (files.Length == 1 && DiskImage.IsSupportedFile(files[0]))
            _ = StartWriteImage(files[0]);
    }

    void DrivePanel_Click(object sender, MouseButtonEventArgs e)
    {
        if (_busy || SelectedDrive == null) return;
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "書き込むディスクイメージを選ぶ",
            Filter = "ディスクイメージ|" + string.Join(";", DiskImage.Extensions.Select(x => "*" + x)) + "|すべてのファイル|*.*",
        };
        if (dlg.ShowDialog(this) == true) _ = StartWriteImage(dlg.FileName);
    }

    async Task StartWriteImage(string path)
    {
        if (SelectedDrive is not string drive) return;

        DiskImage image;
        try { image = DiskImage.Load(path); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            SetStatus("このファイルは書き込めません", true);
            MessageBox.Show(this, ex.Message, "ディスクイメージ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!CheckMedia(drive, image.Geometry, image.Description)) return;

        var media = image.Geometry.MediaType == MediaTypes.F3_720_512 ? "2DD" : "2HD";
        var r = MessageBox.Show(this,
            $"{image.FileName}\n形式: {image.Description}\n\n" +
            $"このイメージをドライブ {drive} のディスクに書き込みます。\n\n" +
            $"・{media} のディスクを入れてください\n・ディスクの内容はすべて消えます\n\nよろしいですか?",
            "書き込みの確認", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (r != MessageBoxResult.OK) return;

        var color = image.Platform switch { Platform.Msx => MsxColor, Platform.Pc98 => Pc98Color, _ => GenericColor };
        await RunJob(image.Geometry.Cylinders, color,
            startText: $"{image.Description} 用にフォーマット中...",
            secondPhaseText: $"{image.FileName} を書き込み中...",
            doneText: $"完了: {image.FileName} を書き込みました",
            work: (p, w) => FloppyDevice.WriteImage(drive, image, p, w));
    }

    // ---- 吸い出し ----
    void ReadButton_Click(object sender, RoutedEventArgs e) => _ = StartReadDisk();

    async Task StartReadDisk()
    {
        if (SelectedDrive is not string drive) return;

        Geometry g;
        try { g = FloppyDevice.DetectGeometry(drive); }
        catch (Exception ex) when (ErrorCode(ex) == 5 && !IsAdmin())
        {
            SetStatus("管理者権限が必要です", true);
            AskRestartAsAdmin();
            return;
        }
        catch (Exception ex) when (ex is FloppyFormatException or Win32Exception)
        {
            SetStatus("読めません: " + FloppyDevice.ErrorMessage(ErrorCode(ex)), true);
            return;
        }

        // 形式に合わせた拡張子と表示名
        var (ext, label, color) = g.MediaType switch
        {
            MediaTypes.F3_720_512 => (".dsk", "2DD 720KB (MSX など)", MsxColor),
            MediaTypes.F3_1Pt23_1024 => (".hdm", "PC-98 2HD 1.23MB", Pc98Color),
            MediaTypes.F3_640_512 => (".img", "2DD 640KB (PC-98 など)", Pc98Color),
            MediaTypes.F3_1Pt44_512 => (".img", "2HD 1.44MB", GenericColor),
            _ => (".img", $"{g.Cylinders}トラック×{g.Heads}面×{g.SectorsPerTrack}セクタ×{g.BytesPerSector}B", GenericColor),
        };

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = $"吸い出したイメージの保存先 ({label})",
            FileName = $"disk_{DateTime.Now:yyyyMMdd_HHmm}{ext}",
            DefaultExt = ext,
            Filter = ext switch
            {
                ".dsk" => "MSX ディスクイメージ (*.dsk)|*.dsk|ベタイメージ (*.img)|*.img",
                ".hdm" => "PC-98 ディスクイメージ (*.hdm)|*.hdm|ベタイメージ (*.img)|*.img",
                _ => "ベタイメージ (*.img)|*.img",
            },
        };
        if (dlg.ShowDialog(this) != true) return;
        var savePath = dlg.FileName;

        await RunJob(g.Cylinders, color,
            startText: $"{label} のディスクを読み込み中...",
            secondPhaseText: "",
            work: (p, w) =>
            {
                // 取り出し待ちに入る前に保存しておく
                bool saved = false;
                var wait = new EjectWait(o =>
                {
                    File.WriteAllBytes(savePath, ((ReadResult)o!).Data);
                    saved = true;
                    w.OnDone(o);
                }, w.Token);
                var r = FloppyDevice.ReadDisk(drive, g, p, wait);
                if (!saved) File.WriteAllBytes(savePath, r.Data);
                return r;
            },
            finish: r =>
            {
                var name = System.IO.Path.GetFileName(savePath);
                var side = r.SingleSided ? "(片面 1DD 360KB)" : "";
                if (r.BadSectors == 0) return ($"完了: {name} に保存しました{side}", false);
                return ($"注意: {r.BadSectors} セクタが読めず 0 で埋めました(赤いマス)。{name} に保存しました", true);
            });
    }

    // ---- 共通 ----

    /// <summary>今入っているディスクでその形式が使えるか確認。使えなければ案内を出す。</summary>
    bool CheckMedia(string drive, Geometry g, string name)
    {
        var types = FloppyDevice.GetMediaTypes(drive);
        if (types.Contains(g.MediaType)) return true;

        var avail = string.Join(" / ", types.Select(MediaTypes.Describe).Where(s => s != ""));
        var hint = g.MediaType switch
        {
            MediaTypes.F3_1Pt23_1024 => "・2HD のディスクが入っているか確認してください\n・PC-98 用(1.23MB)は 3モード対応のドライブとドライバが必要です",
            MediaTypes.F3_720_512 => "・2DD のディスクが入っているか確認してください\n  (2HD ディスクを使う場合は穴をテープでふさぎます)",
            _ => "・2HD のディスクが入っているか確認してください",
        };
        SetStatus($"今のディスクでは {name} を使えません", true);
        MessageBox.Show(this,
            $"今ドライブ {drive} に入っているディスクでは「{name}」を使えません。\n\n{hint}\n\n" +
            $"(今のディスクで選べる形式: {(avail == "" ? "なし" : avail)})",
            "ディスクを確認してください", MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    Task RunJob(int cylinders, Color diskColor, string startText, string secondPhaseText, string doneText,
        Func<IProgress<FormatProgress>, EjectWait, List<(int Cyl, int Head)>> work) =>
        RunJob(cylinders, diskColor, startText, secondPhaseText, work, bad =>
        {
            if (bad.Count == 0) return (doneText, false);
            return (bad.Any(b => b.Cyl == 0)
                ? "失敗: 先頭トラックに書き込めません。このディスクは使えません"
                : $"注意: {bad.Count} トラックで書き込みに失敗しました(赤いマス)。別のディスクをおすすめします", true);
        });

    async Task RunJob<T>(int cylinders, Color diskColor, string startText, string secondPhaseText,
        Func<IProgress<FormatProgress>, EjectWait, T> work, Func<T, (string Text, bool Error)> finish)
    {
        SetBusy(true, diskColor);
        BuildTrackBar(cylinders);
        SetStatus(startText, false);

        var progress = new Progress<FormatProgress>(p =>
        {
            var cell = (Rectangle)TrackBar.Items[p.Cylinder];
            TrackText.Text = p.Cylinder.ToString("00");
            if (p.Phase == FormatPhase.Format)
            {
                cell.Fill = CellFormatted;
                if (p.Cylinder == cylinders - 1 && secondPhaseText != "") SetStatus(secondPhaseText, false);
            }
            else
            {
                cell.Fill = p.Bad ? CellBad : CellVerified;
            }
        });

        // 処理が終わったら、ディスクが抜かれるまでロックしたまま待つ
        _ejectCts = new CancellationTokenSource();
        bool announced = false;
        var wait = new EjectWait(o => Dispatcher.Invoke(() =>
        {
            var (t, err) = finish((T)o!);
            SetStatus(t, err);
            if (!err) System.Media.SystemSounds.Asterisk.Play();
            announced = true;
            _ledTimer.Stop();
            SetLed(false);
            EjectPanel.Visibility = Visibility.Visible;
        }), _ejectCts.Token);

        try
        {
            var result = await Task.Run(() => work(progress, wait));
            var (text, error) = finish(result);
            SetStatus(text, error);
            if (!error && !announced) System.Media.SystemSounds.Asterisk.Play();
        }
        catch (Exception ex) when (ErrorCode(ex) == 5 && !IsAdmin())
        {
            SetStatus("管理者権限が必要です", true);
            AskRestartAsAdmin();
        }
        catch (FloppyFormatException ex)
        {
            var where = ex.Code is 19 or 21 ? "" : $"(トラック {ex.Cylinder:00} 面 {ex.Head})";
            SetStatus($"失敗: {ex.Message}{where}", true);
        }
        catch (Win32Exception ex)
        {
            SetStatus("失敗: " + FloppyDevice.ErrorMessage(ex.NativeErrorCode), true);
        }
        catch (Exception ex)
        {
            SetStatus("失敗: " + ex.Message, true);
        }
        finally
        {
            EjectPanel.Visibility = Visibility.Collapsed;
            _ejectCts = null;
            SetBusy(false, diskColor);
        }
    }

    void UnlockButton_Click(object sender, RoutedEventArgs e) => _ejectCts?.Cancel();

    static int ErrorCode(Exception ex) => ex switch
    {
        Win32Exception w => w.NativeErrorCode,
        FloppyFormatException f => f.Code,
        _ => 0
    };

    static bool IsAdmin() =>
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    void AskRestartAsAdmin()
    {
        var r = MessageBox.Show(this,
            "ディスクに直接書き込むには管理者権限が必要です。\n管理者として起動し直しますか?",
            "管理者権限", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (r != MessageBoxResult.Yes) return;
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Application.Current.Shutdown();
        }
        catch (Win32Exception) { /* UAC でキャンセルされた */ }
    }

    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_busy) return;
        if (EjectPanel.Visibility == Visibility.Visible)
        {
            // 取り出し待ちなら、ロックを外して閉じる
            _ejectCts?.Cancel();
            return;
        }
        MessageBox.Show(this, "処理中は閉じられません。終わるまでお待ちください。", "DiskPort",
            MessageBoxButton.OK, MessageBoxImage.Information);
        e.Cancel = true;
    }

    // ---- 表示まわり ----
    void SetBusy(bool busy, Color diskColor)
    {
        _busy = busy;
        MsxButton.IsEnabled = Pc98Button.IsEnabled = ReadButton.IsEnabled = DriveCombo.IsEnabled = !busy;
        DrivePanel.Cursor = busy ? Cursors.Arrow : Cursors.Hand;
        if (busy)
        {
            DiskEdge.Background = new SolidColorBrush(diskColor);
            DiskEdge.Visibility = Visibility.Visible;
            _ledTimer.Start();
        }
        else
        {
            _ledTimer.Stop();
            SetLed(false);
            DiskEdge.Visibility = Visibility.Collapsed;
        }
    }

    void SetStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.Foreground = error ? StatusErr : StatusOk;
    }

    void BuildTrackBar(int tracks)
    {
        TrackBar.Items.Clear();
        for (int i = 0; i < tracks; i++)
            TrackBar.Items.Add(new Rectangle { Height = 10, Margin = new Thickness(0.5, 0, 0.5, 0), Fill = CellEmpty, RadiusX = 1, RadiusY = 1 });
        TrackText.Text = "--";
    }

    void SetLed(bool on)
    {
        Led.Background = on ? LedOn : LedOff;
        LedGlow.BlurRadius = on ? 12 : 0;
        LedGlow.Opacity = on ? 0.9 : 0;
    }

    /// <summary>USB FDD がつながっていれば電源ランプを点ける。</summary>
    void SetPower(bool on, string? drive)
    {
        PowerLed.Background = on ? PowerOn : PowerOff;
        PowerGlow.BlurRadius = on ? 10 : 0;
        PowerGlow.Opacity = on ? 0.8 : 0;
    }
}
