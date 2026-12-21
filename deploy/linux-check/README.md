# Linux verification kit: server mode behind nginx

Proves the library's **server mode** (README section 10) on Linux behind a real nginx with TLS, together with Auth (section 11),
Devices (12), the MCP server (8), McpClient (13) and the outbound address guard (section 7, switched on), using the demo API. Docker Compose project `kc-linux-check`; nothing is published on
the host, nothing is stored outside this folder except the project's own named volumes, and every run ends with
`docker compose -p kc-linux-check down -v --remove-orphans`.

## Run

```bash
deploy/linux-check/run.sh        # from any folder; needs docker with the compose plugin (v2) and BuildKit, internet for the build
deploy/linux-check/run.sh --keep-images   # same, but keeps the three built images (kc-linux-check/api|nginx|tools:local) for a faster rerun
```

- **Runtime:** measured 215 s on Ubuntu 24.04 (2026-12-18, 90 of 90 checks passed at `107985b`); 148 s with the outbound guard checks (2026-12-18, 96 of 96 passed at `2824ba1`, images removed, runner networking unchanged, no secrets in the log); estimated up to about 12 minutes on a cold build cache (SDK and runtime images, NuGet restore,
  `apk add`). The stalled-upstream check alone takes 75 s. The run stops itself after 14 minutes (every step has its own `timeout`).
- **Result:** the last lines say `== RESULT: all steps passed` (exit 0) or `== RESULT: FAILED …` (exit ≠ 0). Every check prints
  `PASS` or `FAIL`.
- **Log:** one file `deploy/linux-check/out/run-<UTC timestamp>.log`: the run's own output, then `docker compose ps -a` and the logs of
  every container. The three generated values (database password, key-ring certificate password, peer token) are masked; the
  password, setup code, TOTP secret, session cookie and tokens of the checks are never printed (only status codes, enum names and the
  last four characters of a token).
- **Ctrl+C or a failure** still collects the logs and removes the project (trap on EXIT/INT/TERM). A leftover project of the same name
  from an aborted run is removed at the start.

## What runs

| Service | Image (pinned) | Role |
| --- | --- | --- |
| `init` | `kc-linux-check/tools` (built from `alpine:3.25.1@sha256:deacde40…dc2e`) | one-shot, no network: generates a throwaway CA, nginx's TLS certificate for `demo.cogiart-common.example.org`, the RSA key-ring certificate (PKCS#12) and prepares the volumes (socket folder `2750` uid 1654 : gid 4242, key ring and setup folder `0700` uid 1654) |
| `postgres` | `postgres:18.7-alpine3.24@sha256:35e90594…e0df` | the demo's database, network `backend` only, no data volume of its own (the image's anonymous volume goes with `down -v`) |
| `api` | `kc-linux-check/api`, built with `mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:75e4e163…dc2e`, runs on `mcr.microsoft.com/dotnet/aspnet:10.0.16-noble@sha256:48d99854…e8b4` | the demo API in the server mode, user 1654, listening **only** on `/run/kc/api.sock` (`Hosting.UnixSocketPath`); the demo's peer MCP server runs in the same process on `127.0.0.1:5182`, so only the API container itself reaches it |
| `nginx` | `kc-linux-check/nginx`, built from `nginx:1.30.9-alpine3.24@sha256:83cc137b…bdce` (stable) plus group `kcsock` (gid 4242) | TLS on 443 for the public name, proxies to the socket (`nginx/kc-app.conf`, the same block as README section 10) |
| `stall` | `kc-linux-check/tools` | accepts TCP connections and never answers (socat) |
| `fakellm` | `kc-linux-check/tools` | network `backend`, alias `kc-fakellm`, port 8080: a tiny OpenAI-compatible model server (`probe/fakellm.sh` under socat: `GET /v1/models`, `POST /v1/chat/completions` → "ok"); the **one** allow-listed internal endpoint |
| `internal-db` | `kc-linux-check/tools` | network `backend`, port 5432: a listener that must never see a connection (`probe/hit.sh` logs `kc-hit internal-db` per connection) |
| `api-loopback` | `kc-linux-check/tools` | shares the API container's network namespace (`network_mode: service:api`) and listens on its `127.0.0.1:18080`, which nothing outside the API container could reach; must never see a connection |
| `checker` | `kc-linux-check/tools` | runs `check.sh` as uid 1654, reaches nginx under the public name inside the network and trusts only the kit's CA |

Networks `backend` (postgres, api) and `edge` (nginx, stall, checker) are both `internal: true`: no container reaches the outside
world, and the API has no network path to nginx except the socket. Volumes: `sock`, `keyring`, `setup`, `secrets`, `tls` (named
volumes of the project); `check.sh` and `init.sh` are bind-mounted read-only from this folder; `out/` is written by `run.sh` on the
host. The Alpine packages of the tools image (`bash coreutils curl jq openssl socat`) are not pinned to a package version.

