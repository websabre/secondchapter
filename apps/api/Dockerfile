# Build context: repository root (the admin app shares projects with the API).
#   docker build -f apps/api/Dockerfile -t second-chapter-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY packages/contracts/consent/ packages/contracts/consent/
COPY apps/api/src/ apps/api/src/
RUN dotnet restore apps/api/src/SecondChapter.Api/SecondChapter.Api.csproj
RUN dotnet publish apps/api/src/SecondChapter.Api/SecondChapter.Api.csproj -c Release -o /out --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out .
ARG APP_VERSION=dev
ENV App__Version=$APP_VERSION \
    ASPNETCORE_HTTP_PORTS="8080;8081" \
    DOTNET_gcServer=0
# 8080: public API (routed by the proxy). 8081: internal admin endpoints (never routed by the proxy).
EXPOSE 8080 8081
USER $APP_UID
HEALTHCHECK --interval=15s --timeout=3s --start-period=20s --retries=3 \
  CMD curl -fsS http://localhost:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "SecondChapter.Api.dll"]
