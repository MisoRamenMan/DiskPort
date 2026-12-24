using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using static RetroFDFormat.Loc;

namespace RetroFDFormat;

/// <summary>Win32 の MEDIA_TYPE 値(winioctl.h)のうち使うもの。</summary>
public static class MediaTypes
{
    public const int F3_1Pt44_512 = 2;
    public const int F3_720_512 = 5;
    public const int RemovableMedia = 11;
    public const int FixedMedia = 12;
    public const int F3_640_512 = 14;
    public const int F3_1Pt2_512 = 17;
    public const int F3_1Pt23_1024 = 18;

    public static string Describe(int t) => t switch
    {
        F3_1Pt44_512 => "1.44MB",
        F3_720_512 => "720KB",
        F3_640_512 => "640KB",
        F3_1Pt2_512 => "1.2MB",
        F3_1Pt23_1024 => "1.23MB",
        _ => ""
    };
}

public enum FormatPhase { Format, Verify, Write, Read }

/// <summary>処理後にディスクが抜かれるまでロックを続けるための指定。OnDone は作業スレッドで呼ばれる。</summary>
public sealed record EjectWait(Action<object?> OnDone, CancellationToken Token);

public sealed record ReadResult(byte[] Data, Geometry Geometry, bool SingleSided, int BadSectors, List<(int Cyl, int Head)> BadTracks);

/// <summary>物理形式(メディア種別とトラック構成)。</summary>
public readonly record struct Geometry(int MediaType, int Cylinders, int Heads, int SectorsPerTrack, int BytesPerSector)
{
    public int TrackBytes => SectorsPerTrack * BytesPerSector;
    public long TotalBytes => (long)Cylinders * Heads * TrackBytes;
}

public readonly record struct FormatProgress(FormatPhase Phase, int Cylinder, bool Bad);

/// <summary>USB FDD を Win32 の IOCTL で直接操作する。</summary>
public static class FloppyDevice
{
    const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
    const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;

    const uint IOCTL_DISK_GET_MEDIA_TYPES = 0x00070C00;
    const uint IOCTL_DISK_FORMAT_TRACKS = 0x0007C018;
    const uint FSCTL_LOCK_VOLUME = 0x00090018;
    const uint FSCTL_UNLOCK_VOLUME = 0x0009001C;
    const uint FSCTL_DISMOUNT_VOLUME = 0x00090020;
    const uint FSCTL_ALLOW_EXTENDED_DASD_IO = 0x00090083;
    const uint IOCTL_DISK_GET_DRIVE_GEOMETRY = 0x00070000;
    const uint IOCTL_STORAGE_CHECK_VERIFY2 = 0x002D0800;

