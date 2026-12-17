# Klacks.Common

Shared settings building block for the Klacks apps (Distill, Pennino): colour scheme, UI language, language model (LLM) and
speech recognition, each with the settings tiles of Distill. Every app compiles the shared parts into itself, so each app stays
buildable and shippable on its own.

- `Klacks.Common.Api/` – .NET 10 class library (entities and EF configurations, services, endpoint mapping per area)
- `Klacks.Common.Ui/` – Angular library sources, one entry point per area (`@klacks/common/<area>`), plus its tests
- `demo/` – a small demo app (API + Angular page) that includes the areas; not shipped

Status: under construction. Integration guide follows with the first working slice.

Licence: AGPL-3.0-only (see `LICENSE`).
