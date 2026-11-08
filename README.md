# NexusCol

Sistema de citas para consultorios y centros de salud independientes en Colombia (odontología, psicología,
fisioterapia, nutrición, optometría, especialistas): la agenda de la consulta particular y de medicina prepagada,
que no compite con las apps de las EPS. Multi-institución (multi-tenant): cada consultorio ve solo lo suyo.

El personal agenda siempre; además, cada institución puede abrir la **agenda en línea** para que el paciente
elija servicio, día y hora libre desde su enlace público (ver sección Agenda en línea).

## Stack

- **.NET 10** (ASP.NET Core MVC) — arquitectura por capas: `Domain` / `Application` / `Infrastructure` / `WebUI`.
- **PostgreSQL** + Entity Framework Core (Code-First, filtro global multi-tenant).
- **ASP.NET Core Identity** — roles SuperAdmin / Admin / Operador (médico) / Cliente (paciente), validación de
  cédula/NIT con dígito de verificación real (algoritmo DIAN).
- **MailKit** — notificación por correo al agendar/reprogramar una cita.
- **Hangfire** (con storage en el mismo Postgres) — job periódico de recordatorio de cita.
- **Twilio** — recordatorio de cita por SMS y WhatsApp (opcional, ver sección de Recordatorios).
- **Claude (Anthropic)** — asistente virtual del widget de chat, con *tool use* (opcional, ver sección
  de Asistente virtual).
- **QuestPDF** + **ClosedXML** — reportes exportables a PDF/Excel.
- **FullCalendar.js** + **Chart.js** — calendario y dashboard.
- **xUnit** + **Testcontainers** — pruebas unitarias y de integración contra Postgres real.

## Funcionalidades

- Agenda en línea opcional por institución: el paciente agenda solo desde `/reservar/{slug}`, con las mismas
  reglas de horario y cruces que el personal — ver sección Agenda en línea.
- Agendamiento por personal: búsqueda de pacientes existentes o registro en el acto, con bloqueo automático
  de solapamiento de horarios por médico/servicio.
- Reprogramación de cita (staff), reutilizando la misma validación de solapamiento del agendamiento.
- Recordatorio automático de cita por correo, SMS y WhatsApp (Twilio), un número configurable de horas antes.
- Lista de espera por servicio: al cancelar una cita, se avisa por correo/SMS/WhatsApp a los primeros en la
  fila (FIFO) — el personal sigue siendo quien llama y agenda, ver sección de Lista de espera.
- Historia clínica básica: nota de evolución por consulta (motivo, diagnóstico CIE-10, tratamiento,
  observaciones) e historial completo por paciente — ver sección de Historia clínica.
- Afiliación a EPS/aseguradora: el paciente afiliado paga solo el copago en el checkout (el resto lo
  "cubre" la aseguradora, de forma simulada) — ver sección de Aseguradoras y EPS.
- Asistente virtual (chat con IA) por institución: servicios, disponibilidad de horarios y datos de
  contacto — ver sección de Asistente virtual.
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

## Recordatorio de citas (correo + SMS + WhatsApp)

Un job periódico (Hangfire, corre cada 15 min, storage en el mismo Postgres — sin infraestructura aparte)
manda un recordatorio de cita por correo, SMS y WhatsApp una cantidad configurable de horas antes
(`Recordatorios:HorasAntes`, 24h por defecto). Los tres canales son independientes: si falta configurar
alguno, o si uno falla, los demás igual se mandan — nunca bloquea el agendamiento ni entre sí.

- **Correo**: reutiliza la config de `Correo`/`Email` de arriba, no necesita nada adicional.
- **SMS y WhatsApp**: usan [Twilio](https://www.twilio.com/try-twilio) (cuenta gratis, sin tarjeta para
  probar). Sin `Twilio:AccountSid`/`AuthToken`, esos dos canales simplemente se omiten (queda en el log).

