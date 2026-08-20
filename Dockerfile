# syntax=docker/dockerfile:1

# ---- Etapa de build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copiamos primero solo los .csproj para aprovechar el cache de capas de Docker:
# mientras no cambien las dependencias, "dotnet restore" no se vuelve a ejecutar
# aunque cambie el código fuente.
COPY NexusCol.slnx ./
COPY src/NexusCol.Domain/*.csproj src/NexusCol.Domain/
COPY src/NexusCol.Application/*.csproj src/NexusCol.Application/
COPY src/NexusCol.Infrastructure/*.csproj src/NexusCol.Infrastructure/
COPY src/NexusCol.WebUI/*.csproj src/NexusCol.WebUI/
RUN dotnet restore src/NexusCol.WebUI/NexusCol.WebUI.csproj

COPY src/ src/
RUN dotnet publish src/NexusCol.WebUI/NexusCol.WebUI.csproj -c Release -o /app --no-restore

# ---- Etapa final (runtime) ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# QuestPDF (reportes en PDF) usa SkiaSharp por debajo, que necesita estas librerías nativas del
# sistema — sin ellas, generar un PDF aborta el proceso a nivel nativo (SIGABRT) en vez de lanzar
# una excepción .NET manejable, porque la imagen base no las trae por defecto.
RUN apt-get update && apt-get install -y --no-install-recommends \
    libfontconfig1 \
    libfreetype6 \
    && rm -rf /var/lib/apt/lists/*

# Usuario sin privilegios (la imagen base ya trae "app" creado para esto).
USER app

COPY --from=build /app .

EXPOSE 8080
# docker compose (local) no define PORT, así que cae al 8080 de siempre. Render (y hosts
# similares) sí inyectan PORT en tiempo de ejecución — Kestrel tiene que escuchar ahí.
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} dotnet NexusCol.WebUI.dll"]