Configuration of the API (environment in `compose.yaml`, the kit's `appsettings.linux-check.json` replaces the demo's
`appsettings.json`, which has a Kestrel TCP endpoint that the server mode would refuse next to the socket):
`ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_HTTP_PORTS=` (empty: the .NET image's 8080 would be a TCP listener),
`Demo:Hosting:Mode=Server`, `PublicOrigin=https://demo.cogiart-common.example.org`, `UnixSocketPath=/run/kc/api.sock`,
`KeyRingPath=/var/lib/kc/keyring` (file repository, protected with `Demo:KeyRingCertificate`), `Demo:Auth:SetupCodeFile`, and the peer
token. The outbound address guard is **on** (`Demo:OutboundAddressGuard:Enabled=true`, `AllowedPrivateEndpoints=["kc-fakellm:8080"]`,
bound by the demo into `o.OutboundAddressGuard`), and `Demo:LlmLoopbackOnly=false` drops the demo's own loopback-only handler of the LLM
clients, so the guard alone decides (both networks are internal: nothing can leave anyway). The entry point runs with `umask 0077` and removes a socket file left by the previous start.

## What each check proves

`run.sh` runs `check.sh wait`, `phase1`, restarts the API container, `wait`, `phase2`, then checks the API log.

**Health, TLS and headers.** `GET /api/session` over https through nginx is 200 with the owner not set up yet (the whole chain TLS →
nginx → socket → API works). The library's security headers arrive (nosniff, `DENY`, `no-referrer`, CSP) and **HSTS** is present: the
library adds it only on answers it sees as https, so `X-Forwarded-Proto` from the socket was applied. nginx does not name its version.

**Host rule.** A foreign `Host` with the right SNI gets 421 from nginx's catch-all server. Straight on the socket (the check container
may open it: same uid), a foreign `Host` gets **400 from the library's host filter** and the public host 200, so the filter itself is
proven, not only nginx. The socket file is `0660` (set by the library after binding) in a `2750` folder.

**Origin rule.** A write with a foreign `Origin` is 403 with an empty body; a write labelled `Sec-Fetch-Site: cross-site` is 403; the
same write with the public origin reaches the handler (400 for an empty body); a write with the owner cookie but without `Origin` and
`Sec-Fetch-Site` is 403, with the public origin it passes.

**Request size.** A body over 1 MB on `/mcp` is refused by nginx (413) before it reaches the API.

**Auth (server mode).** The setup code file exists, readable only by the API user; a wrong setup code is 403; the right one starts an
authenticator enrolment; setup with setup code, a generated password and a TOTP code (RFC 6238 computed in `check.sh` with openssl,
self-tested against the RFC test vector first) answers ten recovery codes; the password alone is 400; password plus code signs in (204).
**Cookie:** `__Host-owner_session`, `Secure`, `HttpOnly`, `SameSite=Strict`, `Path=/`, no `Domain`. Anonymous owner reads are 401.

**Forwarded headers.** The sign-in request carries a spoofed `X-Forwarded-For: 203.0.113.77`; the sign-in log (`GET
api/session/events`) must hold only the check container's own address: nginx overwrote the header and the library applied it (one
hop) from the socket. The API log must not contain the leftover warning (`after the forwarded-headers step`).

**Devices.** Settings (scope `demo`, scheme `kc-demo`); pairing code (201, `no-store`); a wrong code 403; pairing with the right code
from a client without cookie through nginx (201, token `demo_dev_…`); the device token opens `api/demo/device/ping` (200, its own
device id) but **not** an owner route (401); the owner cookie does not open the device route (401); no token 401.

**MCP server through nginx.** Token created on the owner route (201, `no-store`). `server/discover` with `MCP-Protocol-Version:
2026-07-28` and `Mcp-Method` is 200 (SSE) with `serverInfo` and the experimental `cogiart-common/token-scope` list. The headers are
proven to arrive by differentials, because a request without any of them is also 200: protocol `2026-07-28` **without** `Mcp-Method`
is refused (400, `-32020`), so `MCP-Protocol-Version` arrived; a forced unknown version `1999-01-01` is refused (400, `-32022`,
`requested` echoed); a mismatching `Mcp-Name` on `tools/call` is refused (header mismatch), so `Mcp-Name` arrived; with the right
headers `discover`, `tools/list` and `tools/call` work. `initialize` with the forced version `2025-06-18` echoes it and carries the
token-scope list. A browser `Origin` on `/mcp` is 403, no token 401 with `WWW-Authenticate: Bearer`, `GET /mcp` 405 `Allow: POST`.

