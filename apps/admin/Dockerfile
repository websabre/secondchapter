# Build context: repository root (shares Infrastructure and ServiceDefaults with the API).
#   docker build -f apps/admin/Dockerfile -t second-chapter-admin .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY packages/contracts/consent/ packages/contracts/consent/
COPY apps/api/src/ apps/api/src/
COPY apps/admin/src/ apps/admin/src/
RUN dotnet restore apps/admin/src/SecondChapter.Admin/SecondChapter.Admin.csproj
RUN dotnet publish apps/admin/src/SecondChapter.Admin/SecondChapter.Admin.csproj -c Release -o /out --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out .
ARG APP_VERSION=dev
ENV App__Version=$APP_VERSION \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=15s --timeout=3s --start-period=20s --retries=3 \
  CMD curl -fsS http://localhost:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "SecondChapter.Admin.dll"]
