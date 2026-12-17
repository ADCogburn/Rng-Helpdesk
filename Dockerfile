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

WORKDIR /app
COPY --from=build /app .

# Runtime settings for the small Cloudflare container (1 GiB, a fraction of a core): the API
# exited with code 139 (segfault) on every start on 2026-12-17 with unchanged app code, so the
# riskier runtime features are off. Workstation GC instead of ASP.NET's default server GC (no
# per-core heaps or large address-space reservations), no W^X (it remaps JIT memory and can
# crash in sandboxed kernels), no tiered PGO instrumentation.
ENV DOTNET_gcServer=0 \
    DOTNET_EnableWriteXorExecute=0 \
    DOTNET_TieredPGO=0

# Plain HTTP on 8080; TLS ends at Cloudflare. FORWARDEDHEADERS_ENABLED makes the API trust the
# X-Forwarded-Proto the Worker sends, so it sees requests as HTTPS and UseHttpsRedirection is a
# no-op instead of a redirect loop.
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["dotnet", "RngHelpdesk.Api.dll"]
