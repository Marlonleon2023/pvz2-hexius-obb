<#
.SYNOPSIS
    Divide el OBB de PVZ2 en partes de menos de 2 GiB para GitHub Releases
    y genera el manifiesto hexius_obb.json con tamaños y SHA-256.

.EXAMPLE
    # Con los valores por defecto (OBB en esta misma carpeta, partes de 1 GiB)
    powershell -ExecutionPolicy Bypass -File .\split-obb.ps1 -GitHubUser MiUsuario

.EXAMPLE
    # Cambiar tag/version para una actualizacion futura del OBB
    powershell -ExecutionPolicy Bypass -File .\split-obb.ps1 -GitHubUser MiUsuario -Tag obb-502-v2 -Version 2

.EXAMPLE
    # Regenerar solo el manifiesto (sin volver a copiar las partes)
    powershell -ExecutionPolicy Bypass -File .\split-obb.ps1 -ManifestOnly -GitHubUser MiUsuario
#>
[CmdletBinding()]
param(
    [string]$ObbPath,
    [string]$OutputDir,
    [string]$GitHubUser = "TU_USUARIO",
    [string]$GitHubRepo = "pvz2-hexius-obb",
    [string]$Tag = "obb-502-v1",
    [int]$Version = 1,
    [int64]$PartSize = 1073741824, # 1 GiB; debe ser menor que 2 GiB (limite de GitHub)
    [switch]$ManifestOnly,
    [switch]$Force
)

$ErrorActionPreference = "Stop"

function Get-PartName {
    param([int]$Index, [int]$Digits)
    return "obb.part" + $Index.ToString("D$Digits")
}

function Format-ByteSize {
    param([int64]$Bytes)
    if ($Bytes -ge 1GB) { return "{0:N2} GiB" -f ($Bytes / 1GB) }
    if ($Bytes -ge 1MB) { return "{0:N2} MiB" -f ($Bytes / 1MB) }
    return "{0:N0} bytes" -f $Bytes
}

if ([string]::IsNullOrWhiteSpace($ObbPath)) {
    $ObbPath = Join-Path $PSScriptRoot "main.502.com.ea.game.pvz2_hex.obb"
}
if (-not (Test-Path -LiteralPath $ObbPath -PathType Leaf)) {
    throw "No se encontro el OBB: $ObbPath"
}
$obb = Get-Item -LiteralPath $ObbPath
$total = [int64]$obb.Length
if ($total -le 0) {
    throw "El OBB esta vacio: $($obb.FullName)"
}