    const int DiskGeometrySize = 24; // LARGE_INTEGER + MEDIA_TYPE + 3*DWORD

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr inBuf, uint inSize,
        IntPtr outBuf, uint outSize, out uint returned, IntPtr overlapped);

    static SafeFileHandle Open(string drive, uint access)
    {
        var h = CreateFileW($@"\\.\{drive}", access, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        return h;
    }

    static bool Ioctl(SafeFileHandle h, uint code) =>
        DeviceIoControl(h, code, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);

    /// <summary>ドライブ(ドライバ)が対応しているメディア種別。フロッピーでなければ空。</summary>
    public static int[] GetMediaTypes(string drive)
    {
        try
        {
            using var h = Open(drive, 0);
            int max = 32;
            IntPtr buf = Marshal.AllocHGlobal(DiskGeometrySize * max);
            try
            {
                if (!DeviceIoControl(h, IOCTL_DISK_GET_MEDIA_TYPES, IntPtr.Zero, 0, buf, (uint)(DiskGeometrySize * max), out uint ret, IntPtr.Zero))
                    return [];
                var list = new List<int>();
                for (int i = 0; i < ret / DiskGeometrySize; i++)
                    list.Add(Marshal.ReadInt32(buf, i * DiskGeometrySize + 8));
                return list.Where(t => t != MediaTypes.RemovableMedia && t != MediaTypes.FixedMedia && t != 0).Distinct().ToArray();
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch (Win32Exception) { return []; }
    }

    /// <summary>フロッピードライブのドライブレター一覧("A:" など)。</summary>
    public static List<string> ListFloppyDrives()
    {
        var result = new List<string>();
        foreach (var d in DriveInfo.GetDrives())
        {
            if (d.DriveType != DriveType.Removable) continue;
            var letter = d.Name.Substring(0, 2);
            if (GetMediaTypes(letter).Length > 0) result.Add(letter);
        }
        return result;
    }

    /// <summary>入っているディスクの物理形式を調べる(ドライバがメディアを判定する)。</summary>
    public static Geometry DetectGeometry(string drive)
    {
        using var h = Open(drive, GENERIC_READ);
        IntPtr buf = Marshal.AllocHGlobal(DiskGeometrySize);
        try
        {
            if (!DeviceIoControl(h, IOCTL_DISK_GET_DRIVE_GEOMETRY, IntPtr.Zero, 0, buf, DiskGeometrySize, out _, IntPtr.Zero))
                throw new FloppyFormatException(Marshal.GetLastWin32Error(), 0, 0);
            var g = new Geometry(
                MediaType: Marshal.ReadInt32(buf, 8),
                Cylinders: (int)Marshal.ReadInt64(buf, 0),
                Heads: Marshal.ReadInt32(buf, 12),
                SectorsPerTrack: Marshal.ReadInt32(buf, 16),
                BytesPerSector: Marshal.ReadInt32(buf, 20));
            if (g.Cylinders <= 0 || g.Heads <= 0 || g.SectorsPerTrack <= 0 || g.BytesPerSector <= 0 || g.Cylinders > 90)
                throw new FloppyFormatException(1785, 0, 0);
            return g;
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    /// <summary>
    /// ディスクを全トラック読み出してベタイメージにする。
    /// 読めないトラックはセクタ単位で読み直し、それでも読めないセクタは 0 で埋める。
    /// MSX の 1DD(片面)ディスクは表面だけを読む。
    /// </summary>
    public static unsafe ReadResult ReadDisk(string drive, Geometry g, IProgress<FormatProgress> progress, EjectWait? hold = null)
    {
        return WithLockedDrive(drive, GENERIC_READ, hold, h =>
        {
            // ファイルシステムの容量を超える位置も読めるようにする
            Ioctl(h, FSCTL_ALLOW_EXTENDED_DASD_IO);

            int tb = g.TrackBytes, bps = g.BytesPerSector;
            byte* mem = (byte*)NativeMemory.AlignedAlloc((nuint)tb, 4096);
            try
            {
                var track = new Span<byte>(mem, tb);

                // 先頭トラックのブートセクタで片面ディスク(MSX 1DD)か判定
                bool singleSided = false;
                if (g.MediaType == MediaTypes.F3_720_512 && TryReadTrack(h, track, 0))
                {
                    int heads = track[0x1A] | track[0x1B] << 8;
                    int total = track[0x13] | track[0x14] << 8;
                    singleSided = (track[0x15] == 0xF8 && heads == 1) || total == 720;
                }

                int useHeads = singleSided ? 1 : g.Heads;
                var data = new byte[(long)g.Cylinders * useHeads * tb];
                var badTracks = new List<(int, int)>();
                int badSectors = 0;

                for (int c = 0; c < g.Cylinders; c++)
                {
                    bool cylBad = false;
                    for (int hd = 0; hd < useHeads; hd++)
                    {
                        long src = (long)(c * g.Heads + hd) * tb;     // ディスク上の位置
                        long dst = (long)(c * useHeads + hd) * tb;    // イメージ上の位置
                        bool ok = false;
                        for (int retry = 0; retry < 3 && !ok; retry++)
                            ok = TryReadTrack(h, track, src);
                        if (ok)
                        {
                            track.CopyTo(data.AsSpan((int)dst, tb));
                            continue;
                        }

                        // セクタ単位で読み直す
                        int lost = 0;
                        var sector = track.Slice(0, bps);
                        for (int s = 0; s < g.SectorsPerTrack; s++)
                        {
                            bool sok = false;
                            for (int retry = 0; retry < 3 && !sok; retry++)
                                sok = TryReadTrack(h, sector, src + (long)s * bps);
                            if (sok) sector.CopyTo(data.AsSpan((int)dst + s * bps, bps));
                            else lost++;
                        }
                        if (lost > 0)
                        {
                            badSectors += lost;
                            badTracks.Add((c, hd));
                            cylBad = true;
                        }
                    }
                    progress.Report(new FormatProgress(FormatPhase.Read, c, cylBad));
                }
                return new ReadResult(data, g, singleSided, badSectors, badTracks);
            }
            finally { NativeMemory.AlignedFree(mem); }
        });
    }

    /// <summary>
    /// ドライブを開いてロック・アンマウントして処理する。
    /// hold があれば、処理後もロックしたままディスクが抜かれるまで待つ
    /// (その間 Windows はディスクをマウントできないので、System Volume Information などを書かれない)。
    /// </summary>
    static T WithLockedDrive<T>(string drive, uint access, EjectWait? hold, Func<SafeFileHandle, T> body)
    {
        using var h = Open(drive, access);
        bool locked = Ioctl(h, FSCTL_LOCK_VOLUME);
        Ioctl(h, FSCTL_DISMOUNT_VOLUME);
        try
        {
            var result = body(h);
            if (hold != null && locked)
            {
                hold.OnDone(result);
                WaitForRemoval(h, hold.Token);
            }
            return result;
        }
        finally
        {
            Ioctl(h, FSCTL_DISMOUNT_VOLUME);
            if (locked) Ioctl(h, FSCTL_UNLOCK_VOLUME);
        }
    }

    /// <summary>ディスクが抜かれる(またはキャンセルされる)まで待つ。</summary>
    static void WaitForRemoval(SafeFileHandle h, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            // メディアが無い/入れ替わった場合は失敗する(ERROR_NOT_READY / ERROR_MEDIA_CHANGED)
            if (!DeviceIoControl(h, IOCTL_STORAGE_CHECK_VERIFY2, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero))
                return;
            token.WaitHandle.WaitOne(700);
        }
    }

    /// <summary>全トラックを1本ずつ物理フォーマット。</summary>
    static void FormatTracks(SafeFileHandle h, Geometry g, IProgress<FormatProgress> progress)
    {
        IntPtr fp = Marshal.AllocHGlobal(20);
        try
        {
            for (int c = 0; c < g.Cylinders; c++)
            {
                for (int hd = 0; hd < g.Heads; hd++)
                {
                    Marshal.WriteInt32(fp, 0, g.MediaType);
                    Marshal.WriteInt32(fp, 4, c);
                    Marshal.WriteInt32(fp, 8, c);
                    Marshal.WriteInt32(fp, 12, hd);
                    Marshal.WriteInt32(fp, 16, hd);
                    if (!DeviceIoControl(h, IOCTL_DISK_FORMAT_TRACKS, fp, 20, IntPtr.Zero, 0, out _, IntPtr.Zero))
                        throw new FloppyFormatException(Marshal.GetLastWin32Error(), c, hd);
                }
                progress.Report(new FormatProgress(FormatPhase.Format, c, false));
            }
        }
        finally { Marshal.FreeHGlobal(fp); }
    }

    static void WriteAt(SafeFileHandle h, ReadOnlySpan<byte> data, long offset, int cyl, int head)
    {
        try { RandomAccess.Write(h, data, offset); }
        catch (IOException ex) { throw new FloppyFormatException(ex.HResult & 0xFFFF, cyl, head); }
    }

    static bool TryReadTrack(SafeFileHandle h, Span<byte> buf, long offset)
    {
        try { return RandomAccess.Read(h, buf, offset) == buf.Length; }
        catch (IOException) { return false; }
    }

    /// <summary>物理フォーマット → システム領域書き込み → 全トラック読み出し検証。</summary>
    /// <returns>読めなかったトラック(シリンダ, ヘッド)の一覧</returns>
    public static unsafe List<(int Cyl, int Head)> Format(string drive, FormatSpec spec, IProgress<FormatProgress> progress, EjectWait? hold = null)
    {
        var g = spec.Geometry;
        return WithLockedDrive(drive, GENERIC_READ | GENERIC_WRITE, hold, h =>
        {
            FormatTracks(h, g, progress);

            int trackBytes = g.TrackBytes;
            byte* mem = (byte*)NativeMemory.AlignedAlloc((nuint)Math.Max(trackBytes, spec.SystemAreaBytes), 4096);
            try
            {
                var sys = spec.BuildSystemArea();
                var sysSpan = new Span<byte>(mem, sys.Length);
                sys.CopyTo(sysSpan);
                WriteAt(h, sysSpan, 0, 0, 0);

                var bad = new List<(int, int)>();
                var trackSpan = new Span<byte>(mem, trackBytes);
                for (int c = 0; c < g.Cylinders; c++)
                {
                    bool cylBad = false;
                    for (int hd = 0; hd < g.Heads; hd++)
                    {
                        if (!TryReadTrack(h, trackSpan, (long)(c * g.Heads + hd) * trackBytes))
                        {
                            bad.Add((c, hd));
                            cylBad = true;
                        }
                    }
                    progress.Report(new FormatProgress(FormatPhase.Verify, c, cylBad));
                }
                return bad;
            }
            finally { NativeMemory.AlignedFree(mem); }
        });
    }

    /// <summary>物理フォーマット → イメージをトラックごとに書き込み → 読み戻して比較。</summary>
    /// <returns>書き込めなかった/内容が一致しなかったトラックの一覧</returns>
    public static unsafe List<(int Cyl, int Head)> WriteImage(string drive, DiskImage image, IProgress<FormatProgress> progress, EjectWait? hold = null)
    {
        var g = image.Geometry;
        return WithLockedDrive(drive, GENERIC_READ | GENERIC_WRITE, hold, h =>
        {
            FormatTracks(h, g, progress);

            int tb = g.TrackBytes;
            byte* mem = (byte*)NativeMemory.AlignedAlloc((nuint)(tb * 2), 4096);
            try
            {
                var wbuf = new Span<byte>(mem, tb);
                var rbuf = new Span<byte>(mem + tb, tb);
                var bad = new List<(int, int)>();
                for (int c = 0; c < g.Cylinders; c++)
                {
                    bool cylBad = false;
                    for (int hd = 0; hd < g.Heads; hd++)
                    {
                        long offset = (long)(c * g.Heads + hd) * tb;
                        image.Data.AsSpan((int)offset, tb).CopyTo(wbuf);
                        WriteAt(h, wbuf, offset, c, hd);
                        if (!TryReadTrack(h, rbuf, offset) || !rbuf.SequenceEqual(wbuf))
                        {
                            bad.Add((c, hd));
                            cylBad = true;
                        }
                    }
                    progress.Report(new FormatProgress(FormatPhase.Write, c, cylBad));
                }
                return bad;
            }
            finally { NativeMemory.AlignedFree(mem); }
        });
    }

    /// <summary>Win32 エラーコードをわかりやすい日本語に。</summary>
    public static string ErrorMessage(int code) => code switch
    {
        5 => T("アクセスが拒否されました(管理者権限が必要です)", "Access denied (administrator rights are required)", "Acceso denegado (se necesitan permisos de administrador)", "Acesso negado (são necessárias permissões de administrador)", "액세스가 거부되었습니다(관리자 권한이 필요합니다)"),
        19 => T("ディスクが書き込み禁止になっています。ツメを確認してください", "The disk is write-protected. Check its tab", "El disquete está protegido contra escritura. Revisa la pestaña", "O disquete está protegido contra gravação. Verifique a trava", "디스크가 쓰기 금지 상태입니다. 쓰기 금지 탭을 확인하세요"),
        21 => T("ディスクが入っていません", "No disk in the drive", "No hay ningún disquete en la unidad", "Não há disquete no drive", "드라이브에 디스크가 없습니다"),
        23 or 27 or 30 or 31 => T("ディスクに書き込めませんでした。ディスクの種類(2DD/2HD)や傷を確認してください", "Could not write to the disk. Check its type (2DD/2HD) and condition", "No se pudo escribir en el disquete. Comprueba el tipo (2DD/2HD) y su estado", "Não foi possível gravar no disquete. Verifique o tipo (2DD/2HD) e o estado dele", "디스크에 기록하지 못했습니다. 디스크 종류(2DD/2HD)와 상태를 확인하세요"),
        32 or 33 => T("ほかのプログラムがドライブを使っています", "Another program is using the drive", "Otro programa está usando la unidad", "Outro programa está usando o drive", "다른 프로그램이 드라이브를 사용 중입니다"),
        50 or 87 or 1 => T("このドライブ(ドライバ)はこのフォーマットに対応していません", "This drive (or its driver) does not support this format", "Esta unidad (o su controlador) no admite este formato", "Este drive (ou o driver dele) não é compatível com este formato", "이 드라이브(또는 드라이버)는 이 포맷을 지원하지 않습니다"),
        1117 => T("ドライブとの通信でエラーが起きました", "Communication error with the drive", "Error de comunicación con la unidad", "Erro de comunicação com o drive", "드라이브와 통신하는 중 오류가 발생했습니다"),
        1785 => T("フォーマットされていないか、読めない形式のディスクです", "The disk is unformatted or in an unreadable format", "El disquete no está formateado o tiene un formato ilegible", "O disquete não está formatado ou tem um formato ilegível", "포맷되지 않았거나 읽을 수 없는 형식의 디스크입니다"),
        _ => new Win32Exception(code).Message
    };
}

public class FloppyFormatException(int code, int cyl, int head) : Exception(FloppyDevice.ErrorMessage(code))
{
    public int Code { get; } = code;
    public int Cylinder { get; } = cyl;
    public int Head { get; } = head;
}
