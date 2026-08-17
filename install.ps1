#Requires -Version 5.1
<#
.SYNOPSIS
    Instalador de un solo comando para NexusCol: deja el proyecto 100% funcional en
    http://localhost:8080, sin necesidad de instalar .NET, PostgreSQL ni nada más a mano.

.DESCRIPTION
    - Verifica que Docker esté instalado; si no, lo instala con winget (requiere permisos
      de administrador — Windows puede pedir un reinicio la primera vez, por WSL2).
    - Genera un archivo .env con una contraseña de base de datos aleatoria si no existe uno.
    - Construye la imagen y levanta la app + PostgreSQL con docker compose.
    - Espera a que la aplicación responda antes de darla por lista.
    - Abre el navegador y muestra las credenciales de prueba (seed).

.EXAMPLE
    .\install.ps1
#>

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot

function Write-Paso($texto) { Write-Host "`n==> $texto" -ForegroundColor Cyan }
function Write-Ok($texto) { Write-Host "    $texto" -ForegroundColor Green }
function Write-Aviso($texto) { Write-Host "    $texto" -ForegroundColor Yellow }
function Write-ErrorFatal($texto) { Write-Host "    $texto" -ForegroundColor Red }

Write-Host "=== Instalador de NexusCol ===" -ForegroundColor Magenta

# ---------------------------------------------------------------------------
# 1. Docker instalado?
# ---------------------------------------------------------------------------
Write-Paso "Verificando Docker..."
$dockerCmd = Get-Command docker -ErrorAction SilentlyContinue

if (-not $dockerCmd) {
    Write-Aviso "Docker no está instalado. Instalando Docker Desktop con winget (vas a ver un cartel de permisos de administrador — aprobalo)..."

    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        Write-ErrorFatal "No encontré winget. Instalá Docker Desktop manualmente desde https://www.docker.com/products/docker-desktop/ y volvé a correr este script."
        exit 1
    }

    winget install --id Docker.DockerDesktop --silent --accept-package-agreements --accept-source-agreements

    Write-Aviso "Docker Desktop se instaló. En Windows necesita WSL2 como backend."
    Write-Aviso "Si Windows te pide reiniciar (típico la primera vez), reiniciá y volvé a correr '.\install.ps1' — el script retoma solo desde donde quedó."
    exit 0
}
Write-Ok "Docker está instalado ($(docker --version))."

# ---------------------------------------------------------------------------
# 2. El motor de Docker responde?
# ---------------------------------------------------------------------------
Write-Paso "Verificando que el motor de Docker esté corriendo..."
$motorListo = $false
try {
    docker ps | Out-Null
    $motorListo = $true
} catch { }

if (-not $motorListo) {
    Write-Aviso "Docker Desktop no está corriendo. Iniciándolo..."
    $dockerExe = "C:\Program Files\Docker\Docker\Docker Desktop.exe"
    if (Test-Path $dockerExe) {
        Start-Process $dockerExe
    } else {
        Write-ErrorFatal "No encontré Docker Desktop instalado en la ruta esperada. Abrilo manualmente y volvé a correr este script."
        exit 1
    }

    Write-Host "    Esperando a que el motor levante" -NoNewline -ForegroundColor Yellow
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep -Seconds 3
        Write-Host "." -NoNewline -ForegroundColor Yellow
        try { docker ps | Out-Null; $motorListo = $true; break } catch { }
    }
    Write-Host ""

    if (-not $motorListo) {
        Write-ErrorFatal "Docker no pudo iniciar el motor a tiempo (puede necesitar un reinicio de Windows si WSL2 quedó a mitad de instalar). Revisá Docker Desktop manualmente y volvé a correr este script."
        exit 1
    }
}
Write-Ok "El motor de Docker responde."

# ---------------------------------------------------------------------------
# 3. Archivo .env
# ---------------------------------------------------------------------------
Write-Paso "Verificando configuración (.env)..."
$envPath = Join-Path $repoRoot ".env"

if (-not (Test-Path $envPath)) {
    $dbPassword = -join ((1..24) | ForEach-Object { "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"[(Get-Random -Maximum 62)] })
    $envContenido = @"
POSTGRES_PASSWORD=$dbPassword

# Notificacion por correo al agendar una cita (opcional). Sin estas variables la app funciona
# igual - el envio de correo simplemente queda logueado como error, nunca bloquea el agendamiento.
EMAIL_HOST=smtp.gmail.com
EMAIL_PORT=587
EMAIL_USERNAME=
EMAIL_PASSWORD=
"@
    # Sin BOM a propósito: algunos parsers de .env (docker compose incluido, según versión) pueden
    # arrastrar los 3 bytes del BOM dentro del nombre de la primera variable.
    [System.IO.File]::WriteAllText($envPath, $envContenido, (New-Object System.Text.UTF8Encoding $false))

    Write-Ok "Se generó .env con una contraseña de base de datos aleatoria."
    Write-Aviso "Las notificaciones por correo quedan desactivadas hasta que completes EMAIL_USERNAME/EMAIL_PASSWORD en .env (ver README)."
} else {
    Write-Ok ".env ya existe, se reutiliza tal cual está."
}

# ---------------------------------------------------------------------------
# 4. Build + levantar
# ---------------------------------------------------------------------------
Write-Paso "Construyendo la imagen y levantando los contenedores (puede tardar unos minutos la primera vez)..."
Push-Location $repoRoot
try {
    docker compose up --build -d
    if ($LASTEXITCODE -ne 0) {
        throw "docker compose devolvió un error."
    }
} finally {
    Pop-Location
}
Write-Ok "Contenedores levantados."

# ---------------------------------------------------------------------------
# 5. Esperar a que la app responda
# ---------------------------------------------------------------------------
Write-Paso "Esperando a que la aplicación responda en http://localhost:8080 ..."
$appLista = $false
for ($i = 0; $i -lt 40; $i++) {
    try {
        $resp = Invoke-WebRequest -Uri "http://localhost:8080" -UseBasicParsing -TimeoutSec 3
        if ($resp.StatusCode -eq 200) { $appLista = $true; break }
    } catch { }
    Start-Sleep -Seconds 3
}

if (-not $appLista) {
    Write-ErrorFatal "La app no respondió a tiempo. Revisá los logs con: docker compose logs webui"
    exit 1
}

Write-Host ""
Write-Host "=== NexusCol está corriendo en http://localhost:8080 ===" -ForegroundColor Green
Write-Host ""
Write-Host "Credenciales de prueba (seed):" -ForegroundColor Cyan
Write-Host "  Admin:              admin@clinicavitalis.co / Admin#2026!"
Write-Host "  Operador (médico):  operador@clinicavitalis.co / Operador#2026!"
Write-Host "  Paciente:           paciente@ejemplo.co / Cliente#2026!"
Write-Host "  SuperAdmin:         superadmin@nexuscol.co / SuperAdmin#2026!"
Write-Host ""
Write-Host "Para bajar todo: docker compose down" -ForegroundColor DarkGray
Write-Host "Para ver logs:   docker compose logs -f webui" -ForegroundColor DarkGray
Write-Host ""

Start-Process "http://localhost:8080"
