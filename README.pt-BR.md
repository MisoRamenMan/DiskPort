[日本語](README.md) | [English](README.en.md) | [Español](README.es.md) | **Português (Brasil)** | [한국어](README.ko.md)

# DiskPort

O DiskPort é uma ferramenta para Windows que permite trabalhar com disquetes de MSX e NEC PC-98 usando um drive de disquete USB.
Formate disquetes, grave imagens de disco e faça backups com um clique ou arrastando um arquivo. Não é preciso usar comandos do DOS.

![DiskPort](docs/screenshot-pt.png)

A interface está disponível em português, inglês, espanhol, japonês e coreano. No início, o DiskPort usa o idioma do Windows, e você pode trocá-lo a qualquer momento na lista no canto superior direito.

## Recursos

| Recurso | Como usar | Detalhes |
|---|---|---|
| Formatar | Clique em um dos dois disquetes | **MSX 2DD 720KB** / **PC-98 2HD 1.23MB** |
| Gravar uma imagem | Arraste uma imagem para a janela (ou clique no drive) | DSK / IMG / HDM / XDF / FDI / D88 e outros |
| Backup | Clique no botão na parte inferior | Salva o disquete inserido como DSK / HDM / IMG |

- Depois de formatar, todas as trilhas são lidas para confirmar que estão legíveis. Depois de gravar uma imagem, todas as trilhas são lidas e comparadas com ela. O resultado de cada trilha aparece em verde ou vermelho.
- No backup, as trilhas ilegíveis são lidas de novo, setor por setor. Os setores que continuam ilegíveis são preenchidos com zeros, e o DiskPort informa quantos foram.
- Ao terminar, o drive **fica bloqueado até você retirar o disquete**, para que o Windows não possa criar a pasta `System Volume Information`.

### Formatos de imagem compatíveis

| Formato | Gravado como |
|---|---|
| DSK (720KB) | MSX 2DD |
| DSK (360KB) | MSX 1DD, face simples |
| HDM / XDF / TFD etc. (1.23MB) | PC-98 2HD |
| FDI | PC-98 2HD e outros (detectado pelo cabeçalho) |
| D88 | 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB |

Imagens D88 com setores fora do padrão, como as de discos com proteção contra cópia, são recusadas porque um drive comum não consegue reproduzi-los.

## Requisitos

- Windows 10 / 11 (64 bits)
- Um drive de disquete USB de 3,5 polegadas
  - O formato PC-98 de 1.23MB exige um drive de **3 modos** (compatível também com 360 rpm e 1024 bytes por setor). Muitos drives USB vendidos fora do Japão não são de 3 modos, então verifique antes de comprar.
  - Testado com: TEAC FD-05PUB (driver padrão do Windows)
- Testado em máquinas reais:
  - MSX (Sony HB-F1XV, MSX2+): os disquetes formatados são lidos corretamente, e um disquete gravado a partir de uma imagem DSK inicializa
  - PC-98 (NEC PC-9821As): os disquetes formatados e os gravados a partir de imagens HDM / FDI / D88 são lidos corretamente (conteúdo verificado em quase todo o disco)

## Primeiros passos

1. Baixe o `DiskPort.exe` em [Releases](../../releases). Não é necessário instalar o .NET.
2. Conecte o drive de disquete USB e execute o `DiskPort.exe`.
3. O DiskPort grava diretamente no disquete, por isso pode pedir para reiniciar como administrador.

**Formatar um disquete ou gravar uma imagem apaga todo o conteúdo dele.**

### Dicas

- Antes de fazer backup de um disquete importante, coloque a trava dele na posição de **proteção contra gravação**, para que o Windows não possa gravar nada.
- Para que o Windows não crie `System Volume Information` quando você inserir o disquete de novo, desative a indexação de unidades removíveis. Isso vale para todas elas, inclusive pen drives. Execute no PowerShell como administrador:

  ```powershell
  $key = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search'
  if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
  New-ItemProperty -Path $key -Name DisableRemovableDriveIndexing -PropertyType DWord -Value 1 -Force
  ```

## Detalhes do formato

| | MSX 2DD | PC-98 2HD |
|---|---|---|
| Estrutura | 80 trilhas × 2 faces × 9 setores × 512 bytes | 77 trilhas × 2 faces × 8 setores × 1024 bytes |
| ID de mídia | F9 | FE |
| Espaço livre | 713KB | 1221KB |
| Setor de boot | Retorna imediatamente e o MSX inicia o Disk BASIC | Mostra "Not a system disk" e para |

## Compilação

Requer o SDK do .NET 8.

```powershell
dotnet build DiskPort.csproj
```

Versão de distribuição em um único arquivo:

```powershell
dotnet publish DiskPort.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

O ícone é desenhado por `tools/IconGen`.

## Aviso

- Use o backup apenas com disquetes sobre os quais você tenha direitos ou dentro do que a lei do seu país permite. O DiskPort não remove proteções contra cópia.
- O DiskPort é um projeto pessoal não oficial e não tem vínculo com nenhuma das empresas mencionadas. MSX, PC-98, Windows e os demais nomes são marcas comerciais ou registradas de seus respectivos proprietários, usadas aqui apenas para indicar compatibilidade.

## Licença

O DiskPort é distribuído sob a [licença MIT](LICENSE).

O `DiskPort.exe` distribuído inclui o runtime .NET da Microsoft, sujeito às licenças da Microsoft e de terceiros. Consulte [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
