# syntax=docker/dockerfile:1
# Multi-stage build for VinaExam.Api. Build context = repository root:
#   docker build -f src/VinaExam.Api/Dockerfile -t vinaexam-api .

ARG DOTNET_VERSION=8.0

# ---------- 1. Build & publish (full SDK, ~800 MB, discarded) ----------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src

# Copy only project/build files first so `dotnet restore` is cached until dependencies change.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/VinaExam.Domain/VinaExam.Domain.csproj                 src/VinaExam.Domain/
COPY src/VinaExam.Application/VinaExam.Application.csproj       src/VinaExam.Application/
COPY src/VinaExam.Infrastructure/VinaExam.Infrastructure.csproj src/VinaExam.Infrastructure/
COPY src/VinaExam.Api/VinaExam.Api.csproj                       src/VinaExam.Api/
RUN dotnet restore src/VinaExam.Api/VinaExam.Api.csproj

COPY src/ src/
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish src/VinaExam.Api/VinaExam.Api.csproj \
        -c $BUILD_CONFIGURATION \
        -o /app/publish \
        --no-restore \
        -p:UseAppHost=false \
    && mkdir -p /app/publish/logs /app/publish/uploads

# ---------- 2. Runtime (chiseled = distroless Ubuntu: no shell, no package manager) ----------
# "-extra" adds ICU (Vietnamese culture formatting) + tzdata (Asia/Ho_Chi_Minh schedules).
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}-jammy-chiseled-extra AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    TZ=Etc/UTC
EXPOSE 8080

# APP_UID (1654) is the built-in non-root "app" user of .NET 8 images.
COPY --from=build --chown=1654:1654 /app/publish .
USER 1654

ENTRYPOINT ["dotnet", "VinaExam.Api.dll"]
