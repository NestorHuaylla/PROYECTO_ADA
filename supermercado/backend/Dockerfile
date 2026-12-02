# Etapa 1: Compilación con el SDK de .NET 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copiar primero solo los .csproj para aprovechar la caché de capas de Docker
COPY src/SupermercadoSCM.Domain/SupermercadoSCM.Domain.csproj src/SupermercadoSCM.Domain/
COPY src/SupermercadoSCM.Algorithms/SupermercadoSCM.Algorithms.csproj src/SupermercadoSCM.Algorithms/
COPY src/SupermercadoSCM.Application/SupermercadoSCM.Application.csproj src/SupermercadoSCM.Application/
COPY src/SupermercadoSCM.Infrastructure/SupermercadoSCM.Infrastructure.csproj src/SupermercadoSCM.Infrastructure/
COPY src/SupermercadoSCM.Api/SupermercadoSCM.Api.csproj src/SupermercadoSCM.Api/

RUN dotnet restore src/SupermercadoSCM.Api/SupermercadoSCM.Api.csproj

# Copiar el resto del código fuente y publicar en Release
COPY src/ src/
RUN dotnet publish src/SupermercadoSCM.Api/SupermercadoSCM.Api.csproj -c Release -o /app/publish --no-restore

# Etapa 2: Imagen ligera de ejecución (Runtime)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:5000
EXPOSE 5000

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SupermercadoSCM.Api.dll"]