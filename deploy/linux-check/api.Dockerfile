# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# The demo API of CogiArt.Common for the Linux verification kit (build context: the repository root; api.Dockerfile.dockerignore keeps
# the context to the library and the demo API). Builds with the .NET 10 SDK image, runs on the ASP.NET Core runtime image as the
# image's non-root user (APP_UID, 1654). The kit's appsettings.json replaces the demo's: it has no Kestrel endpoint (the library
# listens on Hosting.UnixSocketPath alone) and no peer token (run.sh generates one). The entry point runs with umask 0077 and removes
# a socket file left over from an earlier start, as a systemd unit with UMask=0077 and RuntimeDirectory would.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
WORKDIR /src
COPY CogiArt.Common.Api/CogiArt.Common.Api.csproj CogiArt.Common.Api/
COPY demo/CogiArt.Common.Demo.Api/CogiArt.Common.Demo.Api.csproj demo/CogiArt.Common.Demo.Api/
RUN dotnet restore demo/CogiArt.Common.Demo.Api/CogiArt.Common.Demo.Api.csproj
COPY CogiArt.Common.Api/ CogiArt.Common.Api/
COPY demo/CogiArt.Common.Demo.Api/ demo/CogiArt.Common.Demo.Api/
RUN dotnet publish demo/CogiArt.Common.Demo.Api/CogiArt.Common.Demo.Api.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4
WORKDIR /app
COPY --from=build /out/ ./
COPY deploy/linux-check/appsettings.linux-check.json ./appsettings.json
RUN rm -f appsettings.Server.json appsettings.Development.json
USER $APP_UID
ENTRYPOINT ["/bin/sh", "-c", "umask 0077 && rm -f /run/kc/api.sock && exec dotnet CogiArt.Common.Demo.Api.dll"]
