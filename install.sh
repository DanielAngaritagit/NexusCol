#!/usr/bin/env bash
# Instalador de un solo comando para NexusCol (Linux/macOS): deja el proyecto 100% funcional
# en http://localhost:8080, sin necesidad de instalar .NET ni PostgreSQL a mano.
#
# Verifica cada tecnología que hace falta para correr el proyecto en Docker (así funciona:
# .NET, ASP.NET Core y PostgreSQL corren TODOS dentro de los contenedores — en el equipo host
# solo hace falta Docker) e instala la que falte cuando es posible hacerlo sin intervención manual.
#
# Uso: ./install.sh

set -uo pipefail
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

paso()  { printf "\n\033[36m==> %s\033[0m\n" "$1"; }
ok()    { printf "    \033[32m%s\033[0m\n" "$1"; }
aviso() { printf "    \033[33m%s\033[0m\n" "$1"; }
error() { printf "    \033[31m%s\033[0m\n" "$1"; }

echo -e "\033[35m=== Instalador de NexusCol ===\033[0m"
echo "Verificando las tecnologías necesarias en el equipo (instala las que falten cuando se puede)..."

SO="$(uname -s)"

# ---------------------------------------------------------------------------
# 1. Docker instalado?
# ---------------------------------------------------------------------------
paso "Verificando Docker..."

if ! command -v docker >/dev/null 2>&1; then
    aviso "Docker no está instalado."

    if [ "$SO" = "Linux" ]; then
        aviso "Instalando con el script oficial de Docker (get.docker.com) — puede pedir tu contraseña de sudo..."
        if command -v curl >/dev/null 2>&1; then
            curl -fsSL https://get.docker.com | sudo sh
        elif command -v wget >/dev/null 2>&1; then
            wget -qO- https://get.docker.com | sudo sh
        else
            error "No encontré curl ni wget para descargar el instalador de Docker."
            aviso "Instalá curl o wget, o instalá Docker manualmente: https://docs.docker.com/engine/install/"
            exit 1
        fi

        if ! command -v docker >/dev/null 2>&1; then
            error "El instalador de Docker corrió pero el comando 'docker' sigue sin aparecer. Revisá la instalación manualmente."
            exit 1
        fi

        # El usuario actual necesita pertenecer al grupo "docker" para no tener que usar sudo en
        # cada comando; esto recién se aplica en una sesión nueva (no alcanza con este mismo script).
        if ! groups "$USER" 2>/dev/null | grep -qw docker; then
            aviso "Agregando tu usuario al grupo 'docker' (para no necesitar sudo)..."
            sudo usermod -aG docker "$USER" || true
            aviso "Cerrá sesión y volvé a entrar (o reiniciá la terminal) para que tome efecto, y volvé a correr './install.sh'."
            exit 0
        fi
    elif [ "$SO" = "Darwin" ]; then
        if command -v brew >/dev/null 2>&1; then
            aviso "Instalando Docker Desktop con Homebrew..."
            brew install --cask docker
            aviso "Abrí Docker Desktop desde Launchpad al menos una vez para terminar el setup inicial, y volvé a correr './install.sh'."
            exit 0
        else
            error "No tenés Homebrew instalado, así que no puedo instalar Docker Desktop solo."
            aviso "Descargalo desde https://www.docker.com/products/docker-desktop/ y volvé a correr este script."
            exit 1
        fi
    else
        error "Sistema operativo no reconocido ($SO). Instalá Docker manualmente: https://docs.docker.com/get-docker/"
        exit 1
    fi
fi
ok "Docker está instalado ($(docker --version))."

# ---------------------------------------------------------------------------
# 2. El motor de Docker responde?
# ---------------------------------------------------------------------------
paso "Verificando que el motor de Docker esté corriendo..."
if ! docker ps >/dev/null 2>&1; then
    if [ "$SO" = "Linux" ] && command -v systemctl >/dev/null 2>&1; then
        aviso "El motor de Docker no está corriendo. Iniciando el servicio (puede pedir tu contraseña de sudo)..."
        sudo systemctl start docker || true
        sleep 2
    fi

    if ! docker ps >/dev/null 2>&1; then
        error "Docker está instalado pero el motor no responde."
        if [ "$SO" = "Darwin" ]; then
            aviso "Abrí Docker Desktop y esperá a que termine de iniciar, y volvé a correr este script."
        else
            aviso "Probá: sudo systemctl start docker — y volvé a correr este script."
        fi
        exit 1
    fi
