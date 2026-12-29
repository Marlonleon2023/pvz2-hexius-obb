# pvz2-hexius-obb

Repositorio de assets de descarga del OBB de **PVZ2 Hexius** (`com.ea.game.pvz2_hex`).

Las partes del OBB **no se guardan en git**: se publican como assets de un GitHub Release para no superar el límite de 100 MB por archivo de git y para aprovechar el límite de GitHub Releases de hasta 1000 assets por release, menos de 2 GiB por archivo y sin límite de tamaño total ni de ancho de banda.

## Release actual: `obb-502-v1`

OBB: `main.502.com.ea.game.pvz2_hex.obb`

- Tamaño: `1445756928` bytes
- SHA-256: `259dbf94a2c3de6ca01e91fa97fed5e558caa72efeec4b1a708046b391a2e975`

Assets:

| Asset | Tamaño | SHA-256 |
|---|---:|---|
| [obb.part001](https://github.com/Marlonleon2023/pvz2-hexius-obb/releases/download/obb-502-v1/obb.part001) | 1073741824 | `8927cb13397c63de0d53a0a08d6584ac249627b69762cfcc721e9416f764dc1a` |
| [obb.part002](https://github.com/Marlonleon2023/pvz2-hexius-obb/releases/download/obb-502-v1/obb.part002) | 372015104 | `7913e54474f5f8c39bf3edde53866be63bcb03ae1227f341e3b028383b0c5d04` |
| [hexius_obb.json](https://github.com/Marlonleon2023/pvz2-hexius-obb/releases/download/obb-502-v1/hexius_obb.json) | 704 | manifiesto |
| [SHA256SUMS.txt](https://github.com/Marlonleon2023/pvz2-hexius-obb/releases/download/obb-502-v1/SHA256SUMS.txt) | 256 | sumas de verificación |

El manifiesto también está copiado en [`manifests/obb-502-v1.json`](manifests/obb-502-v1.json) dentro del repo.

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

El hash debe coincidir con `259dbf94a2c3de6ca01e91fa97fed5e558caa72efeec4b1a708046b391a2e975`.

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

## Notas para publicar un release nuevo

- Crear el release con el tag correspondiente (por ejemplo `obb-502-v2`).
- Subir como assets las partes y `hexius_obb.json` (y opcionalmente `SHA256SUMS.txt`).
- No borrar releases antiguos: los APK antiguos siguen apuntando a su tag.
- El APK lleva el manifiesto embebido en `assets/hexius_obb.json`; el cliente nunca debe confiar en un manifiesto remoto sin verificar SHA-256.