**McpClient.** Adds the peer (`http://127.0.0.1:5182/mcp`, inside the API container): 201, status Ok, two new tools, server
`cogiart-common-demo-peer`, scope `items` stored, token only as its last four characters; test (Ok) and refresh (Ok, two tools);
read tool Allowed, writing tool Confirm; catalogue; the read call runs framed as untrusted; the write call waits
(`RequiresConfirmation`) and runs once on confirmation.

**Key ring on disk.** At least one `key-*.xml`; every one is encrypted with the certificate (`encryptedSecret`,
`EncryptedXmlDecryptor`, `X509Certificate`), none holds the "unencrypted form" warning; the API log has no Data Protection warning
about unencrypted keys.

**Restart (phase 2).** After `docker compose restart api`: the phase-1 session cookie still works (the session lives in the database;
this alone would not prove the key ring); a **new sign-in with password and TOTP** works, which needs the stored authenticator secret
and thus the persisted key ring and the certificate; the McpClient connection test is still Ok (the peer token is stored protected by
Data Protection: a lost key ring would give `TokenUnreadable`); the device and MCP tokens still work; the key files are byte-identical
(no new key was needed). The API log shows two starts, the socket as the only listener.

**Outbound address guard (phase 1, then `run.sh` before the restart).** The owner adds LLM providers through `POST api/llm/providers`
(no key, plain http, as the AI settings would) and starts each one's model update (`POST api/llm/providers/{id}/models/sync`):
- `http://169.254.169.254/` (cloud metadata), `http://postgres:5432/` (the compose name of the real database),
  `http://internal-db:5432/` (a compose name with a counting listener behind it), `http://2130706433:18080/` (decimal 127.0.0.1) and
  `http://[::127.0.0.1]:18080/` (IPv4-compatible IPv6) each end with `skipped: AddressNotAllowed` (the guard's own category, not the
  app's `DestinationNotApproved`) in under 5 s. The fixed text ("Address not allowed: private network; …") is what a chat or
  model-test error shows; the sync answer carries the category, which is what the kit asserts.
- **No connection was made:** the API log has the guard's line (`CogiArt.Common.Outbound`, "refused a connection of client llm-sync
  (<category>)", never the address) for `LinkLocal`, `Private` (twice: postgres, internal-db), `Loopback` and `Reserved`; the
  `internal-db` listener counts **0** connections, the listener on `127.0.0.1:18080` inside the API's own network namespace counts
  **0** (the decimal form would land exactly there without the guard). Controls: `run.sh` then opens one connection to each listener
  itself and both count exactly 1, so a 0 is not a dead listener.
- **The allow-listed endpoint works:** `http://kc-fakellm:8080/v1/` lists its model and passes the test call (`skipped: null`, one
  new model), and its listener counts at least one connection.
- **The rest stays green with the guard on:** McpClient keeps its own rule (`McpClientConnectRule`, the guard does not cover it), so
  the peer on `127.0.0.1:5182` needs no allow-list entry; the local speech clients are not guarded either.

**Stalled upstream.** `GET /kc-check/stall` goes through exactly the proxy settings of `/mcp` (`nginx/kc-mcp-proxy.conf`: no
buffering, `proxy_read_timeout 75s`) to an upstream that accepts and never answers; it must end with 504 after 60 to 110 seconds,
not hang. That location exists only in the kit (`nginx/kc-check-only.conf`).

## Not proven here

- **169.254.169.254 has no counting listener.** It would need a Docker network `169.254.169.0/24`; Docker puts that network's gateway
  on a bridge of the **host**, which adds a host route for 169.254.169.0/24 and would divert the runner's own traffic to its real
  metadata service for the duration of the run. Not done. The proof for that address is the guard's `LinkLocal` log line and the
  answer time; the real metadata service cannot be reached from the API container anyway, because both kit networks are `internal`
  (no route out). For `[::127.0.0.1]` a listener is not possible without `NET_ADMIN` (the address would have to be added to an
  interface); its proof is likewise the `Reserved` log line and the time.
- Guard off (regression) and the cloud speech and discovery clients under the guard: covered by unit tests, not by the kit.

- Speech, chat calls and the UI pages; the demo's fake speech services are not reachable in the server mode (README section 10, "Demo").
- A real SSE stream with several events over time (the demo's tools answer at once); no-buffering is configured, not measured.
- WebSockets (the demo has none); a TCP listener with `TrustedProxyNetwork` instead of the socket; systemd (`RuntimeDirectory`,
  `Group=`); certificate expiry and key rotation.
- The setup was first run on Windows (demo in the server mode on a Windows AF_UNIX socket, `check.sh` with nginx simulated by curl
  headers); the nginx, Docker and Linux file-mode parts were written without a Linux run and are proven only by the first run on the
  runner.