```bash
cd src/NexusCol.WebUI
dotnet user-secrets set "Twilio:AccountSid" "ACxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx"
dotnet user-secrets set "Twilio:AuthToken" "tu-auth-token"
dotnet user-secrets set "Twilio:SmsFromNumber" "+15017122661"        # número propio de Twilio, formato E.164
dotnet user-secrets set "Twilio:WhatsAppFromNumber" "+14155238886"   # número del WhatsApp Sandbox (dev)
```

Para WhatsApp en modo desarrollo, Twilio da un **sandbox** compartido y gratis (panel → Messaging → Try it
out → Send a WhatsApp message): cada paciente que quiera recibir el recordatorio debe mandarle una vez, por
WhatsApp, el código `join <palabra-clave>` que indique el panel — sin eso, Twilio rechaza el envío a ese
número. Para producción real hace falta un número de WhatsApp Business verificado ante Meta (puede ser un
número virtual de Twilio, no una SIM personal).

Con Docker, las mismas variables van en `.env` (`TWILIO_ACCOUNT_SID`, `TWILIO_AUTH_TOKEN`,
`TWILIO_SMS_FROM`, `TWILIO_WHATSAPP_FROM`, `RECORDATORIO_HORAS_ANTES`) — ver `.env.example`.

El panel de Hangfire (`/hangfire`, restringido a Admin/SuperAdmin) muestra las corridas del job
`recordatorios-citas`, útil para confirmar que corrió y ver errores puntuales por reserva.

## Agenda en línea (autoagendamiento del paciente)

Cada institución la activa o desactiva en **Configuración → Agenda en línea** (apagada por defecto; la demo
Clínica Vitalis la trae encendida). Ahí mismo aparece el enlace para compartir: `/reservar/{slug}`.

- El paciente elige servicio, día y hora en `/reservar/{slug}/Autoagendar`. Puede ver horarios sin sesión; para
  confirmar inicia sesión o se registra (con Habeas Data) y vuelve a la misma pantalla con lo que eligió.
- Solo se aceptan horarios que el sistema ofrecería en ese momento: dentro del horario de atención, alineados a la
  duración del servicio y libres. Un horario armado a mano (p. ej. 3 a. m.) se rechaza.
- Máximo 3 citas futuras pendientes por paciente y hasta 60 días hacia adelante.
- La consulta de horarios es anónima pero limitada a 60 peticiones por minuto por IP, y nunca expone datos de pacientes.
- Una cuenta de otra institución, o una cuenta del personal, no puede autoagendar aquí.
- El asistente virtual nunca agenda: si la agenda en línea está activa, remite al botón "Agendar mi cita".

## Lista de espera

Desde `Reservas/Agendar`, si no hay horarios disponibles para el servicio elegido aparece un botón
"Agregar a lista de espera" (con la opción de que el paciente solo pueda ese día puntual, o cualquier
día). El personal ve el panel completo en **Panel → Lista de espera**.

Cuando se cancela una reserva, `ReservaService` avisa automáticamente (correo + SMS + WhatsApp, mismos
canales e igual criterio best-effort que los recordatorios) a los primeros 3 pacientes en espera de ese
mismo servicio — por orden de llegada (FIFO), y solo a quienes esperan "cualquier día" o esperan justo el
día que se liberó. La notificación **no agenda nada sola**: el personal sigue siendo quien llama y agenda
desde `Reservas/Agendar`, como cualquier otra cita — así funciona el resto del sistema (ver nota en
`ReservasController`: el agendamiento lo hace la institución, no el paciente).

## Historia clínica

Cada cita **Confirmada** o **Completada** puede tener una nota de evolución clínica: motivo de consulta,
diagnóstico (código CIE-10 + descripción libre — se valida el formato del código, no contra un catálogo
completo de CIE-10, fuera de alcance de esta versión), tratamiento y observaciones. Es una nota por
reserva (no un campo libre reutilizable): al guardarla de nuevo se actualiza la misma, no se duplica.

- **Registrar/editar** (solo Admin/Operador): botón "Registrar"/"Editar" en el detalle de la cita, o desde
  el historial completo del paciente.
