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

# Usuario sin privilegios (la imagen base ya trae "app" creado para esto).
USER app

COPY --from=build /app .

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "NexusCol.WebUI.dll"]
