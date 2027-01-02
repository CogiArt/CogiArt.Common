#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Checks with stand-ins for npm and dotnet that build-release.sh puts version and commit into the web UI of an app that has a
# src/build-info.ts, and leaves an app without one alone. Needs only git and bash; works in a throwaway folder.

set -euo pipefail

script="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/build-release.sh"
work="$(mktemp -d)"
trap 'rm -rf "${work:?}"' EXIT
export GIT_CONFIG_GLOBAL="$work/gitconfig" GIT_CONFIG_NOSYSTEM=1
git config --global user.name test
git config --global user.email test@example.invalid

mkdir "$work/bin"
cat > "$work/bin/npm" <<'STUB'
#!/usr/bin/env bash
[[ "$1" == run ]] || exit 0
root="../$(basename "$PWD" .Ui).Api/wwwroot"
mkdir -p "$root"
echo page > "$root/index.html"
if [[ -f src/build-info.ts ]]; then cp src/build-info.ts "$root/main.js"; fi
STUB
cat > "$work/bin/dotnet" <<'STUB'
#!/usr/bin/env bash
project="$(dirname "$2")"
while [[ "$1" != -o ]]; do shift; done
echo library > "$2/CogiArt.Common.Api.dll"
cp -r "$project/wwwroot" "$2/"
STUB
chmod +x "$work/bin/npm" "$work/bin/dotnet"

# app <name>: an app checkout that pins a stand-in library.
app() {
  local src="$work/$1"
  mkdir -p "$src/deploy" "$src/Test.Api" "$src/Test.Ui/src" "$src/common/CogiArt.Common/deploy/server"
  printf 'APP=%s\nENTRY=api/Test.Api.dll\n' "$1" > "$src/deploy/app.conf"
  echo project > "$src/Test.Api/Test.Api.csproj"
  echo page > "$src/Test.Ui/src/index.html"
  [[ "$1" == plain ]] || printf "export const BUILD_INFO_VALUE = { version: '0.0.0', buildKey: 'dev' };\n" > "$src/Test.Ui/src/build-info.ts"
  echo script > "$src/common/CogiArt.Common/deploy/server/setup.sh"
  git -C "$src/common/CogiArt.Common" init -q
  git -C "$src/common/CogiArt.Common" add .
  git -C "$src/common/CogiArt.Common" commit -qm library
  git -C "$src" init -q
  git -C "$src" -c advice.addEmbeddedRepo=false add .
  git -C "$src" commit -qm app
  PATH="$work/bin:$PATH" bash "$script" "$src" "$work/out" > "$work/$1.log"
  mkdir "$work/$1-release"
  tar -xzf "$work/out/$1"-*.tar.gz -C "$work/$1-release" --strip-components=1
}

app stamped
release="$work/stamped-release"
version="$(sed -n 's/^version //p' "$release/RELEASE")"
commit="$(git -C "$work/stamped" rev-parse HEAD)"
grep -qF "version: '$version'" "$release/api/wwwroot/main.js" || { echo "FAIL: the web UI does not name the version." >&2; exit 1; }
grep -qF "buildKey: '$commit'" "$release/api/wwwroot/main.js" || { echo "FAIL: the web UI does not name the commit." >&2; exit 1; }
[[ -z "$(git -C "$work/stamped" status --porcelain)" ]] || { echo "FAIL: the checkout was changed." >&2; exit 1; }

app plain
[[ ! -e "$work/plain-release/api/wwwroot/main.js" ]] || { echo "FAIL: an app without build-info.ts got one." >&2; exit 1; }
echo "build-release.sh: ok"
