#Requires -Version 5.1
<#
.SYNOPSIS
    Instalador de un solo comando para NexusCol: deja el proyecto 100% funcional en
    http://localhost:8080, sin necesidad de instalar .NET, PostgreSQL ni nada más a mano.

.DESCRIPTION
    Verifica, en orden, cada tecnología que hace falta para correr el proyecto en Docker
    (así funciona el proyecto: .NET, ASP.NET Core y PostgreSQL corren TODOS dentro de los
    contenedores — en el equipo host solo hace falta Docker) e instala la que falte:

    1. winget (gestor de paquetes de Windows) — hace falta para instalar lo demás solo.
    2. WSL2 — backend obligatorio de Docker Desktop en Windows. Si falta, se instala PRIMERO,
       porque instalar Docker sin esto ya instalado suele terminar pidiendo un reinicio igual.
    3. Docker Desktop — se instala con winget si no está.
    4. Motor de Docker corriendo — si Docker Desktop está instalado pero apagado, lo abre y
       espera a que el motor responda.
    5. Plugin "docker compose" — se verifica por separado del cliente docker (versiones viejas
       no lo traen incluido).

    Con todo eso verificado: genera un archivo .env con una contraseña de base de datos
    aleatoria si no existe uno, construye la imagen, levanta la app + PostgreSQL, espera a que
    la app responda, y abre el navegador con las credenciales de prueba.

    Nota sobre reinicios: instalar WSL2 (o Docker Desktop, la primera vez) puede dejar a Windows
    pidiendo un reinicio antes de que el motor de Docker pueda arrancar. El script lo detecta y
    para ahí mismo con instrucciones claras — nunca reinicia la PC por su cuenta.

.EXAMPLE
    .\install.ps1
#>

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot

function Write-Paso($texto) { Write-Host "`n==> $texto" -ForegroundColor Cyan }
function Write-Ok($texto) { Write-Host "    $texto" -ForegroundColor Green }
function Write-Aviso($texto) { Write-Host "    $texto" -ForegroundColor Yellow }
function Write-ErrorFatal($texto) { Write-Host "    $texto" -ForegroundColor Red }

