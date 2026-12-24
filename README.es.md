[日本語](README.md) | [English](README.en.md) | **Español** | [Português (Brasil)](README.pt-BR.md) | [한국어](README.ko.md)

# DiskPort

DiskPort es una herramienta para Windows que permite trabajar con disquetes de MSX y NEC PC-98 usando una disquetera USB.
Formatea disquetes, escribe imágenes de disco y haz copias de seguridad con un clic o arrastrando un archivo. No hace falta usar comandos de DOS.

![DiskPort](docs/screenshot-es.png)

La interfaz está disponible en español, inglés, japonés, portugués y coreano. Al principio, DiskPort usa el idioma de Windows, y puedes cambiarlo en cualquier momento en la lista de la parte superior derecha.

## Funciones

| Función | Cómo se usa | Detalles |
|---|---|---|
| Formatear | Haz clic en uno de los dos disquetes | **MSX 2DD 720KB** / **PC-98 2HD 1.23MB** |
| Escribir una imagen | Arrastra una imagen a la ventana (o haz clic en la unidad) | DSK / IMG / HDM / XDF / FDI / D88 y otros |
| Copia de seguridad | Haz clic en el botón inferior | Guarda el disquete insertado como DSK / HDM / IMG |

- Después de formatear, se leen todas las pistas para comprobar que son legibles. Después de escribir una imagen, se leen todas las pistas y se comparan con la imagen. El resultado de cada pista se muestra en verde o rojo.
- Al hacer una copia de seguridad, las pistas ilegibles se vuelven a leer sector por sector. Los sectores que siguen sin poder leerse se rellenan con ceros, y se indica cuántos fueron.
- Al terminar, la unidad **queda bloqueada hasta que extraigas el disquete**, para que Windows no pueda añadir la carpeta `System Volume Information`.

### Formatos de imagen compatibles

| Formato | Se escribe como |
|---|---|
| DSK (720KB) | MSX 2DD |
| DSK (360KB) | MSX 1DD, una cara |
| HDM / XDF / TFD, etc. (1.23MB) | PC-98 2HD |
| FDI | PC-98 2HD y otros (se detecta por la cabecera) |
| D88 | 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB |

Las imágenes D88 con sectores no estándar, como las de discos con protección anticopia, se rechazan porque una disquetera normal no puede reproducirlos.

## Requisitos

- Windows 10 / 11 (64 bits)
- Una disquetera USB de 3,5 pulgadas
  - El formato PC-98 de 1.23MB necesita una unidad de **3 modos** (compatible también con 360 rpm y 1024 bytes por sector). Muchas disqueteras USB vendidas fuera de Japón no son de 3 modos, así que compruébalo antes de comprar.
  - Probado con: TEAC FD-05PUB (controlador estándar de Windows)
- Probado en equipos reales:
  - MSX (Sony HB-F1XV, MSX2+): los disquetes formateados se leen correctamente, y un disquete escrito desde una imagen DSK arranca
  - PC-98 (NEC PC-9821As): los disquetes formateados y los escritos desde imágenes HDM / FDI / D88 se leen correctamente (contenido comprobado en casi todo el disco)

## Primeros pasos

1. Descarga `DiskPort.exe` desde [Releases](../../releases). No es necesario instalar .NET.
2. Conecta la disquetera USB y ejecuta `DiskPort.exe`.
3. DiskPort escribe directamente en el disquete, por lo que puede pedirte reiniciar como administrador.

**Formatear un disquete o escribir una imagen borra todo su contenido.**

### Consejos

- Antes de copiar un disquete valioso, coloca su pestaña en la posición de **protección contra escritura** para que Windows no pueda escribir en él.
- Para que Windows no añada `System Volume Information` cuando vuelvas a insertar el disquete, desactiva la indexación de las unidades extraíbles. Esto afecta a todas ellas, incluidas las memorias USB. Ejecuta en PowerShell como administrador:

  ```powershell
  $key = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search'
  if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
  New-ItemProperty -Path $key -Name DisableRemovableDriveIndexing -PropertyType DWord -Value 1 -Force
  ```

## Detalles del formato

| | MSX 2DD | PC-98 2HD |
|---|---|---|
| Estructura | 80 pistas × 2 caras × 9 sectores × 512 bytes | 77 pistas × 2 caras × 8 sectores × 1024 bytes |
| ID de medio | F9 | FE |
| Espacio libre | 713KB | 1221KB |
| Sector de arranque | Vuelve de inmediato y el MSX inicia Disk BASIC | Muestra "Not a system disk" y se detiene |

## Compilación

Requiere el SDK de .NET 8.

```powershell
dotnet build DiskPort.csproj
```

Versión de distribución en un solo archivo:

```powershell
dotnet publish DiskPort.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

El icono se dibuja con `tools/IconGen`.

## Aviso

- Usa la copia de seguridad solo con disquetes sobre los que tengas derechos o dentro de lo que permita la ley de tu país. DiskPort no elimina protecciones anticopia.
- DiskPort es un proyecto personal no oficial y no está afiliado a ninguna de las empresas mencionadas. MSX, PC-98, Windows y los demás nombres son marcas comerciales o registradas de sus respectivos propietarios, y se usan aquí solo para indicar compatibilidad.

## Licencia

DiskPort se publica bajo la [licencia MIT](LICENSE).

El archivo `DiskPort.exe` distribuido incluye el entorno de ejecución .NET de Microsoft, sujeto a sus propias licencias de Microsoft y de terceros. Consulta [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
