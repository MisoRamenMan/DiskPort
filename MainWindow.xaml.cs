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
using static RetroFDFormat.Loc;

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
        LangCombo.ItemsSource = Languages;
        ApplyLanguage();
        BuildTrackBar(80);
        _ledTimer.Tick += (_, _) => SetLed(_ledState = !_ledState);
        _rescanTimer.Tick += (_, _) => { _rescanTimer.Stop(); if (!_busy) RefreshDrives(); };
        Loaded += (_, _) => RefreshDrives();
        Closing += OnClosing;
    }

    // ---- 表示言語 ----
    void LangCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (LangCombo.SelectedItem is not LanguageItem item || item.Language == Current) return;
        Current = item.Language;
        Save();
        ApplyLanguage();
        BuildTrackBar(80);
        UpdateReady(SelectedDrive);
    }

    /// <summary>画面に固定で出ている文言を、今の言語に入れ替える。</summary>
    void ApplyLanguage()
    {
        LangCombo.SelectedItem = Languages.First(x => x.Language == Current);
        FontFamily = new FontFamily(T("Yu Gothic UI", "Segoe UI, Yu Gothic UI", "Segoe UI, Yu Gothic UI", "Segoe UI, Yu Gothic UI", "Malgun Gothic, Segoe UI, Yu Gothic UI"));
        DriveLabel.Text = T("ドライブ", "Drive", "Unidad", "Drive", "드라이브");
        DrivePanel.ToolTip = T("クリックするとディスクイメージを選んで書き込めます", "Click to choose a disk image to write", "Haz clic para elegir la imagen de disco que quieres escribir", "Clique para escolher a imagem de disco que deseja gravar", "클릭하여 기록할 디스크 이미지를 선택하세요");
        MsxButton.ToolTip = T("MSX 2DD 720KB (80トラック・両面・9セクタ)", "MSX 2DD 720KB (80 tracks, 2 sides, 9 sectors)", "MSX 2DD 720KB (80 pistas, 2 caras, 9 sectores)", "MSX 2DD 720KB (80 trilhas, 2 faces, 9 setores)", "MSX 2DD 720KB (80트랙, 양면, 9섹터)");
        Pc98Button.ToolTip = T("PC-98 2HD 1.23MB (77トラック・両面・8セクタ×1024B)", "PC-98 2HD 1.23MB (77 tracks, 2 sides, 8 sectors x 1024B)", "PC-98 2HD 1.23MB (77 pistas, 2 caras, 8 sectores x 1024B)", "PC-98 2HD 1.23MB (77 trilhas, 2 faces, 8 setores x 1024B)", "PC-98 2HD 1.23MB (77트랙, 양면, 8섹터 x 1024B)");
        ReadButton.Content = T("FD の中身をファイルに吸い出す(バックアップ)", "Save this disk to an image file (backup)", "Guardar este disquete como imagen (copia de seguridad)", "Salvar este disquete como imagem (backup)", "이 디스크를 이미지 파일로 저장(백업)");
        ReadButton.ToolTip = T("入っているディスクの中身を DSK / HDM などのファイルに保存します", "Saves the inserted disk as a DSK / HDM / IMG file", "Guarda el disquete insertado como archivo DSK / HDM / IMG", "Salva o disquete inserido como arquivo DSK / HDM / IMG", "삽입된 디스크를 DSK / HDM / IMG 파일로 저장합니다");
        EjectText.Text = T("⏏ ディスクを取り出してください(取り出すまで Windows に触らせません)", "⏏ Please eject the disk (locked from Windows until then)", "⏏ Extrae el disquete (hasta entonces, bloqueado para Windows)", "⏏ Retire o disquete (bloqueado para o Windows até lá)", "⏏ 디스크를 꺼내 주세요(꺼낼 때까지 Windows 접근 차단)");
        UnlockButton.Content = T("取り出さずに終わる", "Finish without ejecting", "Terminar sin extraer", "Concluir sem retirar", "꺼내지 않고 마치기");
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
            SetStatus(T("USB FDD が見つかりません。つなぐと自動で認識します", "No USB floppy drive found. Connect one and it will be detected", "No se encontró ninguna disquetera USB. Conecta una y se detectará", "Nenhum drive de disquete USB encontrado. Conecte um e ele será detectado", "USB 플로피 드라이브를 찾을 수 없습니다. 연결하면 자동으로 인식합니다"), false);
            FooterText.Text = "";
            return;
        }
        // USB FDD (sfloppy) は「入っているディスク」に応じて使える形式が変わるので、
        // ここではボタンを有効にするだけで、判定は実行するときに行う。
        DriveCombo.IsEnabled = true;
        MsxButton.IsEnabled = Pc98Button.IsEnabled = ReadButton.IsEnabled = true;
        FooterText.Text = T("ディスクを押すとフォーマット ／ イメージをドライブにドラッグすると書き込み", "Click a disk to format it  /  Drag an image file onto the drive to write it", "Haz clic en un disquete para formatear  /  Arrastra una imagen a la unidad para escribirla", "Clique em um disquete para formatar  /  Arraste uma imagem até o drive para gravar", "디스크를 클릭하면 포맷  /  이미지를 드라이브로 끌어 놓으면 기록");
        SetStatus(T("フォーマットする機種のディスクを選ぶか、イメージをドラッグしてください", "Choose a disk to format, or drag in an image file", "Elige un disquete para formatear o arrastra una imagen", "Escolha um disquete para formatar ou arraste uma imagem", "포맷할 디스크를 선택하거나 이미지를 끌어 놓으세요"), false);
    }

    // ---- フォーマット ----
    void MsxButton_Click(object sender, RoutedEventArgs e) => _ = StartFormat(FormatSpec.Msx2DD, MsxColor, "2DD");
    void Pc98Button_Click(object sender, RoutedEventArgs e) => _ = StartFormat(FormatSpec.Pc98_2HD, Pc98Color, "2HD");

    async Task StartFormat(FormatSpec spec, Color color, string media)
    {
        if (SelectedDrive is not string drive) return;
        if (!CheckMedia(drive, spec.Geometry, spec.Name)) return;

        var r = MessageBox.Show(this,
            T($"ドライブ {drive} のディスクを「{spec.Name}」でフォーマットします。\n\n", $"The disk in drive {drive} will be formatted as {spec.Name}.\n\n", $"El disquete de la unidad {drive} se formateará como {spec.Name}.\n\n", $"O disquete no drive {drive} será formatado como {spec.Name}.\n\n", $"드라이브 {drive}의 디스크를 다음 형식으로 포맷합니다: {spec.Name}\n\n") +
            T($"・{media} のディスクを入れてください\n・ディスクの内容はすべて消えます\n\nよろしいですか?", $"- Insert a {media} disk\n- Everything on the disk will be erased\n\nContinue?", $"- Inserta un disquete {media}\n- Se borrará todo su contenido\n\n¿Continuar?", $"- Insira um disquete {media}\n- Todo o conteúdo do disquete será apagado\n\nContinuar?", $"- {media} 디스크를 넣어 주세요\n- 디스크의 내용이 모두 지워집니다\n\n계속하시겠습니까?"),
            T("フォーマットの確認", "Confirm format", "Confirmar formateo", "Confirmar formatação", "포맷 확인"), MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (r != MessageBoxResult.OK) return;

        await RunJob(spec.Geometry.Cylinders, color,
            startText: T($"{spec.Name} でフォーマット中...", $"Formatting as {spec.Name}...", $"Formateando como {spec.Name}...", $"Formatando como {spec.Name}...", $"포맷 중: {spec.Name}..."),
            secondPhaseText: T("書き込んだ内容を確認中...", "Verifying...", "Verificando...", "Verificando...", "확인 중..."),
            doneText: T($"完了: {spec.Name} でフォーマットしました", $"Done: formatted as {spec.Name}", $"Listo: formateado como {spec.Name}", $"Concluído: formatado como {spec.Name}", $"완료: {spec.Name} 포맷"),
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
            DropHintTitle.Text = T("ファイルは1つだけドロップしてください", "Please drop only one file", "Suelta solo un archivo", "Solte apenas um arquivo", "파일은 하나만 놓아 주세요");
            DropHintSub.Text = "";
        }
        else if (!DiskImage.IsSupportedFile(files[0]))
        {
            DropHintTitle.Text = T("対応していないファイルです", "This file type is not supported", "Tipo de archivo no compatible", "Tipo de arquivo não compatível", "지원하지 않는 파일입니다");
            DropHintSub.Text = T("DSK / IMG / HDM / XDF / FDI / D88 など", "DSK / IMG / HDM / XDF / FDI / D88 etc.", "DSK / IMG / HDM / XDF / FDI / D88, etc.", "DSK / IMG / HDM / XDF / FDI / D88 etc.", "DSK / IMG / HDM / XDF / FDI / D88 등");
        }
        else if (SelectedDrive == null)
        {
            DropHintTitle.Text = T("USB FDD がつながっていません", "No USB floppy drive connected", "No hay ninguna disquetera USB", "Nenhum drive de disquete USB conectado", "USB 플로피 드라이브가 연결되지 않았습니다");
            DropHintSub.Text = "";
        }
        else
        {
            DropHintTitle.Text = T("ここにドロップして書き込み", "Drop here to write to disk", "Suelta aquí para escribir", "Solte aqui para gravar", "여기에 놓으면 기록합니다");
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
            Title = T("書き込むディスクイメージを選ぶ", "Choose a disk image to write", "Elige la imagen de disco que quieres escribir", "Escolha a imagem de disco que deseja gravar", "기록할 디스크 이미지 선택"),
            Filter = T("ディスクイメージ|", "Disk images|", "Imágenes de disco|", "Imagens de disco|", "디스크 이미지|") + string.Join(";", DiskImage.Extensions.Select(x => "*" + x)) + T("|すべてのファイル|*.*", "|All files|*.*", "|Todos los archivos|*.*", "|Todos os arquivos|*.*", "|모든 파일|*.*"),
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
            SetStatus(T("このファイルは書き込めません", "This file cannot be written", "Este archivo no se puede escribir", "Este arquivo não pode ser gravado", "이 파일은 기록할 수 없습니다"), true);
            MessageBox.Show(this, ex.Message, T("ディスクイメージ", "Disk image", "Imagen de disco", "Imagem de disco", "디스크 이미지"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!CheckMedia(drive, image.Geometry, image.Description)) return;

        var media = image.Geometry.MediaType == MediaTypes.F3_720_512 ? "2DD" : "2HD";
        var r = MessageBox.Show(this,
            T($"{image.FileName}\n形式: {image.Description}\n\n", $"{image.FileName}\nFormat: {image.Description}\n\n", $"{image.FileName}\nFormato: {image.Description}\n\n", $"{image.FileName}\nFormato: {image.Description}\n\n", $"{image.FileName}\n형식: {image.Description}\n\n") +
            T($"このイメージをドライブ {drive} のディスクに書き込みます。\n\n", $"This image will be written to the disk in drive {drive}.\n\n", $"Esta imagen se escribirá en el disquete de la unidad {drive}.\n\n", $"Esta imagem será gravada no disquete do drive {drive}.\n\n", $"이 이미지를 드라이브 {drive}의 디스크에 기록합니다.\n\n") +
            T($"・{media} のディスクを入れてください\n・ディスクの内容はすべて消えます\n\nよろしいですか?", $"- Insert a {media} disk\n- Everything on the disk will be erased\n\nContinue?", $"- Inserta un disquete {media}\n- Se borrará todo su contenido\n\n¿Continuar?", $"- Insira um disquete {media}\n- Todo o conteúdo do disquete será apagado\n\nContinuar?", $"- {media} 디스크를 넣어 주세요\n- 디스크의 내용이 모두 지워집니다\n\n계속하시겠습니까?"),
            T("書き込みの確認", "Confirm write", "Confirmar escritura", "Confirmar gravação", "기록 확인"), MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (r != MessageBoxResult.OK) return;

        var color = image.Platform switch { Platform.Msx => MsxColor, Platform.Pc98 => Pc98Color, _ => GenericColor };
        await RunJob(image.Geometry.Cylinders, color,
            startText: T($"{image.Description} 用にフォーマット中...", $"Formatting for {image.Description}...", $"Formateando para {image.Description}...", $"Formatando para {image.Description}...", $"포맷 중: {image.Description}..."),
            secondPhaseText: T($"{image.FileName} を書き込み中...", $"Writing {image.FileName}...", $"Escribiendo {image.FileName}...", $"Gravando {image.FileName}...", $"기록 중: {image.FileName}..."),
            doneText: T($"完了: {image.FileName} を書き込みました", $"Done: {image.FileName} was written to the disk", $"Listo: {image.FileName} se escribió en el disquete", $"Concluído: {image.FileName} foi gravado no disquete", $"기록 완료: {image.FileName}"),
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
            SetStatus(T("管理者権限が必要です", "Administrator rights are required", "Se necesitan permisos de administrador", "São necessárias permissões de administrador", "관리자 권한이 필요합니다"), true);
            AskRestartAsAdmin();
            return;
        }
        catch (Exception ex) when (ex is FloppyFormatException or Win32Exception)
        {
            SetStatus(T("読めません: ", "Cannot read: ", "No se puede leer: ", "Não foi possível ler: ", "읽을 수 없음: ") + FloppyDevice.ErrorMessage(ErrorCode(ex)), true);
            return;
        }

        // 形式に合わせた拡張子と表示名
        var (ext, label, color) = g.MediaType switch
        {
            MediaTypes.F3_720_512 => (".dsk", T("2DD 720KB (MSX など)", "2DD 720KB (MSX etc.)", "2DD 720KB (MSX, etc.)", "2DD 720KB (MSX etc.)", "2DD 720KB (MSX 등)"), MsxColor),
            MediaTypes.F3_1Pt23_1024 => (".hdm", "PC-98 2HD 1.23MB", Pc98Color),
            MediaTypes.F3_640_512 => (".img", T("2DD 640KB (PC-98 など)", "2DD 640KB (PC-98 etc.)", "2DD 640KB (PC-98, etc.)", "2DD 640KB (PC-98 etc.)", "2DD 640KB (PC-98 등)"), Pc98Color),
            MediaTypes.F3_1Pt44_512 => (".img", "2HD 1.44MB", GenericColor),
            _ => (".img", T($"{g.Cylinders}トラック×{g.Heads}面×{g.SectorsPerTrack}セクタ×{g.BytesPerSector}B", $"{g.Cylinders} tracks x {g.Heads} sides x {g.SectorsPerTrack} sectors x {g.BytesPerSector}B", $"{g.Cylinders} pistas x {g.Heads} caras x {g.SectorsPerTrack} sectores x {g.BytesPerSector}B", $"{g.Cylinders} trilhas x {g.Heads} faces x {g.SectorsPerTrack} setores x {g.BytesPerSector}B", $"{g.Cylinders}트랙 x {g.Heads}면 x {g.SectorsPerTrack}섹터 x {g.BytesPerSector}B"), GenericColor),
        };

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = T($"吸い出したイメージの保存先 ({label})", $"Save disk image as ({label})", $"Guardar la imagen de disco como ({label})", $"Salvar a imagem de disco como ({label})", $"디스크 이미지를 저장할 위치 ({label})"),
            FileName = $"disk_{DateTime.Now:yyyyMMdd_HHmm}{ext}",
            DefaultExt = ext,
            Filter = ext switch
            {
                ".dsk" => T("MSX ディスクイメージ (*.dsk)|*.dsk|ベタイメージ (*.img)|*.img", "MSX disk image (*.dsk)|*.dsk|Raw image (*.img)|*.img", "Imagen de disco MSX (*.dsk)|*.dsk|Imagen sin formato (*.img)|*.img", "Imagem de disco MSX (*.dsk)|*.dsk|Imagem bruta (*.img)|*.img", "MSX 디스크 이미지 (*.dsk)|*.dsk|원시 이미지 (*.img)|*.img"),
                ".hdm" => T("PC-98 ディスクイメージ (*.hdm)|*.hdm|ベタイメージ (*.img)|*.img", "PC-98 disk image (*.hdm)|*.hdm|Raw image (*.img)|*.img", "Imagen de disco PC-98 (*.hdm)|*.hdm|Imagen sin formato (*.img)|*.img", "Imagem de disco PC-98 (*.hdm)|*.hdm|Imagem bruta (*.img)|*.img", "PC-98 디스크 이미지 (*.hdm)|*.hdm|원시 이미지 (*.img)|*.img"),
                _ => T("ベタイメージ (*.img)|*.img", "Raw image (*.img)|*.img", "Imagen sin formato (*.img)|*.img", "Imagem bruta (*.img)|*.img", "원시 이미지 (*.img)|*.img"),
            },
        };
        if (dlg.ShowDialog(this) != true) return;
        var savePath = dlg.FileName;

        await RunJob(g.Cylinders, color,
            startText: T($"{label} のディスクを読み込み中...", $"Reading {label} disk...", $"Leyendo disquete {label}...", $"Lendo disquete {label}...", $"디스크 읽는 중: {label}..."),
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
                var side = r.SingleSided ? T("(片面 1DD 360KB)", " (single-sided 1DD 360KB)", " (una cara, 1DD 360KB)", " (face simples, 1DD 360KB)", " (단면 1DD 360KB)") : "";
                if (r.BadSectors == 0) return (T($"完了: {name} に保存しました{side}", $"Done: saved as {name}{side}", $"Listo: guardado como {name}{side}", $"Concluído: salvo como {name}{side}", $"저장 완료: {name}{side}"), false);
                return (T($"注意: {r.BadSectors} セクタが読めず 0 で埋めました(赤いマス)。{name} に保存しました", $"Warning: {name} saved, but {r.BadSectors} unreadable sector(s) were zero-filled (red)", $"Atención: {name} guardado, pero {r.BadSectors} sector(es) ilegible(s) se rellenaron con ceros (en rojo)", $"Atenção: {name} foi salvo, mas {r.BadSectors} setor(es) ilegível(is) foram preenchidos com zeros (em vermelho)", $"주의: {name} 저장됨. 읽을 수 없는 섹터 {r.BadSectors}개는 0으로 채웠습니다(빨간색)"), true);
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
            MediaTypes.F3_1Pt23_1024 => T("・2HD のディスクが入っているか確認してください\n・PC-98 用(1.23MB)は 3モード対応のドライブとドライバが必要です", "- Check that a 2HD disk is inserted\n- PC-98 1.23MB needs a drive and driver with 3-mode support", "- Comprueba que haya un disquete 2HD insertado\n- El formato PC-98 1.23MB necesita una unidad y un controlador compatibles con 3 modos", "- Verifique se há um disquete 2HD inserido\n- O formato PC-98 1.23MB exige um drive e um driver compatíveis com 3 modos", "- 2HD 디스크가 들어 있는지 확인하세요\n- PC-98용 1.23MB는 3모드를 지원하는 드라이브와 드라이버가 필요합니다"),
            MediaTypes.F3_720_512 => T("・2DD のディスクが入っているか確認してください\n  (2HD ディスクを使う場合は穴をテープでふさぎます)", "- Check that a 2DD disk is inserted\n  (if you use a 2HD disk, cover its HD hole with tape)", "- Comprueba que haya un disquete 2DD insertado\n  (si usas uno 2HD, tapa el orificio HD con cinta adhesiva)", "- Verifique se há um disquete 2DD inserido\n  (se usar um 2HD, cubra o furo HD com fita adesiva)", "- 2DD 디스크가 들어 있는지 확인하세요\n  (2HD 디스크를 쓰려면 HD 구멍을 테이프로 막으세요)"),
            _ => T("・2HD のディスクが入っているか確認してください", "- Check that a 2HD disk is inserted", "- Comprueba que haya un disquete 2HD insertado", "- Verifique se há um disquete 2HD inserido", "- 2HD 디스크가 들어 있는지 확인하세요"),
        };
        SetStatus(T($"今のディスクでは {name} を使えません", $"{name} cannot be used with this disk", $"{name} no se puede usar con este disquete", $"{name} não pode ser usado com este disquete", $"이 디스크에는 사용할 수 없는 형식입니다: {name}"), true);
        MessageBox.Show(this,
            T($"今ドライブ {drive} に入っているディスクでは「{name}」を使えません。\n\n{hint}\n\n", $"{name} cannot be used with the disk in drive {drive}.\n\n{hint}\n\n", $"{name} no se puede usar con el disquete de la unidad {drive}.\n\n{hint}\n\n", $"{name} não pode ser usado com o disquete no drive {drive}.\n\n{hint}\n\n", $"드라이브 {drive}의 디스크에는 사용할 수 없는 형식입니다: {name}\n\n{hint}\n\n") +
            T($"(今のディスクで選べる形式: {(avail == "" ? "なし" : avail)})", $"(Formats available with this disk: {(avail == "" ? "none" : avail)})", $"(Formatos disponibles con este disquete: {(avail == "" ? "ninguno" : avail)})", $"(Formatos disponíveis com este disquete: {(avail == "" ? "nenhum" : avail)})", $"(이 디스크에서 선택할 수 있는 형식: {(avail == "" ? "없음" : avail)})"),
            T("ディスクを確認してください", "Check the disk", "Comprueba el disquete", "Verifique o disquete", "디스크를 확인하세요"), MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    Task RunJob(int cylinders, Color diskColor, string startText, string secondPhaseText, string doneText,
        Func<IProgress<FormatProgress>, EjectWait, List<(int Cyl, int Head)>> work) =>
        RunJob(cylinders, diskColor, startText, secondPhaseText, work, bad =>
        {
            if (bad.Count == 0) return (doneText, false);
            return (bad.Any(b => b.Cyl == 0)
                ? T("失敗: 先頭トラックに書き込めません。このディスクは使えません", "Failed: the first track is bad. This disk cannot be used", "Error: la primera pista está dañada. Este disquete no se puede usar", "Falha: a primeira trilha está danificada. Este disquete não pode ser usado", "실패: 첫 트랙에 기록할 수 없습니다. 이 디스크는 사용할 수 없습니다")
                : T($"注意: {bad.Count} トラックで書き込みに失敗しました(赤いマス)。別のディスクをおすすめします", $"Warning: {bad.Count} track(s) failed (red). Try another disk", $"Atención: fallaron {bad.Count} pista(s) (en rojo). Prueba con otro disquete", $"Atenção: {bad.Count} trilha(s) com falha (em vermelho). Tente outro disquete", $"주의: 트랙 {bad.Count}개에서 실패했습니다(빨간색). 다른 디스크를 사용해 보세요"), true);
        });

    async Task RunJob<TResult>(int cylinders, Color diskColor, string startText, string secondPhaseText,
        Func<IProgress<FormatProgress>, EjectWait, TResult> work, Func<TResult, (string Text, bool Error)> finish)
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
            var (t, err) = finish((TResult)o!);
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
            SetStatus(T("管理者権限が必要です", "Administrator rights are required", "Se necesitan permisos de administrador", "São necessárias permissões de administrador", "관리자 권한이 필요합니다"), true);
            AskRestartAsAdmin();
        }
        catch (FloppyFormatException ex)
        {
            var where = ex.Code is 19 or 21 ? "" : T($"(トラック {ex.Cylinder:00} 面 {ex.Head})", $" (track {ex.Cylinder:00}, side {ex.Head})", $" (pista {ex.Cylinder:00}, cara {ex.Head})", $" (trilha {ex.Cylinder:00}, face {ex.Head})", $" (트랙 {ex.Cylinder:00}, 면 {ex.Head})");
            SetStatus(T("失敗: ", "Failed: ", "Error: ", "Falha: ", "실패: ") + ex.Message + where, true);
        }
        catch (Win32Exception ex)
        {
            SetStatus(T("失敗: ", "Failed: ", "Error: ", "Falha: ", "실패: ") + FloppyDevice.ErrorMessage(ex.NativeErrorCode), true);
        }
        catch (Exception ex)
        {
            SetStatus(T("失敗: ", "Failed: ", "Error: ", "Falha: ", "실패: ") + ex.Message, true);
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
            T("ディスクに直接書き込むには管理者権限が必要です。\n管理者として起動し直しますか?", "Administrator rights are required to access the disk directly.\nRestart as administrator?", "Se necesitan permisos de administrador para acceder directamente al disquete.\n¿Reiniciar como administrador?", "São necessárias permissões de administrador para acessar o disquete diretamente.\nReiniciar como administrador?", "디스크에 직접 접근하려면 관리자 권한이 필요합니다.\n관리자 권한으로 다시 시작하시겠습니까?"),
            T("管理者権限", "Administrator rights", "Permisos de administrador", "Permissões de administrador", "관리자 권한"), MessageBoxButton.YesNo, MessageBoxImage.Question);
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
        MessageBox.Show(this, T("処理中は閉じられません。終わるまでお待ちください。", "DiskPort is still working. Please wait until it finishes.", "DiskPort todavía está trabajando. Espera a que termine.", "O DiskPort ainda está trabalhando. Aguarde até terminar.", "DiskPort가 아직 작업 중입니다. 끝날 때까지 기다려 주세요."), "DiskPort",
            MessageBoxButton.OK, MessageBoxImage.Information);
        e.Cancel = true;
    }

    // ---- 表示まわり ----
    void SetBusy(bool busy, Color diskColor)
    {
        _busy = busy;
        MsxButton.IsEnabled = Pc98Button.IsEnabled = ReadButton.IsEnabled = DriveCombo.IsEnabled = LangCombo.IsEnabled = !busy;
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