function Test-ReinicioPendiente {
    (Test-Path "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending") -or
    (Test-Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")
}

function Exit-PidiendoReinicio($motivo) {
    Write-Host ""
    Write-ErrorFatal "Windows quedó pidiendo un reinicio ($motivo) antes de poder seguir."
    Write-Aviso "Reiniciá la PC y volvé a correr '.\install.ps1' — retoma solo desde donde quedó, no hay que repetir nada a mano."
    exit 2
}

# docker.exe es un ejecutable nativo: hay que leer $LASTEXITCODE, no envolverlo en try/catch
# (un try/catch sin chequear el código de salida da falsos positivos: el motor "responde"
# cuando en realidad está caído). Importante: NO redirigir el stream de error (nada de "*>" ni
# "2>&1") — en Windows PowerShell 5.1 eso convierte el stderr del proceso nativo en un error
# terminante que corta todo el script pese a $ErrorActionPreference, incluso dentro de un
# try/catch. Solo se redirige stdout (con Out-Null); el stderr, si lo hay, se deja fluir normal.
function Test-DockerFunciona {
    docker ps | Out-Null
    return ($LASTEXITCODE -eq 0)
}

Write-Host "=== Instalador de NexusCol ===" -ForegroundColor Magenta
Write-Host "Verificando las tecnologías necesarias en el equipo (instala las que falten)..." -ForegroundColor DarkGray

# ---------------------------------------------------------------------------
# 1. winget disponible? (lo necesitamos para poder instalar lo demás solos)
# ---------------------------------------------------------------------------
$tieneWinget = [bool](Get-Command winget -ErrorAction SilentlyContinue)

# ---------------------------------------------------------------------------
# 2. WSL2 — prerrequisito de Docker Desktop en Windows. Se revisa ANTES que Docker:
#    instalar Docker sin WSL2 ya presente casi siempre termina pidiendo reiniciar igual.
# ---------------------------------------------------------------------------
Write-Paso "Verificando WSL2..."
# Igual que con docker.exe: nada de "2>&1" sobre un ejecutable nativo en Windows PowerShell 5.1
# (ver el comentario en Test-DockerFunciona) — solo se redirige stdout, y se lee $LASTEXITCODE.
wsl --status | Out-Null
$wslInstalado = ($LASTEXITCODE -eq 0)

if (-not $wslInstalado) {
    Write-Aviso "WSL2 no está instalado. Instalándolo (vas a ver un cartel de permisos de administrador — aprobalo)..."
    Start-Process wsl.exe -ArgumentList "--install", "--no-distribution" -Verb RunAs -Wait

    if (Test-ReinicioPendiente) {
        Exit-PidiendoReinicio "instalar WSL2"
    }

    # Algunos equipos no marcan el flag de reinicio pero el subsistema no queda operativo
    # hasta reiniciar igual. Verificamos una vez más antes de seguir.
    wsl --status | Out-Null
    if ($LASTEXITCODE -ne 0) { Exit-PidiendoReinicio "activar WSL2" }
}
Write-Ok "WSL2 está listo."

# ---------------------------------------------------------------------------
# 3. Docker Desktop instalado?
# ---------------------------------------------------------------------------
Write-Paso "Verificando Docker..."
$dockerCmd = Get-Command docker -ErrorAction SilentlyContinue

if (-not $dockerCmd) {
    Write-Aviso "Docker no está instalado."

    if (-not $tieneWinget) {
        Write-ErrorFatal "No encontré winget (gestor de paquetes de Windows), así que no puedo instalar Docker solo."
        Write-Aviso "Actualizá 'Instalador de aplicaciones' desde la Microsoft Store, o instalá Docker Desktop manualmente desde https://www.docker.com/products/docker-desktop/ y volvé a correr este script."
        exit 1
    }

    Write-Aviso "Instalando Docker Desktop con winget (vas a ver otro cartel de permisos de administrador — aprobalo)..."
    winget install --id Docker.DockerDesktop --silent --accept-package-agreements --accept-source-agreements

    if (Test-ReinicioPendiente) {
        Exit-PidiendoReinicio "instalar Docker Desktop"
    }

    Write-Aviso "Docker Desktop se instaló. Volvé a correr '.\install.ps1' para continuar (necesita abrir una terminal nueva para detectarlo en el PATH)."
    exit 0
}
Write-Ok "Docker está instalado ($(docker --version))."

# ---------------------------------------------------------------------------
# 4. El motor de Docker responde?
# ---------------------------------------------------------------------------
Write-Paso "Verificando que el motor de Docker esté corriendo..."
$motorListo = Test-DockerFunciona

if (-not $motorListo) {
    Write-Aviso "Docker Desktop no está corriendo (o el motor todavía no respondió). Iniciándolo..."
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
        if (Test-DockerFunciona) { $motorListo = $true; break }
    }
    Write-Host ""

    if (-not $motorListo) {
        if (Test-ReinicioPendiente) {
            Exit-PidiendoReinicio "terminar de activar Docker/WSL2"
        }
        Write-ErrorFatal "Docker no pudo iniciar el motor a tiempo. Revisá Docker Desktop manualmente y volvé a correr este script."
        exit 1
    }
}
Write-Ok "El motor de Docker responde."

# ---------------------------------------------------------------------------
# 5. Plugin "docker compose" disponible? (el cliente docker puede existir sin él en versiones viejas)
# ---------------------------------------------------------------------------
Write-Paso "Verificando el plugin docker compose..."
$composeVersion = docker compose version --short
if ($LASTEXITCODE -ne 0) {
    Write-ErrorFatal "Docker está instalado pero el plugin 'docker compose' no está disponible."
    Write-Aviso "Actualizá Docker Desktop a una versión reciente (lo trae incluido) desde https://www.docker.com/products/docker-desktop/ y volvé a correr este script."
    exit 1
}
Write-Ok "docker compose está disponible ($composeVersion)."

# ---------------------------------------------------------------------------
# 6. Archivo .env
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
# 7. Build + levantar
# ---------------------------------------------------------------------------
Write-Paso "Construyendo la imagen y levantando los contenedores (puede tardar unos minutos la primera vez)..."
Push-Location $repoRoot
try {
    docker compose up --build -d
    $upOk = ($LASTEXITCODE -eq 0)

    if (-not $upOk) {
        # La causa más común acá: Postgres todavía está en recuperación (ej: un volumen que quedó de
        # un apagado abrupto) y el healthcheck no llegó a tiempo. La imagen ya se construyó igual, así
        # que un segundo "up" (sin --build) suele alcanzar con la base ya recuperada.
        Write-Aviso "El primer intento falló (probablemente Postgres seguía inicializando). Reintentando..."
        Start-Sleep -Seconds 5
        docker compose up -d
        $upOk = ($LASTEXITCODE -eq 0)
    }

    if (-not $upOk) {
        throw "docker compose devolvió un error incluso en el reintento."
    }
} finally {
    Pop-Location
}
Write-Ok "Contenedores levantados."

# ---------------------------------------------------------------------------
# 8. Esperar a que la app responda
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
