#!/usr/bin/env bash
# Instalador de un solo comando para NexusCol (Linux/macOS): deja el proyecto 100% funcional
# en http://localhost:8080, sin necesidad de instalar .NET ni PostgreSQL a mano.
#
# Requiere Docker + Docker Compose ya instalados (Docker Desktop en macOS, Docker Engine en Linux).
# Uso: ./install.sh

set -euo pipefail
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

paso()  { printf "\n\033[36m==> %s\033[0m\n" "$1"; }
ok()    { printf "    \033[32m%s\033[0m\n" "$1"; }
aviso() { printf "    \033[33m%s\033[0m\n" "$1"; }
error() { printf "    \033[31m%s\033[0m\n" "$1"; }

echo -e "\033[35m=== Instalador de NexusCol ===\033[0m"

# ---------------------------------------------------------------------------
# 1. Docker instalado y corriendo?
# ---------------------------------------------------------------------------
paso "Verificando Docker..."
if ! command -v docker >/dev/null 2>&1; then
    error "Docker no está instalado."
    aviso "Instalalo desde https://docs.docker.com/get-docker/ (Linux: Docker Engine · macOS: Docker Desktop) y volvé a correr este script."
    exit 1
fi
ok "Docker está instalado ($(docker --version))."

if ! docker ps >/dev/null 2>&1; then
    error "Docker está instalado pero el motor no responde (¿está corriendo el servicio/Docker Desktop?)."
    aviso "En Linux probá: sudo systemctl start docker — en macOS, abrí Docker Desktop."
    exit 1
fi
ok "El motor de Docker responde."

# ---------------------------------------------------------------------------
# 2. Archivo .env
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
# 3. Build + levantar
# ---------------------------------------------------------------------------
paso "Construyendo la imagen y levantando los contenedores (puede tardar unos minutos la primera vez)..."
cd "$REPO_ROOT"
docker compose up --build -d
ok "Contenedores levantados."

# ---------------------------------------------------------------------------
# 4. Esperar a que la app responda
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