fi
ok "El motor de Docker responde."

# ---------------------------------------------------------------------------
# 3. Plugin "docker compose" disponible?
# ---------------------------------------------------------------------------
paso "Verificando el plugin docker compose..."
if ! docker compose version >/dev/null 2>&1; then
    error "Docker está instalado pero el plugin 'docker compose' no está disponible."
    if [ "$SO" = "Linux" ] && command -v apt-get >/dev/null 2>&1; then
        aviso "Probá: sudo apt-get install -y docker-compose-plugin — y volvé a correr este script."
    else
        aviso "Actualizá Docker a una versión reciente (lo trae incluido) y volvé a correr este script."
    fi
    exit 1
fi
ok "docker compose está disponible ($(docker compose version --short))."

# ---------------------------------------------------------------------------
# 4. Archivo .env
# ---------------------------------------------------------------------------
paso "Verificando configuración (.env)..."
ENV_PATH="$REPO_ROOT/.env"

if [ ! -f "$ENV_PATH" ]; then
    if command -v openssl >/dev/null 2>&1; then
        DB_PASSWORD=$(openssl rand -hex 16)
    else
        DB_PASSWORD=$(head -c 32 /dev/urandom | od -An -tx1 | tr -d ' \n')
    fi

    cat > "$ENV_PATH" <<EOF
POSTGRES_PASSWORD=$DB_PASSWORD

# Notificación por correo al agendar una cita (opcional). Sin estas variables la app funciona
# igual — el envío de correo simplemente queda logueado como error, nunca bloquea el agendamiento.
EMAIL_HOST=smtp.gmail.com
EMAIL_PORT=587
EMAIL_USERNAME=
EMAIL_PASSWORD=
EOF

    ok "Se generó .env con una contraseña de base de datos aleatoria."
    aviso "Las notificaciones por correo quedan desactivadas hasta que completes EMAIL_USERNAME/EMAIL_PASSWORD en .env (ver README)."
else
    ok ".env ya existe, se reutiliza tal cual está."
fi

# ---------------------------------------------------------------------------
# 5. Build + levantar
# ---------------------------------------------------------------------------
paso "Construyendo la imagen y levantando los contenedores (puede tardar unos minutos la primera vez)..."
cd "$REPO_ROOT"

if ! docker compose up --build -d; then
    # La causa más común acá: Postgres todavía está en recuperación (ej: un volumen que quedó de
    # un apagado abrupto) y el healthcheck no llegó a tiempo. La imagen ya se construyó igual, así
    # que un segundo "up" (sin --build) suele alcanzar con la base ya recuperada.
    aviso "El primer intento falló (probablemente Postgres seguía inicializando). Reintentando..."
    sleep 5
    if ! docker compose up -d; then
        error "docker compose devolvió un error incluso en el reintento. Revisá los logs con: docker compose logs"
        exit 1
    fi
fi
ok "Contenedores levantados."

# ---------------------------------------------------------------------------
# 6. Esperar a que la app responda
# ---------------------------------------------------------------------------
paso "Esperando a que la aplicación responda en http://localhost:8080 ..."
APP_LISTA=0
for _ in $(seq 1 40); do
    if curl -sf -o /dev/null http://localhost:8080; then
        APP_LISTA=1
        break
    fi
    sleep 3
done

if [ "$APP_LISTA" -ne 1 ]; then
    error "La app no respondió a tiempo. Revisá los logs con: docker compose logs webui"
    exit 1
fi

cat <<'EOF'

=== NexusCol está corriendo en http://localhost:8080 ===

Credenciales de prueba (seed):
  Admin:              admin@clinicavitalis.co / Admin#2026!
  Operador (médico):  operador@clinicavitalis.co / Operador#2026!
  Paciente:           paciente@ejemplo.co / Cliente#2026!
  SuperAdmin:         superadmin@nexuscol.co / SuperAdmin#2026!

Para bajar todo: docker compose down
Para ver logs:   docker compose logs -f webui

EOF

if command -v xdg-open >/dev/null 2>&1; then
    xdg-open "http://localhost:8080" >/dev/null 2>&1 &
elif command -v open >/dev/null 2>&1; then
    open "http://localhost:8080"
fi
