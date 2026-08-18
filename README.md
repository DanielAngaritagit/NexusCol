# NexusCol

Sistema multi-tenant de agendamiento de citas médicas para IPS, consultorios y centros de salud en Colombia.
El agendamiento lo gestiona el personal de la institución (no el paciente) — así funciona en la práctica el
sistema de salud colombiano.

## Stack

- **.NET 10** (ASP.NET Core MVC) — arquitectura por capas: `Domain` / `Application` / `Infrastructure` / `WebUI`.
- **PostgreSQL** + Entity Framework Core (Code-First, filtro global multi-tenant).
- **ASP.NET Core Identity** — roles SuperAdmin / Admin / Operador (médico) / Cliente (paciente), validación de
  cédula/NIT con dígito de verificación real (algoritmo DIAN).
- **MailKit** — notificación por correo al agendar una cita.
- **QuestPDF** + **ClosedXML** — reportes exportables a PDF/Excel.
- **FullCalendar.js** + **Chart.js** — calendario y dashboard.
- **xUnit** + **Testcontainers** — pruebas unitarias y de integración contra Postgres real.

## Funcionalidades

- Agendamiento por personal: búsqueda de pacientes existentes o registro en el acto, con bloqueo automático
  de solapamiento de horarios por médico/servicio.
- Horario comercial y días laborales configurables por institución.
- Checkout simulado estilo Epayco/Wompi (Pendiente → Aprobado/Rechazado) con webhook firmado (HMAC).
- Consentimiento y auditoría de Habeas Data (Ley 1581 de 2012) en cada registro/pago.
- Dashboard con métricas del mes y reportes PDF/Excel filtrables por fecha.
- Panel de plataforma (SuperAdmin) para dar de alta nuevas instituciones.

## Instalación con un solo comando

No hace falta instalar .NET ni PostgreSQL a mano — el proyecto corre 100% dentro de contenedores, así que lo
único que hace falta en el equipo es Docker, y el instalador lo verifica (e instala lo que falte) solo:

- **Windows**: winget → WSL2 (prerrequisito real de Docker Desktop, se instala primero si falta) → Docker
  Desktop → motor de Docker corriendo → plugin `docker compose`.
- **Linux**: Docker Engine (vía el script oficial `get.docker.com`) → servicio corriendo → plugin `docker compose`.
- **macOS**: Docker Desktop (vía Homebrew si está disponible).

Con todo eso verificado: genera `.env` con una contraseña aleatoria si no existe, construye la imagen, levanta
la app + PostgreSQL, espera a que responda (con un reintento automático si Postgres tarda en recuperarse de
un apagado abrupto), y abre el navegador.

**Windows (PowerShell):**
```powershell
.\install.ps1
```

**Linux / macOS:**
```bash
./install.sh
```

Si el equipo necesita un reinicio de Windows a mitad de camino (típico al instalar WSL2 por primera vez), el
script lo detecta, avisa claramente, y nunca reinicia por su cuenta — reiniciás vos y volvés a correrlo; retoma
solo desde donde quedó.

Verificado de punta a punta en una máquina limpia (build, migraciones, seed, login) — ver el historial de
commits para el detalle de qué se probó.

## Correr con Docker manualmente

```bash
cp .env.example .env   # completá POSTGRES_PASSWORD y, si querés notificaciones, las variables EMAIL_*
docker compose up --build
```

La app queda disponible en `http://localhost:8080`. La primera vez que arranca, aplica las migraciones y
siembra datos de prueba automáticamente (ver credenciales más abajo).

## Correr en local (sin Docker)

Requiere el SDK de .NET 10 y una instancia de PostgreSQL accesible.

```bash
cd src/NexusCol.WebUI
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=nexuscol_db;Username=tu_usuario;Password=tu_password"
dotnet user-secrets set "Email:Password" "tu-contraseña-de-aplicación-de-gmail"  # opcional
dotnet run
```

## Pruebas

```bash
dotnet test
```

Incluye:
- **Pruebas unitarias** (validación de NIT/CC, solapamiento de horarios) — no requieren nada externo.
- **Pruebas de integración** (`tests/NexusCol.Tests/Integration`) — levantan un contenedor Postgres real vía
  Testcontainers para probar el filtro global multi-tenant y la creación de reservas contra SQL real, no un
  fake en memoria. **Requieren Docker corriendo**; si no está disponible, fallan con un mensaje claro
  (`Docker is either not running or misconfigured`) sin afectar las pruebas unitarias.

## Credenciales de prueba (seed)

| Rol | Correo | Contraseña |
|---|---|---|
| Admin | `admin@clinicavitalis.co` | `Admin#2026!` |
| Operador (médico) | `operador@clinicavitalis.co` | `Operador#2026!` |
| Cliente (paciente) | `paciente@ejemplo.co` | `Cliente#2026!` |
| SuperAdmin | `superadmin@nexuscol.co` | `SuperAdmin#2026!` |

Tenant de demo: **Clínica Vitalis** — `/reservar/clinica-vitalis`.

## Estructura

```
src/
  NexusCol.Domain/          entidades, enums — sin dependencias externas
  NexusCol.Application/     DTOs, interfaces de servicios, validaciones y reglas de negocio puras
  NexusCol.Infrastructure/  EF Core, Identity, servicios (reservas, pagos, reportes, correo)
  NexusCol.WebUI/           controladores MVC, vistas Razor, Program.cs
tests/
  NexusCol.Tests/           pruebas unitarias + Integration/ (Testcontainers)
```
