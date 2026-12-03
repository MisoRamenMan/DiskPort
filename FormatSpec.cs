namespace RetroFDFormat;

/// <summary>FAT12 フロッピーのフォーマット仕様。</summary>
public sealed record FormatSpec(
    string Name,
    int MediaType,
    int Cylinders,
    int Heads,
    int SectorsPerTrack,
    int BytesPerSector,
    int SectorsPerCluster,
    int RootEntries,
    int SectorsPerFat,
    byte MediaDescriptor,
    byte[] BootPrefix,   // 先頭3バイト(ジャンプ命令) + OEM名8バイト
    byte[] BootCode)     // オフセット 0x1E から置くコード
{
    const int ReservedSectors = 1;
    const int FatCount = 2;

    public int TotalSectors => Cylinders * Heads * SectorsPerTrack;
    public int RootDirSectors => RootEntries * 32 / BytesPerSector;
    public int SystemSectors => ReservedSectors + FatCount * SectorsPerFat + RootDirSectors;
    public int SystemAreaBytes => SystemSectors * BytesPerSector;
    public Geometry Geometry => new(MediaType, Cylinders, Heads, SectorsPerTrack, BytesPerSector);

    /// <summary>ブートセクタ + FAT×2 + ルートディレクトリ。</summary>
    public byte[] BuildSystemArea()
    {
        var b = new byte[SystemAreaBytes];

        BootPrefix.CopyTo(b, 0);
        // BPB (オフセット 0x0B〜0x1D)
        W16(b, 0x0B, BytesPerSector);
        b[0x0D] = (byte)SectorsPerCluster;
        W16(b, 0x0E, ReservedSectors);
        b[0x10] = FatCount;
        W16(b, 0x11, RootEntries);
        W16(b, 0x13, TotalSectors);
        b[0x15] = MediaDescriptor;
        W16(b, 0x16, SectorsPerFat);
        W16(b, 0x18, SectorsPerTrack);
        W16(b, 0x1A, Heads);
        W16(b, 0x1C, 0); // 隠しセクタ
        BootCode.CopyTo(b, 0x1E);
        b[0x1FE] = 0x55;
        b[0x1FF] = 0xAA;

        // FAT の先頭: メディアID, FF, FF
        for (int i = 0; i < FatCount; i++)
        {
            int off = (ReservedSectors + i * SectorsPerFat) * BytesPerSector;
            b[off] = MediaDescriptor;
            b[off + 1] = 0xFF;
            b[off + 2] = 0xFF;
        }
        // ルートディレクトリは 0 のまま(空)
        return b;
    }

    static void W16(byte[] b, int off, int v)
    {
        b[off] = (byte)v;
        b[off + 1] = (byte)(v >> 8);
    }

    static byte[] Prefix(byte j0, byte j1, byte j2, string oem)
    {
        var p = new byte[11];
        p[0] = j0; p[1] = j1; p[2] = j2;
        for (int i = 0; i < 8; i++) p[3 + i] = (byte)(i < oem.Length ? oem[i] : ' ');
        return p;
    }

    /// <summary>
    /// MSX 2DD 720KB (80トラック・両面・9セクタ×512B, メディアID F9)。
    /// ブートコードは RET だけ: ディスクROMが呼んでもすぐ戻り、Disk BASIC が起動する。
    /// </summary>
    public static readonly FormatSpec Msx2DD = new(
        "MSX 2DD 720KB", MediaTypes.F3_720_512,
        Cylinders: 80, Heads: 2, SectorsPerTrack: 9, BytesPerSector: 512,
        SectorsPerCluster: 2, RootEntries: 112, SectorsPerFat: 3, MediaDescriptor: 0xF9,
        BootPrefix: Prefix(0xEB, 0xFE, 0x90, "MSXFDFMT"),
        BootCode: [0xC9]); // RET

    /// <summary>
    /// PC-98 2HD 1.23MB (77トラック・両面・8セクタ×1024B, メディアID FE)。
    /// ブートコードは画面左上に "Not a system disk" と出して停止する(x86)。
    /// </summary>
    public static readonly FormatSpec Pc98_2HD = new(
        "PC-98 2HD 1.23MB", MediaTypes.F3_1Pt23_1024,
        Cylinders: 77, Heads: 2, SectorsPerTrack: 8, BytesPerSector: 1024,
        SectorsPerCluster: 1, RootEntries: 192, SectorsPerFat: 2, MediaDescriptor: 0xFE,
        BootPrefix: Prefix(0xEB, 0x1C, 0x90, "98FDFMT "), // JMP 0x1E
        BootCode: Pc98BootCode());

    static byte[] Pc98BootCode()
    {
        byte[] code =
        [
            0xB8, 0x00, 0xA0,       // 1E: mov ax,0A000h   (テキストVRAM)
            0x8E, 0xC0,             // 21: mov es,ax
            0x31, 0xFF,             // 23: xor di,di
            0x0E,                   // 25: push cs
            0x1F,                   // 26: pop ds
            0xE8, 0x00, 0x00,       // 27: call 2A
            0x5E,                   // 2A: pop si          (si = 自分の位置)
            0x83, 0xC6, 0x11,       // 2B: add si,11h      (→ 3B: メッセージ)
            0xFC,                   // 2E: cld
            0xAC,                   // 2F: lodsb
            0x08, 0xC0,             // 30: or al,al
            0x74, 0x05,             // 32: jz 39
            0x32, 0xE4,             // 34: xor ah,ah       (ANK文字)
            0xAB,                   // 36: stosw
            0xEB, 0xF6,             // 37: jmp 2F
            0xEB, 0xFE,             // 39: jmp $           (停止)
        ];
        var msg = System.Text.Encoding.ASCII.GetBytes("Not a system disk\0");
        return [.. code, .. msg];   // 3B: メッセージ
    }
}
