# RngHelpdesk.Api container image. Built by `wrangler deploy` (deploy/cloudflare) and usable on
# any container host. Build context is the repo root. See docs/dev/deploy-cloudflare.md.

FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from project files only, so the layer is cached until a dependency changes.
COPY RngHelpdesk.Api/RngHelpdesk.Api.csproj RngHelpdesk.Api/
COPY RngHelpdesk.Contracts/RngHelpdesk.Contracts.csproj RngHelpdesk.Contracts/
COPY RngHelpdesk.Domain/RngHelpdesk.Domain.csproj RngHelpdesk.Domain/
COPY RngHelpdesk.Infrastructure/RngHelpdesk.Infrastructure.csproj RngHelpdesk.Infrastructure/
COPY RngHelpdesk.Operations/RngHelpdesk.Operations.csproj RngHelpdesk.Operations/
RUN dotnet restore RngHelpdesk.Api/RngHelpdesk.Api.csproj

COPY RngHelpdesk.Api/ RngHelpdesk.Api/
COPY RngHelpdesk.Contracts/ RngHelpdesk.Contracts/
COPY RngHelpdesk.Domain/ RngHelpdesk.Domain/
COPY RngHelpdesk.Infrastructure/ RngHelpdesk.Infrastructure/
COPY RngHelpdesk.Operations/ RngHelpdesk.Operations/
RUN dotnet publish RngHelpdesk.Api/RngHelpdesk.Api.csproj -c Release -o /app --no-restore

# Pinned to 10.0.15: the floating 10.0 tag moved to 10.0.16 on 2026-12-17 and the API container
# then exited with code 139 (segfault) on every start. Move this only after a newer runtime has
# been seen to start in production.
FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/aspnet:10.0.15

# Npgsql probes for GSSAPI at startup and logs an error when the library is missing, even though
# password auth never uses it. Install it so production logs don't show a false alarm.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app .

# Plain HTTP on 8080; TLS ends at Cloudflare. FORWARDEDHEADERS_ENABLED makes the API trust the
# X-Forwarded-Proto the Worker sends, so it sees requests as HTTPS and UseHttpsRedirection is a
# no-op instead of a redirect loop.
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["dotnet", "RngHelpdesk.Api.dll"]
