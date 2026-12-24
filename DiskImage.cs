using System.IO;
using static RetroFDFormat.Loc;

namespace RetroFDFormat;

public enum Platform { Msx, Pc98, Generic }

/// <summary>
/// FDD に書き込むディスクイメージ。Data は物理配置
/// (シリンダ→ヘッド→セクタ の順に並んだベタ形式)に展開済み。
/// </summary>
public sealed class DiskImage
{
    public required string FileName { get; init; }
    public required string Description { get; init; }
    public required Platform Platform { get; init; }
    public required Geometry Geometry { get; init; }
    public required byte[] Data { get; init; }

    public static readonly Geometry G720 = new(MediaTypes.F3_720_512, 80, 2, 9, 512);
    public static readonly Geometry G1232 = new(MediaTypes.F3_1Pt23_1024, 77, 2, 8, 1024);
    public static readonly Geometry G1440 = new(MediaTypes.F3_1Pt44_512, 80, 2, 18, 512);

    public static readonly string[] Extensions =
        [".dsk", ".img", ".ima", ".hdm", ".xdf", ".tfd", ".dup", ".hdb", ".fdi", ".d88", ".d77", ".88d", ".98d"];

    public static bool IsSupportedFile(string path) =>
        Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static DiskImage Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var name = Path.GetFileName(path);
        return ext switch
        {
            ".fdi" => LoadFdi(name, bytes),
            ".d88" or ".d77" or ".88d" or ".98d" => LoadD88(name, bytes, ext),
            _ => LoadRaw(name, bytes, ext),
        };
    }

    // ---- ベタイメージ: サイズで判定 ----
    static DiskImage LoadRaw(string name, byte[] b, string ext)
    {
        string tag = ext.TrimStart('.').ToUpperInvariant();
        bool msxExt = ext is ".dsk";
        switch (b.Length)
        {
            case 737280:
                return new() { FileName = name, Platform = msxExt ? Platform.Msx : Platform.Generic,
                    Description = msxExt ? $"MSX 2DD 720KB ({tag})" : $"2DD 720KB ({tag})",
                    Geometry = G720, Data = b };
            case 368640:
                // MSX 1DD (片面 80トラック): 表面だけに置き、裏面は空にする
                var phys = new byte[G720.TotalBytes];
                int tb = G720.TrackBytes;
                for (int c = 0; c < 80; c++)
                    Array.Copy(b, c * tb, phys, (c * 2) * tb, tb);
                return new() { FileName = name, Platform = Platform.Msx,
                    Description = T($"MSX 1DD 360KB 片面 ({tag})", $"MSX 1DD 360KB single-sided ({tag})", $"MSX 1DD 360KB de una cara ({tag})", $"MSX 1DD 360KB de face simples ({tag})", $"MSX 1DD 360KB 단면 ({tag})"), Geometry = G720, Data = phys };
            case 1261568:
                return new() { FileName = name, Platform = Platform.Pc98,
                    Description = $"PC-98 2HD 1.23MB ({tag})", Geometry = G1232, Data = b };
            case 1474560:
                return new() { FileName = name, Platform = Platform.Generic,
                    Description = $"2HD 1.44MB ({tag})", Geometry = G1440, Data = b };
            default:
                throw new InvalidDataException(
                    T($"このサイズ({b.Length:N0} バイト)のイメージには対応していません。\n", $"Images of this size ({b.Length:N0} bytes) are not supported.\n", $"No se admiten imágenes de este tamaño ({b.Length:N0} bytes).\n", $"Imagens deste tamanho ({b.Length:N0} bytes) não são compatíveis.\n", $"이 크기({b.Length:N0}바이트)의 이미지는 지원하지 않습니다.\n") +
                    T("対応: 720KB / 360KB(MSX) / 1.23MB(PC-98) / 1.44MB", "Supported: 720KB / 360KB (MSX) / 1.23MB (PC-98) / 1.44MB", "Compatibles: 720KB / 360KB (MSX) / 1.23MB (PC-98) / 1.44MB", "Compatíveis: 720KB / 360KB (MSX) / 1.23MB (PC-98) / 1.44MB", "지원: 720KB / 360KB (MSX) / 1.23MB (PC-98) / 1.44MB"));
        }
    }

    // ---- FDI (Anex86): 32バイトのヘッダ情報 + ベタデータ ----
    static DiskImage LoadFdi(string name, byte[] b)
    {
        if (b.Length < 32) throw new InvalidDataException(T("FDI ファイルが短すぎます", "The FDI file is too short", "El archivo FDI es demasiado corto", "O arquivo FDI é curto demais", "FDI 파일이 너무 짧습니다"));
        int headerSize = BitConverter.ToInt32(b, 0x08);
        int dataSize = BitConverter.ToInt32(b, 0x0C);
        int bps = BitConverter.ToInt32(b, 0x10);
        int spt = BitConverter.ToInt32(b, 0x14);
        int heads = BitConverter.ToInt32(b, 0x18);
        int cyls = BitConverter.ToInt32(b, 0x1C);

        var g = MatchGeometry(bps, spt, heads, cyls)
            ?? throw new InvalidDataException(T($"この FDI の形式({cyls}トラック×{heads}面×{spt}セクタ×{bps}B)には対応していません", $"This FDI layout is not supported ({cyls} tracks x {heads} sides x {spt} sectors x {bps}B)", $"Este formato FDI no es compatible ({cyls} pistas x {heads} caras x {spt} sectores x {bps}B)", $"Este formato FDI não é compatível ({cyls} trilhas x {heads} faces x {spt} setores x {bps}B)", $"이 FDI 형식은 지원하지 않습니다 ({cyls}트랙 x {heads}면 x {spt}섹터 x {bps}B)"));
        long srcBytes = (long)cyls * heads * spt * bps;
        if (headerSize < 32 || headerSize + srcBytes > b.Length)
            throw new InvalidDataException(T("FDI ファイルのサイズがヘッダの内容と合いません", "The FDI file size does not match its header", "El tamaño del archivo FDI no coincide con su cabecera", "O tamanho do arquivo FDI não corresponde ao cabeçalho", "FDI 파일의 크기가 헤더 정보와 맞지 않습니다"));
        _ = dataSize;

        var data = new byte[g.TotalBytes];
        Array.Copy(b, headerSize, data, 0, srcBytes);
        return new() { FileName = name, Platform = g == G1232 ? Platform.Pc98 : Platform.Generic,
            Description = $"{Describe(g)} (FDI)", Geometry = g, Data = data };
    }

    // ---- D88: トラックごとにセクタヘッダ付きで格納 ----
    static DiskImage LoadD88(string name, byte[] b, string ext)
    {
        if (b.Length < 0x2B0) throw new InvalidDataException(T("D88 ファイルが短すぎます", "The D88 file is too short", "El archivo D88 es demasiado corto", "O arquivo D88 é curto demais", "D88 파일이 너무 짧습니다"));
        int diskSize = BitConverter.ToInt32(b, 0x1C);
        if (diskSize > b.Length || diskSize < 0x2B0) diskSize = b.Length;

        // トラックオフセット表(最大164本)。最初のトラックの位置が表の終わり。
        var offsets = new List<int>();
        int tableEnd = 0x2B0;
        for (int i = 0; i < 164; i++)
        {
            int p = 0x20 + i * 4;
            if (p >= tableEnd) break;
            int off = BitConverter.ToInt32(b, p);
            if (off != 0 && off < tableEnd) tableEnd = off;
            offsets.Add(off);
        }

        // 1本目のトラックからセクタ数・セクタ長を読んで形式を決める
        int first = offsets.FirstOrDefault(o => o != 0);
        if (first == 0) throw new InvalidDataException(T("D88 ファイルにデータがありません", "The D88 file contains no data", "El archivo D88 no contiene datos", "O arquivo D88 não contém dados", "D88 파일에 데이터가 없습니다"));
        int spt0 = BitConverter.ToUInt16(b, first + 4);
        int bps0 = 128 << b[first + 3];
        int usedTracks = offsets.FindLastIndex(o => o != 0) + 1;
        var g = MatchGeometry(bps0, spt0, 2, (usedTracks + 1) / 2)
            ?? throw new InvalidDataException(
                T($"この D88 の形式(1トラック {spt0}セクタ×{bps0}B)には対応していません。\n対応: 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB", $"This D88 layout is not supported ({spt0} sectors x {bps0}B per track).\nSupported: 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB", $"Este formato D88 no es compatible ({spt0} sectores x {bps0}B por pista).\nCompatibles: 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB", $"Este formato D88 não é compatível ({spt0} setores x {bps0}B por trilha).\nCompatíveis: 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB", $"이 D88 형식은 지원하지 않습니다 (트랙당 {spt0}섹터 x {bps0}B).\n지원: 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB"));

        var data = new byte[g.TotalBytes];
        for (int t = 0; t < offsets.Count; t++)
        {
            int pos = offsets[t];
            if (pos == 0) continue;
            int cyl = t / 2, head = t % 2;
            if (cyl >= g.Cylinders) throw new InvalidDataException(T($"トラック {cyl} 以降のデータがあり、書き込めません", $"The image has data at track {cyl} or beyond and cannot be written", $"La imagen tiene datos a partir de la pista {cyl} y no se puede escribir", $"A imagem tem dados a partir da trilha {cyl} e não pode ser gravada", $"트랙 {cyl} 이후에 데이터가 있어 기록할 수 없습니다"));

            int nsec = BitConverter.ToUInt16(b, pos + 4);
            var seen = new bool[g.SectorsPerTrack];
            for (int s = 0; s < nsec; s++)
            {
                if (pos + 16 > diskSize) throw new InvalidDataException(T("D88 ファイルが途中で切れています", "The D88 file is truncated", "El archivo D88 está incompleto", "O arquivo D88 está incompleto", "D88 파일이 중간에 끊겨 있습니다"));
                int r = b[pos + 2];
                int bps = 128 << b[pos + 3];
                int size = BitConverter.ToUInt16(b, pos + 0x0E);
                if (r < 1 || r > g.SectorsPerTrack || bps != g.BytesPerSector || size != g.BytesPerSector || seen[r - 1])
                    throw new InvalidDataException(
                        T($"トラック {cyl} 面 {head} に特殊なセクタがあります(コピープロテクトなど)。\n普通の FDD では書き込めません", $"Track {cyl}, side {head} has non-standard sectors (such as copy protection).\nAn ordinary floppy drive cannot write them", $"La pista {cyl}, cara {head}, tiene sectores no estándar (por ejemplo, protección anticopia).\nUna disquetera normal no puede escribirlos", $"A trilha {cyl}, face {head}, tem setores fora do padrão (por exemplo, proteção contra cópia).\nUm drive de disquete comum não consegue gravá-los", $"트랙 {cyl}, 면 {head}에 특수한 섹터가 있습니다(복사 방지 등).\n일반 플로피 드라이브로는 기록할 수 없습니다"));
                seen[r - 1] = true;
                long dst = ((long)(cyl * 2 + head) * g.SectorsPerTrack + (r - 1)) * g.BytesPerSector;
                Array.Copy(b, pos + 16, data, dst, size);
                pos += 16 + size;
            }
            if (nsec != g.SectorsPerTrack)
                throw new InvalidDataException(T($"トラック {cyl} 面 {head} のセクタ数が {nsec} で、普通の形式と違います", $"Track {cyl}, side {head} has {nsec} sectors, which is not the standard layout", $"La pista {cyl}, cara {head}, tiene {nsec} sectores, lo que no corresponde al formato estándar", $"A trilha {cyl}, face {head}, tem {nsec} setores, o que não corresponde ao formato padrão", $"트랙 {cyl}, 면 {head}의 섹터 수가 {nsec}개로, 표준 형식과 다릅니다"));
        }

        var platform = g == G1232 ? Platform.Pc98 : ext == ".d88" && g == G720 ? Platform.Msx : Platform.Generic;
        var desc = platform == Platform.Msx ? "2DD 720KB" : Describe(g);
        return new() { FileName = name, Platform = platform,
            Description = $"{desc} ({ext.TrimStart('.').ToUpperInvariant()})", Geometry = g, Data = data };
    }

    static Geometry? MatchGeometry(int bps, int spt, int heads, int cyls)
    {
        foreach (var g in new[] { G720, G1232, G1440 })
            if (g.BytesPerSector == bps && g.SectorsPerTrack == spt && g.Heads == heads && cyls <= g.Cylinders && cyls >= g.Cylinders - 2)
                return g;
        return null;
    }

    static string Describe(Geometry g) =>
        g == G1232 ? "PC-98 2HD 1.23MB" : g == G720 ? "2DD 720KB" : "2HD 1.44MB";
}
