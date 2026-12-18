# Proposal note: opt-in outbound address guard (A11, SSRF protection for model and speech URLs)

Date: 2026-12-18. Written and built on PC 2 (library only; no app changed). README section 7, "Outbound address guard", is the
reference; this note records the decisions and what stays open for the owner.

## What was built

- `o.OutboundAddressGuard` (`KcOutboundAddressGuardOptions`, top level of `KlacksCommonOptions`, because it spans the LLM and the
  speech area): `Enabled` (`bool?`, default null = off) and `AllowedPrivateEndpoints` (host names, addresses with optional port,
  CIDR networks; validated at the start).
- With `Enabled = true` the four clients `llm`, `llm-sync`, `llm-discovery`, `cloud-stt` get a `ConnectCallback`
  (`KcOutboundAddressRule`) that resolves once per connection, refuses loopback, link-local (cloud metadata), private, CGNAT,
  unspecified, multicast and reserved addresses (IPv4-mapped and NAT64 forms included) unless allow-listed, and dials only checked
  addresses (DNS-rebinding safe).
- Refusal: `KcOutboundAddressRefusedException` with the fixed text "Address not allowed: private network; add it to the allowed
  local endpoints."; the model update has its own category `AddressNotAllowed` (list, test, skip) with new UI texts in de/en/fr/it,
  so the card says why and what to do (the app's own `DestinationNotApproved` text stays for customizer refusals); chat and provider
  model test show the fixed text; the log names client and category only.
- Shared helpers in `Core/Outbound`: `KcAddressRanges` (ranges, normalisation) and `KcCheckedConnector` (dial loop). The McpClient
  area now uses them; its rule, constructor, `IsAllowed`, exception and tests are unchanged.

## Decisions

1. **Scope.** Guarded: the clients whose address the owner (or someone with the owner's session) enters at runtime. Not guarded:
   `local-stt` and `local-cleanup`. Their addresses are `LocalSttUrl`/`CleanupUrl` from the app's configuration and are never taken
   from the owner or the database (`LocalSpeechTarget`); they are as trusted as the app binary. Guarding them would force every app
   to allow-list its own speech sidecar and add nothing against SSRF. The McpClient area keeps its own stricter rule.
2. **Server mode default: allowed, not switched on.** The owner rule says the library never blocks private addresses wholesale by
   default; a server-mode default of "on" would do exactly that for every server installation with local AI (Ollama on the same host
   or in the Docker network) until someone allow-lists it. So the server mode only **warns** at the start while the LLM area is on
   and `Enabled` is unset (`ServerModeUndecidedWarning`); `false` confirms the decision and silences it. Recommendation to apps in
   server mode: `Enabled = true` with an allow-list for the server's own local AI.
   - **Owner veto point:** if the owner prefers "on by default in server mode, with allow-list", the change is one expression in
     `KcOutboundAddressGuardOptions.IsOn` (null + server mode = on) plus passing the mode into the guard; the warning then turns into
     an info line. Safer against SSRF, but it bends the rule above for servers. Not done without the owner's word.
3. **App primary handler.** With the guard on, a primary handler from `ILlmHttpClientCustomizer` must be a `SocketsHttpHandler`
   with `UseProxy = false` and without its own `ConnectCallback`; anything else stops the start and fails closed when a client is
   built. Off: unchanged.
4. **Redirects.** Already off on every primary handler of these clients (`AllowAutoRedirect = false`, pinned by tests); the connect
   step would check a redirect target too.
5. **Host-name entries trust their name's DNS, but only for loopback and private addresses** (after the security review): an entry
   like `ollama.lan:11434` never opens link-local (cloud metadata), unspecified, multicast or reserved addresses; those need an
   explicit address or CIDR entry. Names are compared without a trailing dot and in IDN form. An address or CIDR entry is checked per
   resolved address. Ports must match when given; entries without a port and very broad networks give a start warning.
6. **Security review follow-up (2026-12-18):** a primary handler the app swaps in by a later registration is refused when the client
   is built (`OutboundAddressGuardHandlerFilter`); IPv6 transition forms (::/96, SIIT, local NAT64, Teredo, 6to4) and 192.0.0.0/24,
   192.88.99.0/24, 198.18.0.0/15, 168.63.129.16 are refused as reserved; the start check no longer disposes the customizer's handler,
   and the customizer contract says "new instance per call". The default stays off in every mode.

## Open / not verified

- Not proven against a real Linux server with cloud metadata (tests use a resolver seam and loopback servers).
- Discovery reports a refusal as `Unreachable` (its enum has no "not approved" value); a dedicated value would need UI texts.
- Distill and Pennino do not switch it on yet; Distill keeps its own customizer rules (with the guard on, its own primary handler
  would stop the start, see decision 3).
- A cloud speech client an app builds itself (`ICloudSpeechProviderSource`) is not guarded; only the library-built `cloud-stt` is.
