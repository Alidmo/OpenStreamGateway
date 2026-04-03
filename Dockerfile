# =============================================================================
# Stage 1 — Build
# =============================================================================
FROM mcr.microsoft.com/dotnet/sdk:9.0-bookworm-slim AS build
WORKDIR /src

# Restore dependencies first
COPY src/OpenStream.Api/OpenStream.Api.csproj ./OpenStream.Api/
RUN dotnet restore OpenStream.Api/OpenStream.Api.csproj

# Copy source and publish
COPY src/OpenStream.Api/ ./OpenStream.Api/
RUN dotnet publish OpenStream.Api/OpenStream.Api.csproj \
        -c Release \
        -o /app/publish

# =============================================================================
# Stage 2 — Runtime (Alpine for minimal image size)
# =============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime
WORKDIR /app

# Security: run as non-root user
RUN addgroup -S appgroup && adduser -S appuser -G appgroup
USER appuser

COPY --from=build --chown=appuser:appgroup /app/publish .

# Expose HTTP port (Kestrel default; Nginx routes to this)
EXPOSE 8080

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

HEALTHCHECK --interval=10s --timeout=5s --start-period=15s --retries=3 \
    CMD wget -qO- http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "OpenStream.Api.dll"]