$GitHubMaxAsset = 2147483648L # 2 GiB
if ($PartSize -le 0 -or $PartSize -ge $GitHubMaxAsset) {
    throw "PartSize debe ser mayor que 0 y menor que 2 GiB (2147483648 bytes)."
}
if ($Version -lt 1) {
    throw "Version debe ser 1 o mayor."
}

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $PSScriptRoot "release\$Tag"
}
$outFull = [IO.Path]::GetFullPath($OutputDir).TrimEnd('\')
$obbDir = [IO.Path]::GetDirectoryName($obb.FullName).TrimEnd('\')
if ($outFull -ieq $obbDir) {
    throw "La carpeta de salida no puede ser la misma carpeta que contiene el OBB. Usa una subcarpeta (por ejemplo, release\$Tag)."
}

$partCount = [int][Math]::Ceiling($total / [double]$PartSize)
$digits = [Math]::Max(3, $partCount.ToString().Length)

if ($ManifestOnly) {
    if (-not (Test-Path -LiteralPath $outFull -PathType Container)) {
        throw "No existe la carpeta de salida para -ManifestOnly: $outFull"
    }
}
else {
    if (-not (Test-Path -LiteralPath $outFull -PathType Container)) {
        New-Item -ItemType Directory -Path $outFull -Force | Out-Null
    }

    $existingGenerated = @(
        Get-ChildItem -LiteralPath $outFull -File -ErrorAction SilentlyContinue | Where-Object {
            $_.Name -like 'obb.part*' -or $_.Name -eq 'hexius_obb.json' -or $_.Name -eq 'SHA256SUMS.txt'
        }
    )
    if ($existingGenerated.Count -gt 0) {
        if (-not $Force) {
            throw "La carpeta de salida ya contiene partes/manifiesto: $outFull. Usa -Force para regenerarlos."
        }
        $existingGenerated | Remove-Item -Force
    }

    $driveRoot = [IO.Path]::GetPathRoot($outFull)
    if ($driveRoot) {
        try {
            $drive = New-Object System.IO.DriveInfo($driveRoot)
            $needed = $total + 67108864L # margen de 64 MiB
            if ($drive.AvailableFreeSpace -lt $needed) {
                throw ("No hay espacio suficiente en {0}. Se necesitan {1}, disponibles {2}." -f $driveRoot, (Format-ByteSize $needed), (Format-ByteSize $drive.AvailableFreeSpace))
            }
        }
        catch [System.ArgumentException] {
            # Ruta UNC o unidad sin DriveInfo: se omite la comprobacion.
        }
    }

    Write-Host "OBB origen : $($obb.FullName)"
    Write-Host "Tamano      : $total bytes ($(Format-ByteSize $total))"
    Write-Host "Partes      : $partCount x hasta $(Format-ByteSize $PartSize)"
    Write-Host "Salida      : $outFull"
    Write-Host ""

    $bufferSize = 4 * 1024 * 1024
    $buffer = [byte[]]::new($bufferSize)
    $inputStream = [IO.File]::Open($obb.FullName, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
    try {
        for ($i = 1; $i -le $partCount; $i++) {
            $partName = Get-PartName -Index $i -Digits $digits
            $outPath = Join-Path $outFull $partName
            $offset = [int64]($i - 1) * $PartSize
            $expectedSize = [int64][Math]::Min($PartSize, $total - $offset)

            Write-Host ("Copiando parte {0}/{1}: {2} ({3})..." -f $i, $partCount, $partName, (Format-ByteSize $expectedSize))

            $written = [int64]0
            $outStream = [IO.File]::Open($outPath, [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None)
            try {
                while ($written -lt $expectedSize) {
                    $remaining = $expectedSize - $written
                    $toRead = [int][Math]::Min([int64]$bufferSize, $remaining)
                    $read = $inputStream.Read($buffer, 0, $toRead)
                    if ($read -le 0) {
                        throw "Fin de archivo inesperado al copiar $partName."
                    }
                    $outStream.Write($buffer, 0, $read)
                    $written += $read
                }
                $outStream.Flush()
            }
            finally {
                $outStream.Dispose()
            }
        }
    }
    finally {
        $inputStream.Dispose()
    }
    Write-Host ""
}

Write-Host "Calculando SHA-256 del OBB completo..."
$fullHash = (Get-FileHash -LiteralPath $obb.FullName -Algorithm SHA256).Hash.ToLowerInvariant()

$parts = @()
$sumLines = @()
$sumLines += "$fullHash  $($obb.Name)"
for ($i = 1; $i -le $partCount; $i++) {
    $partName = Get-PartName -Index $i -Digits $digits
    $outPath = Join-Path $outFull $partName
    if (-not (Test-Path -LiteralPath $outPath -PathType Leaf)) {
        throw "Falta la parte $partName en $outFull"
    }
    $offset = [int64]($i - 1) * $PartSize
    $expectedSize = [int64][Math]::Min($PartSize, $total - $offset)
    $actualSize = (Get-Item -LiteralPath $outPath).Length
    if ($actualSize -ne $expectedSize) {
        throw ("La parte {0} tiene {1} bytes y se esperaban {2}. Vuelve a generar las partes con -Force." -f $partName, $actualSize, $expectedSize)
    }

    Write-Host ("Hash parte {0}/{1}: {2}" -f $i, $partCount, $partName)
    $hash = (Get-FileHash -LiteralPath $outPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $url = "https://github.com/$GitHubUser/$GitHubRepo/releases/download/$Tag/$partName"

    $parts += [ordered]@{
        name   = $partName
        url    = $url
        size   = $expectedSize
        sha256 = $hash
    }
    $sumLines += "$hash  $partName"
}

$manifest = [ordered]@{
    version  = $Version
    fileName = $obb.Name
    size     = $total
    sha256   = $fullHash
    parts    = @($parts)
}

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$manifestPath = Join-Path $outFull "hexius_obb.json"
$sumsPath = Join-Path $outFull "SHA256SUMS.txt"
$jsonText = (($manifest | ConvertTo-Json -Depth 5) -replace "`r`n", "`n") + "`n"
[IO.File]::WriteAllText($manifestPath, $jsonText, $utf8NoBom)
[IO.File]::WriteAllText($sumsPath, (($sumLines -join "`n") + "`n"), $utf8NoBom)

Write-Host ""
Write-Host "Listo."
Write-Host "Manifiesto : $manifestPath"
Write-Host "SHA-256 OBB: $fullHash"
Write-Host "Sumas      : $sumsPath"
Write-Host ""
if ($GitHubUser -eq 'TU_USUARIO') {
    Write-Warning "Las URLs del manifiesto usan TU_USUARIO. Ejecuta de nuevo con -GitHubUser TU_USUARIO_REAL -ManifestOnly (y el mismo -Tag/-Version/-GitHubRepo) para poner tu usuario real."
}
Write-Host "Siguiente paso: crea el release '$Tag' en https://github.com/$GitHubUser/$GitHubRepo/releases/new"
Write-Host "y sube como assets el manifiesto y estas partes:"
for ($i = 1; $i -le $partCount; $i++) {
    Write-Host ("  - {0}" -f (Get-PartName -Index $i -Digits $digits))
}
Write-Host "  - hexius_obb.json"