- **Historial completo de un paciente**: el personal puede ver el de cualquier paciente de su institución;
  el paciente solo puede ver el propio (`NotaClinicaController.Historial` valida esto — otro paciente
  intentando ver uno ajeno recibe `Forbid`, redirige a *Acceso denegado*).
- El campo `Reserva.Notas` original queda para observaciones administrativas del agendamiento (ej: "pidió
  turno por teléfono"), separado de la nota clínica real.

## Aseguradoras y EPS

**Importante:** esto es un ajuste de precio simulado en el checkout, no una integración real con ninguna
EPS — no hay autorización, glosa, factura electrónica DIAN por EPS, ni validación de derechos ante la
entidad. Sirve para modelar el copago, no para facturar contra una aseguradora real en producción.

- **Admin → Aseguradoras**: cada negocio administra su propia lista de EPS/aseguradoras aceptadas, con un
  `% de cobertura` (lo que la aseguradora "cubre" del precio del servicio; el resto es el copago).
- Al **registrar un paciente** (`Reservas/Agendar` → "Registrar paciente nuevo") se le puede asignar una
  aseguradora, número de afiliación y régimen (Contributivo/Subsidiado). Para un paciente ya registrado,
  el personal puede editar esto desde el detalle de cualquiera de sus citas ("Afiliación EPS").
- **Checkout**: si el paciente tiene una aseguradora activa asignada, `PagoService.CalcularResumenAsync`
  descuenta el `% de cobertura` del precio del servicio — el paciente paga solo el copago. El IVA (cuando
  aplica) se calcula sobre el copago, no sobre el precio de lista completo. Si la aseguradora se desactiva
  después, el paciente pasa a pagar el 100% en su próximo checkout (particular), sin tocar los pagos ya
  hechos — `Pago` guarda un snapshot de la aseguradora y el monto cubierto al momento de la transacción.

## Asistente virtual (chat con IA)

El botón flotante es un asistente real (Claude/Anthropic, con *tool use*), con acceso **solo a
información general** — nunca toca datos de pacientes ni de citas, por Habeas Data:

- **`buscar_servicios`** y **`consultar_horarios_disponibles`** — consultan el catálogo de servicios y
  la disponibilidad real (reutiliza `IReservaService.ObtenerHorariosDisponiblesAsync`), nunca inventa
  precios, duración ni horarios libres.
- **`informacion_institucion`** — teléfono, correo y horario comercial del tenant actual.
- El asistente **nunca agenda una cita** — el sistema entero está diseñado para que eso lo haga el
  personal (ver la nota en `ReservasController`); si lo consultan, indica cómo contactar a la
  institución para que lo agenden.
- Solo aparece cuando hay un tenant resuelto (la página pública `/reservar/{tenant}`, o cualquier
  página estando logueado) — nunca en páginas sin institución asociada (ej. el panel de SuperAdmin).

```bash
cd src/NexusCol.WebUI
dotnet user-secrets set "Anthropic:ApiKey" "sk-ant-..."
```

La key se consigue en [console.anthropic.com](https://console.anthropic.com) (API Keys → Create Key;
hay que agregar un método de pago, se cobra por uso). Con Docker, la misma variable va en `.env`
(`ANTHROPIC_API_KEY`) — ver `.env.example`. Sin configurarla, el chat sigue apareciendo pero responde
"todavía no está configurado" en vez de fallar.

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

**Sin Docker**, con un PostgreSQL local: crea un usuario solo para pruebas (nunca el de la app) con permiso para
crear bases, y apunta la variable `NEXUSCOL_TEST_CONNECTION` a él. Cada clase de test crea su propia base
temporal (`nexuscol_test_<guid>`), le aplica las migraciones y la borra al terminar.

```sql
CREATE USER nexuscol_test WITH PASSWORD 'una-clave' CREATEDB;
```

```powershell
$env:NEXUSCOL_TEST_CONNECTION = "Host=127.0.0.1;Port=5432;Database=postgres;Username=nexuscol_test;Password=una-clave"
dotnet test
```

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
