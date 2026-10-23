# 1. FÁZE: Sestavení aplikace v SDK image
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Kopírování souborů projektů pro efektivní využití Docker cache vrstev
COPY ["src/Drevenka.Core/Drevenka.Core.csproj", "src/Drevenka.Core/"]
COPY ["src/Drevenka.Infrastructure/Drevenka.Infrastructure.csproj", "src/Drevenka.Infrastructure/"]
COPY ["src/Drevenka.Api/Drevenka.Api.csproj", "src/Drevenka.Api/"]

# Obnovení NuGet závislostí
RUN dotnet restore "src/Drevenka.Api/Drevenka.Api.csproj"

# Kopírování zbývajícího zdrojového kódu
COPY src/ src/

# Publikování optimalizovaného Release sestavení
WORKDIR "/src/src/Drevenka.Api"
RUN dotnet publish "Drevenka.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# 2. FÁZE: Běhové prostředí (štíhlý ASP.NET runtime image)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

EXPOSE 5000
ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Development

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Drevenka.Api.dll"]
