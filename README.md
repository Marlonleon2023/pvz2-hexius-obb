# pvz2-hexius-obb

Repositorio de assets de descarga del OBB de **PVZ2 Hexius** (`com.ea.game.pvz2_hex`).

Las partes del OBB **no se guardan en git**: se publican como assets de un GitHub Release para no superar el límite de 100 MB por archivo de git y para aprovechar el límite de GitHub Releases de hasta 1000 assets por release, menos de 2 GiB por archivo y sin límite de tamaño total ni de ancho de banda.

## Release actual: `obb-502-v2`

OBB: `main.502.com.ea.game.pvz2_hex.obb`

- Tamaño: `1445244928` bytes
- SHA-256: `2db7e3d717748521a4b9623d3e9e8e46e08bd473b9494fcb6c5eff6e17fe2a43`

Assets:

| Asset | Tamaño | SHA-256 |
|---|---:|---|
| [obb.part001](https://github.com/Marlonleon2023/pvz2-hexius-obb/releases/download/obb-502-v2/obb.part001) | 1073741824 | `2b3a80ff91a3dac5bbe2e7ae154ccc3fa586daf4c662dc25c45da4326e8552ef` |
| [obb.part002](https://github.com/Marlonleon2023/pvz2-hexius-obb/releases/download/obb-502-v2/obb.part002) | 371503104 | `cc5892ae66628b2d4a4b85a530a9e7b7af7e05df94c7bd9c7f2399a5ea9f86da` |
| [hexius_obb.json](https://github.com/Marlonleon2023/pvz2-hexius-obb/releases/download/obb-502-v2/hexius_obb.json) | 704 | manifiesto |
| [SHA256SUMS.txt](https://github.com/Marlonleon2023/pvz2-hexius-obb/releases/download/obb-502-v2/SHA256SUMS.txt) | 256 | sumas de verificación |

El manifiesto también está copiado en [`manifests/obb-502-v2.json`](manifests/obb-502-v2.json) dentro del repo.

> Las URLs de `releases/download/...` responden con una redirección `302` a una URL firmada temporal. El descargador debe seguir redirecciones manualmente y volver a pedir la URL original de GitHub al reanudar.

## Herramientas para dividir el OBB

- **`split-obb.exe`** (recomendado): ejecutable autónomo para Windows (.NET Framework 4.x, no requiere permisos de PowerShell).
- `split-obb.ps1`: alternativa en PowerShell con la misma lógica.
- `src/split-obb.cs`: código fuente C# del ejecutable.
- `build-exe.cmd`: recompila `split-obb.exe` con el `csc.exe` incluido en Windows.

Por defecto el ejecutable busca `main.502.com.ea.game.pvz2_hex.obb` en su misma carpeta, divide en partes de **1 GiB** y guarda las partes y el manifiesto en `release\<Tag>\`.

### Uso

```powershell
# Dividir el OBB de la carpeta actual y generar el manifiesto
.\split-obb.exe -GitHubUser Marlonleon2023

# Actualización futura del OBB (nuevo tag y versión de manifiesto)
.\split-obb.exe -GitHubUser Marlonleon2023 -Tag obb-502-v2 -Version 2

# Regenerar solo el manifiesto con las partes ya creadas (sin recopiar)
.\split-obb.exe -ManifestOnly -GitHubUser Marlonleon2023

# Forzar regeneración de partes y manifiesto
.\split-obb.exe -GitHubUser Marlonleon2023 -Force

# Opciones útiles
.\split-obb.exe -ObbPath "C:\ruta\main.502.com.ea.game.pvz2_hex.obb" `
                -OutputDir "C:\ruta\release\obb-502-v1" `
                -GitHubRepo pvz2-hexius-obb -PartSize 1GiB
.\split-obb.exe -Help
```

La versión PowerShell se usa igual:

```powershell
powershell -ExecutionPolicy Bypass -File .\split-obb.ps1 -GitHubUser Marlonleon2023
```

### Qué hace

1. Valida que cada parte mida menos de 2 GiB y revisa el espacio libre en disco.
2. Copia el OBB en partes secuenciales `obb.part001`, `obb.part002`, ... sin cargarlo entero en memoria.
3. Calcula SHA-256 de cada parte y del OBB completo.
4. Genera `hexius_obb.json` con las URLs de GitHub Releases, tamaños y hashes, y `SHA256SUMS.txt`.

### Recompilar el ejecutable

```bat
build-exe.cmd
```

### Verificar las partes manualmente

```powershell
cmd /c copy /b obb.part001 + obb.part002 main.502.com.ea.game.pvz2_hex.obb
Get-FileHash .\main.502.com.ea.game.pvz2_hex.obb -Algorithm SHA256
```

El hash debe coincidir con `2db7e3d717748521a4b9623d3e9e8e46e08bd473b9494fcb6c5eff6e17fe2a43`.

### Subir assets a GitHub Releases

Desde Git Bash (con credencial de GitHub ya guardada en Git Credential Manager):

```bash
cd "/c/Users/Marlon Leon/Downloads/PVZ2_Modding/PVZ2_Archivos_Juego/pvz2-hexius-obb"
bash upload-release.sh
```

El script busca o crea el release borrador, omite los assets ya subidos, borra/reemplaza los incompletos, sube cada archivo con barra de progreso de `curl` y publica el release al final.

Para otro tag:

```bash
TAG=obb-502-v2 bash upload-release.sh
```

## Manifiesto remoto firmado (`latest.json`)

El APK con descarga remota consulta:

- `https://raw.githubusercontent.com/Marlonleon2023/pvz2-hexius-obb/main/latest.json`
- `https://raw.githubusercontent.com/Marlonleon2023/pvz2-hexius-obb/main/latest.json.sig`

El archivo `.sig` contiene la firma **SHA-256 with RSA** del contenido exacto de `latest.json` en Base64. El APK lleva incrustada la clave pública RSA del keystore `hexius-release.jks`; si la firma no es válida, ignora el manifiesto remoto y usa el último manifiesto válido guardado en caché o el manifiesto embebido en `assets/hexius_obb.json`.

- Comprobación en segundo plano: al arrancar con el OBB ya listo, como máximo una vez cada **6 horas**. Si falla la red, reintenta a los **30 minutos**.
- En una instalación nueva o descarga pendiente, intenta leer el manifiesto remoto antes de descargar; si no hay red o falla, usa el manifiesto embebido o el último válido en caché.
- El cliente solo sustituye el OBB después de verificar el SHA-256 completo del archivo descargado.
- El manifiesto remoto solo se acepta si su `version` es mayor que la del manifiesto embebido.

### Firmar `latest.json`

`latest.json` es una copia del manifiesto de la release actual. Para publicar una versión nueva:

```powershell
# 1. Generar/copiar el manifiesto nuevo en latest.json (versión 2, 3, ...)
#    Las URLs deben apuntar al release nuevo (obb-502-v2, ...)

# 2. Configurar la contraseña del keystore y firmar
$env:HEXIUS_KEY_PASS = "hexius123"
cmd /c sign-manifest.cmd

# Si se usa otro keystore/alias/archivo, pasar los 4 argumentos:
cmd /c sign-manifest.cmd "ruta\keystore.jks" hexius latest.json latest.json.sig
```

El script `sign-manifest.cmd` usa por defecto `..\..\PVZ2_Herramientas\keys\hexius-release.jks` y el alias `hexius`, y ejecuta `tools\SignManifest.java` con el JDK instalado. El archivo `.sig` generado debe subirse a la rama `main` junto con `latest.json`.

> No subir nunca el keystore ni la contraseña al repositorio. Si se cambia la clave pública, hay que recompilar el APK con la nueva clave incrustada.

## Notas para publicar un release nuevo

1. Generar las partes y el manifiesto nuevos con `split-obb.exe -GitHubUser Marlonleon2023 -Tag obb-502-v2 -Version 2`.
2. Crear el release y subir las partes, `hexius_obb.json` y `SHA256SUMS.txt` (`TAG=obb-502-v2 bash upload-release.sh`).
3. Copiar el manifiesto nuevo a `latest.json`, firmarlo con `sign-manifest.cmd` y hacer commit/push de `latest.json` y `latest.json.sig` a `main`.
4. Los APK con descarga remota detectarán la versión nueva y descargarán sus partes; los APK antiguos seguirán usando su manifiesto embebido.
5. No borrar releases antiguos: los APK antiguos siguen apuntando a su tag.
6. El APK lleva el manifiesto embebido en `assets/hexius_obb.json` como respaldo; el cliente valida la firma RSA del manifiesto remoto antes de confiar en él.

