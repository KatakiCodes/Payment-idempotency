# Build stage
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copiar csproj e restaurar dependencias
COPY ["Backend.csproj", "./"]
RUN dotnet restore "Backend.csproj"

# Copiar todo o codigo e compilar em modo Release
COPY . .
RUN dotnet publish "Backend.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

# Criar pasta dedicada para o banco SQLite com permissoes de escrita
RUN mkdir -p /app/data

COPY --from=build /app/publish .

EXPOSE 5182
ENV ASPNETCORE_URLS=http://+:5182
ENV ASPNETCORE_ENVIRONMENT=Development

ENTRYPOINT ["dotnet", "Backend.dll"]
