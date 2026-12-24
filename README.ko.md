[日本語](README.md) | [English](README.en.md) | [Español](README.es.md) | [Português (Brasil)](README.pt-BR.md) | **한국어**

# DiskPort

DiskPort는 USB 플로피 드라이브로 MSX와 NEC PC-98용 플로피 디스크를 다루는 Windows용 도구입니다.
DOS 명령을 입력하지 않고, 클릭이나 끌어 놓기만으로 포맷, 이미지 기록, 백업을 할 수 있습니다.

![DiskPort](docs/screenshot-ko.png)

화면은 한국어, 영어, 일본어, 스페인어, 포르투갈어를 지원합니다. 처음에는 Windows 표시 언어를 따르며, 오른쪽 위 목록에서 언제든지 바꿀 수 있습니다.

## 기능

| 기능 | 사용 방법 | 내용 |
|---|---|---|
| 포맷 | 두 디스크 중 하나를 클릭 | **MSX 2DD 720KB** / **PC-98 2HD 1.23MB** |
| 이미지 기록 | 이미지 파일을 창으로 끌어 놓기(또는 드라이브 그림 클릭) | DSK / IMG / HDM / XDF / FDI / D88 등 |
| 백업 | 아래쪽 버튼을 클릭 | 넣은 디스크를 DSK / HDM / IMG로 저장 |

- 포맷한 뒤에는 모든 트랙을 다시 읽어 읽을 수 있는지 확인합니다. 이미지를 기록한 뒤에는 모든 트랙을 다시 읽어 이미지와 비교합니다. 결과는 트랙별로 초록색 또는 빨간색으로 표시됩니다.
- 백업할 때 읽을 수 없는 트랙은 섹터 단위로 다시 읽습니다. 그래도 읽을 수 없는 섹터는 0으로 채우고 개수를 알려 줍니다.
- 작업이 끝나면 **디스크를 꺼낼 때까지 드라이브를 잠가** Windows가 `System Volume Information` 폴더를 만들지 못하게 합니다.

### 지원하는 이미지 형식

| 형식 | 기록되는 형식 |
|---|---|
| DSK (720KB) | MSX 2DD |
| DSK (360KB) | MSX 1DD 단면 |
| HDM / XDF / TFD 등 (1.23MB) | PC-98 2HD |
| FDI | PC-98 2HD 등(헤더로 판별) |
| D88 | 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB |

복사 방지 등으로 특수한 섹터가 들어 있는 D88은 일반 플로피 드라이브로 재현할 수 없으므로 기록하지 않습니다.

## 필요한 환경

- Windows 10 / 11 (64비트)
- 3.5인치 USB 플로피 드라이브
  - PC-98의 1.23MB 형식에는 **3모드** 드라이브(360rpm, 섹터당 1024바이트도 지원)가 필요합니다. 일본 밖에서 판매되는 USB 플로피 드라이브 중에는 3모드를 지원하지 않는 제품이 많으므로 구입하기 전에 확인하세요.
  - 동작 확인: TEAC FD-05PUB(Windows 표준 드라이버)
- 실제 기기에서 확인한 내용:
  - MSX(Sony HB-F1XV, MSX2+): 포맷한 디스크 읽기, DSK 이미지를 기록한 디스크로 부팅
  - PC-98(NEC PC-9821As): 포맷한 디스크와 HDM / FDI / D88 이미지를 기록한 디스크 읽기(디스크의 거의 전체 내용을 대조)

## 사용 방법

1. [Releases](../../releases)에서 `DiskPort.exe`를 내려받습니다. .NET을 설치할 필요는 없습니다.
2. USB 플로피 드라이브를 연결하고 `DiskPort.exe`를 실행합니다.
3. 디스크에 직접 기록하므로, 관리자 권한으로 다시 시작할지 물을 수 있습니다.

**포맷하거나 이미지를 기록하면 디스크의 내용이 모두 지워집니다.**

### 도움말

- 소중한 디스크를 백업할 때는 먼저 디스크의 탭을 **쓰기 금지** 위치로 옮겨 Windows가 아무것도 기록하지 못하게 하세요.
- 디스크를 다시 넣었을 때도 `System Volume Information`이 만들어지지 않게 하려면 이동식 드라이브의 인덱싱을 끄세요. USB 메모리를 포함한 모든 이동식 드라이브에 적용됩니다. 관리자 권한 PowerShell에서 실행합니다.

  ```powershell
  $key = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search'
  if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
  New-ItemProperty -Path $key -Name DisableRemovableDriveIndexing -PropertyType DWord -Value 1 -Force
  ```

## 포맷 상세

| | MSX 2DD | PC-98 2HD |
|---|---|---|
| 구성 | 80트랙 × 양면 × 9섹터 × 512바이트 | 77트랙 × 양면 × 8섹터 × 1024바이트 |
| 미디어 ID | F9 | FE |
| 여유 공간 | 713KB | 1,221KB |
| 부트 섹터 | 바로 돌아가며 MSX가 Disk BASIC을 시작 | "Not a system disk"를 표시하고 정지 |

## 빌드

.NET 8 SDK가 필요합니다.

```powershell
dotnet build DiskPort.csproj
```

배포용 단일 파일:

```powershell
dotnet publish DiskPort.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

아이콘은 `tools/IconGen`으로 그립니다.

## 이용 안내

- 백업 기능은 본인이 권리를 가진 디스크나 법으로 허용된 범위에서만 사용하세요. DiskPort에는 복사 방지를 해제하는 기능이 없습니다.
- DiskPort는 개인이 만든 비공식 도구이며, 언급된 회사들과 관계가 없습니다. MSX, PC-98, Windows 등의 명칭은 각 회사의 상표 또는 등록 상표이며, 호환 기종과 환경을 나타내기 위해서만 사용합니다.

## 라이선스

DiskPort 자체는 [MIT 라이선스](LICENSE)로 배포됩니다.

배포하는 `DiskPort.exe`에는 Microsoft .NET 런타임이 포함되어 있으며, 그 부분에는 Microsoft와 제3자의 라이선스가 적용됩니다. 자세한 내용은 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)를 참고하세요.
