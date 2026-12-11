# ===== 1. Compilar =====
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero solo el .csproj: si no cambian los paquetes, Docker reutiliza el restore
COPY Quizly.Api/Quizly.Api.csproj Quizly.Api/
RUN dotnet restore Quizly.Api/Quizly.Api.csproj

# Después, el resto del código
COPY Quizly.Api/ Quizly.Api/
RUN dotnet publish Quizly.Api/Quizly.Api.csproj -c Release -o /app/publish --no-restore

# ===== 2. Ejecutar =====
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# La imagen de .NET escucha en el puerto 8080 y trae un usuario sin permisos de administrador
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "Quizly.Api.dll"]