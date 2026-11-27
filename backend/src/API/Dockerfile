FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY SprintForge.sln ./
COPY src/Domain/SprintForge.Domain.csproj src/Domain/
COPY src/Application/SprintForge.Application.csproj src/Application/
COPY src/Infrastructure/SprintForge.Infrastructure.csproj src/Infrastructure/
COPY src/API/SprintForge.API.csproj src/API/

RUN dotnet restore src/API/SprintForge.API.csproj

COPY src/ src/
RUN dotnet publish src/API/SprintForge.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=15s --retries=5 \
  CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "SprintForge.API.dll"]
