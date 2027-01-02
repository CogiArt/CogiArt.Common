#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Builds one release of a CogiArt app for linux-x64 from its checkout, on a build machine (never on the server): the UI (production
# build into the API's wwwroot) and the API (dotnet publish, framework-dependent: the server's aspnetcore-runtime-10.0 runs it). The
# app is what its deploy/app.conf says: APP names the archive, ENTRY=api/<Project>.dll the API project <Project>/, and its UI is the
# folder beside it with .Ui for .Api. The result is <out>/<app>-<version>.tar.gz with the folders api/ and deploy/ (app.conf, the
# settings example and in deploy/server the server scripts of the pinned CogiArt.Common commit) and the file RELEASE, which names the
# commit and the commit of that submodule. The SHA-256 of the archive is printed (RELEASE_SHA256=) and written beside it:
# <app>-install-release takes it as an argument. A checkout with uncommitted changes or another submodule commit than the pinned one
# is refused, and the build runs in a fresh clone of the two commits, so that RELEASE says what is inside: no ignored file of the
# build machine reaches it. The UI packages install with --ignore-scripts (no install script of a dependency
# runs).
#
# Usage: build-release.sh <app checkout> <out folder>

set -euo pipefail
umask 022

src="$(cd "${1:?app checkout}" && pwd)"
mkdir -p "${2:?output folder}"
out="$(cd "$2" && pwd)"
readonly src out
readonly common_path="common/CogiArt.Common"

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 NG_CLI_ANALYTICS=false

setting() { sed -n "s|\r\$||; s|^$1=||p" "${src:?}/deploy/app.conf"; }
app="$(setting APP)"
entry="$(setting ENTRY)"
[[ "$app" =~ ^[a-z][a-z0-9_]{1,30}$ && "$entry" =~ ^api/([A-Za-z0-9]+(\.[A-Za-z0-9]+)*)\.dll$ ]] \
  || { echo "deploy/app.conf needs APP and ENTRY=api/<Project>.dll." >&2; exit 1; }
project="${BASH_REMATCH[1]}"
ui="${project%.Api}.Ui"
readonly app entry project ui

[[ -z "$(git -C "$src" status --porcelain)" ]] || { echo "The checkout has uncommitted changes." >&2; exit 1; }
commit="$(git -C "$src" rev-parse HEAD)"
read -r _ _ common_commit _ <<< "$(git -C "$src" ls-tree "$commit" "$common_path")"
[[ "$(git -C "$src/$common_path" rev-parse HEAD)" == "$common_commit" ]] \
  || { echo "$common_path is not at the pinned commit; run: git submodule update --init --recursive" >&2; exit 1; }

version="$(git -C "$src" show -s --format=%cd --date=format-local:%Y%m%d-%H%M%S "$commit")-$(git -C "$src" rev-parse --short=10 "$commit")"
# With the line ends of the commits: a build machine that writes CRLF would ship scripts Linux cannot run.
lf=(-c core.autocrlf=false -c core.eol=lf)
work="$(mktemp -d)"
trap 'rm -rf "${work:?}"' EXIT
build="$work/src"
git clone -q --no-checkout "${lf[@]}" "$src" "$build"
git -C "$build" checkout -q "$commit"
git clone -q --no-checkout "${lf[@]}" "$src/$common_path" "$build/$common_path"
git -C "$build/$common_path" checkout -q "$common_commit"

stage="${out:?}/${app:?}-${version:?}"
rm -rf "${stage:?}"
mkdir -p "$stage/api"

# A web UI that shows which build runs keeps that in src/build-info.ts; the committed file stands for a development build.
if [[ -f "$build/$ui/src/build-info.ts" ]]; then
  printf "export const BUILD_INFO_VALUE = { version: '%s', buildKey: '%s' };\n" "$version" "$commit" > "$build/$ui/src/build-info.ts"
fi

echo "== UI"
( cd "$build/$ui" && npm ci --ignore-scripts --no-audit --no-fund --loglevel=error && npm run build --silent )
[[ -s "$build/$project/wwwroot/index.html" ]] || { echo "The UI build left no index.html." >&2; exit 1; }

echo "== API"
dotnet publish "$build/$project/$project.csproj" -c Release -r linux-x64 --self-contained false \
  -p:UseAppHost=false -o "$stage/api" -v quiet -nologo
rm -f "${stage:?}/api/appsettings.Development.json"
[[ -s "$stage/api/CogiArt.Common.Api.dll" ]] || { echo "The API publish carries no CogiArt.Common.Api.dll." >&2; exit 1; }
[[ -s "$stage/api/wwwroot/index.html" ]] || { echo "The API publish carries no web UI." >&2; exit 1; }

git "${lf[@]}" -C "$build" archive "$commit" deploy | tar -x -C "$stage"
rm -rf "${stage:?}/deploy/build-release.sh" "${stage:?}/deploy/test"
mkdir "$stage/deploy/server"
git "${lf[@]}" -C "$build/$common_path" archive "$common_commit:deploy/server" | tar -x -C "$stage/deploy/server"
rm -rf "${stage:?}/deploy/server/test" "${stage:?}/deploy/server/build-release.sh"
if grep -rIlU $'\r' "$stage/deploy" >&2; then echo "These files of deploy/ have CRLF line ends." >&2; exit 1; fi
printf 'version %s\ncommit %s\ncommon %s\n' "$version" "$commit" "$common_commit" > "$stage/RELEASE"

tar -C "$out" -czf "$out/$app-$version.tar.gz" "$app-$version"
( cd "$out" && sha256sum "$app-$version.tar.gz" > "$app-$version.tar.gz.sha256" )
rm -rf "${stage:?}"
echo "RELEASE_FILE=$out/$app-$version.tar.gz"
echo "RELEASE_SHA256=$(cut -d' ' -f1 "$out/$app-$version.tar.gz.sha256")"
