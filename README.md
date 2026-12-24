**日本語** | [English](README.en.md) | [Español](README.es.md) | [Português (Brasil)](README.pt-BR.md) | [한국어](README.ko.md)

# DiskPort

レトロPC(MSX / PC-98)用のフロッピーディスクを、Windows と USB フロッピードライブで手軽に扱うツールです。
DOS のコマンドを打たずに、ボタンを押すだけでフォーマット・イメージ書き込み・吸い出しができます。

![DiskPort](docs/screenshot.png)

画面は日本語・英語・スペイン語・ポルトガル語・韓国語に対応しています。最初は Windows の表示言語に合わせ、右上のリストでいつでも切り替えられます。

## できること

| 機能 | 操作 | 内容 |
|---|---|---|
| フォーマット | ディスクのボタンを押す | **MSX 2DD 720KB** / **PC-98 2HD 1.23MB** |
| イメージ書き込み | イメージファイルをウィンドウにドラッグ(またはドライブの絵をクリック) | DSK / IMG / HDM / XDF / FDI / D88 など |
| 吸い出し(バックアップ) | 「FD の中身をファイルに吸い出す」を押す | 入っているディスクを DSK / HDM / IMG に保存 |

- フォーマットと書き込みは、全トラックを読み戻して確認します(トラックごとに緑/赤で表示)。
- 吸い出しでは、読めないトラックをセクタ単位で読み直し、それでも読めないセクタは 0 で埋めて知らせます。
- 処理が終わったあとは、**ディスクを取り出すまでドライブをロック**します。その間 Windows がディスクに `System Volume Information` を書き込むのを防ぎます。

### 対応イメージ形式

| 形式 | 書き込み先 |
|---|---|
| DSK(720KB) | MSX 2DD |
| DSK(360KB) | MSX 1DD 片面 |
| HDM / XDF / TFD など(1.23MB) | PC-98 2HD |
| FDI | PC-98 2HD など(ヘッダから判定) |
| D88 | 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB |

コピープロテクトなどで特殊なセクタを含む D88 は、普通の FDD では正しく書けないため書き込みを止めます。

## 動作環境

- Windows 10 / 11(64bit)
- USB フロッピードライブ
  - PC-98 の 1.23MB を扱うには **3モード対応** のドライブが必要です
  - 動作確認: TEAC FD-05PUB(Windows 標準ドライバ)
- 実機確認:
  - MSX(Sony HB-F1XV): フォーマットしたディスクの読み込み、DSK を書き込んだディスクからの起動
  - PC-98(NEC PC-9821As): フォーマットしたディスクの読み込み、HDM / FDI / D88 を書き込んだディスクの読み込み(ディスクのほぼ全体で内容を照合)

## 使い方

1. [Releases](../../releases) から `DiskPort.exe` をダウンロードします(.NET のインストールは不要です)。
2. USB フロッピードライブをつないで、`DiskPort.exe` を起動します。
3. ディスクに直接書き込むため、管理者権限が必要なときは確認が出ます。

### ちょっとしたコツ

- 大事なディスクを吸い出すときは、ディスクのツメを **書き込み禁止** にしてから入れてください。Windows が何も書き込めなくなります。
- 取り外し可能ドライブのインデックス作成を止めると、PC に入れ直したときも `System Volume Information` が作られなくなります(管理者の PowerShell で実行):

  ```powershell
  $key = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search'
  if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
  New-ItemProperty -Path $key -Name DisableRemovableDriveIndexing -PropertyType DWord -Value 1 -Force
  ```

## フォーマットの中身

| | MSX 2DD | PC-98 2HD |
|---|---|---|
| 構成 | 80トラック × 両面 × 9セクタ × 512B | 77トラック × 両面 × 8セクタ × 1024B |
| メディアID | F9 | FE |
| 空き容量 | 713KB | 1,221KB |
| ブートセクタ | すぐ戻るだけ(Disk BASIC が起動) | 「Not a system disk」と表示して停止 |

## ビルド

.NET 8 SDK が必要です。

```powershell
dotnet build
```

配布用の単一 exe:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

アイコンは `tools/IconGen` で描いています(`dotnet run -- ..\..\Assets\DiskPort.ico preview.png`)。

## ご利用にあたって

- 吸い出しは、自分が権利を持つディスクや、法律で認められた範囲のバックアップに使ってください。コピープロテクトを外す機能はありません。
- 本ソフトは個人が作った非公式のツールで、各社とは関係ありません。MSX、PC-98、Windows など、記載の名称は各社の商標または登録商標です。対応する機種や環境を示すために使っています。

## ライセンス

DiskPort 本体は [MIT](LICENSE) です。

配布している `DiskPort.exe` には Microsoft の .NET ランタイムが含まれており、その部分には Microsoft などのライセンスが適用されます。詳しくは [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) をご覧ください。
