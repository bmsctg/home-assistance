# syntax=docker/dockerfile:1

# Build stage runs natively on the build machine ($BUILDPLATFORM) and cross-publishes for the target
# architecture, so building for arm64 on an x64 laptop is fast (no QEMU emulation of the SDK).
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Restore first for layer caching.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/P1Watch/P1Watch.csproj src/P1Watch/
RUN dotnet restore src/P1Watch/P1Watch.csproj -a $TARGETARCH

COPY src/ src/
RUN dotnet publish src/P1Watch/P1Watch.csproj -c Release -a $TARGETARCH --no-restore -o /app

# Chiseled = distroless Ubuntu: no shell, no package manager, runs as non-root 'app' by default.
# The "-extra" variant includes tzdata + ICU so local times in notifications honour TZ.
FROM mcr.microsoft.com/dotnet/runtime:10.0-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app .

# The GC sizes its heap from the container memory limit (mem_limit in compose).
ENV DOTNET_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "P1Watch.dll"]
