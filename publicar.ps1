<#
  Publica una versión de EoloPrinter:
    1. Compila el EXE (un solo archivo) con la versión de EoloPrinter.csproj. Requiere el .NET 8 Desktop Runtime en la PC,
       igual que las versiones 1.x: con todo incluido el ZIP pesa 61 MB y Supabase Storage admite 50 MB por archivo.
    2. Lo empaqueta en dist\EoloPrinter-<versión>.zip.
    3. Sube el ZIP y version.json al bucket público `sitio` de Supabase Storage (carpeta eoloprinter/).
  La API (GET /api/v1/eoloprinter/version) lee ese version.json: los programas instalados ven la versión nueva
  al abrirse, sin desplegar nada más.

  Uso:  .\publicar.ps1 -EnvFile C:\ruta\apps\api\.env.prod [-EnvFile otro.env] [-Notas "Qué cambió"]
        .\publicar.ps1                      (solo compila y empaqueta)
  Cada archivo .env debe traer SUPABASE_URL y SUPABASE_SECRET_KEY. Antes de publicar, sube <Version> en el .csproj.
#>
param(
  [string[]]$EnvFile = @(),
  [string]$Notas = ""
)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$version = ([xml](Get-Content EoloPrinter.csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "EoloPrinter.csproj no tiene <Version>." }
Write-Host "EoloPrinter v$version"

dotnet publish EoloPrinter.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist\publish --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Falló la compilación." }

New-Item -ItemType Directory -Force dist | Out-Null
$zipName = "EoloPrinter-$version.zip"
$zip = Join-Path $PSScriptRoot "dist\$zipName"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path dist\publish\EoloPrinter.exe -DestinationPath $zip -CompressionLevel Optimal
Write-Host ("ZIP: {0} ({1:N1} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))

$manifest = Join-Path $PSScriptRoot "dist\version.json"
$json = [ordered]@{ version = "$version"; archivo = $zipName; notas = $Notas; publicado = (Get-Date).ToUniversalTime().ToString("o") } | ConvertTo-Json
[IO.File]::WriteAllText($manifest, $json, (New-Object Text.UTF8Encoding $false))

foreach ($file in $EnvFile) {
  $vars = @{}
  Get-Content $file | Where-Object { $_ -match '^([A-Z_]+)=(.*)$' } | ForEach-Object { $vars[$Matches[1]] = $Matches[2].Trim() }
  $url = $vars["SUPABASE_URL"]; $key = $vars["SUPABASE_SECRET_KEY"]
  if (-not $url -or -not $key) { throw "$file no trae SUPABASE_URL y SUPABASE_SECRET_KEY." }
  $headers = @{ Authorization = "Bearer $key"; apikey = $key; "x-upsert" = "true" }
  # Primero el ZIP y al final el manifiesto: nadie ve la versión nueva antes de que exista su descarga.
  Invoke-RestMethod -Method Post -Uri "$url/storage/v1/object/sitio/eoloprinter/$zipName" -Headers ($headers + @{ "cache-control" = "max-age=31536000" }) -ContentType "application/zip" -InFile $zip | Out-Null
  Invoke-RestMethod -Method Post -Uri "$url/storage/v1/object/sitio/eoloprinter/version.json" -Headers ($headers + @{ "cache-control" = "max-age=60" }) -ContentType "application/json" -InFile $manifest | Out-Null
  Write-Host "Publicado en $url/storage/v1/object/public/sitio/eoloprinter/$zipName"
}
