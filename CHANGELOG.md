# Changelog

Changes an app has to know about when it raises its version of CogiArt.Common.

## Unreleased (R1)

### Behaviour changes

- **Adding and redirecting an AI provider needs a fresh sign-in.** With the library's Auth area, `POST api/llm/providers` and a
  `PUT api/llm/providers/{providerId}` that sends a new key or a different address answer 403 with `X-Kc-Fresh-Sign-In: required`
  when the sign-in is older than the step-up window. Switching, renaming, deleting, the models and the default model are unchanged.
  An app without the library's Auth area is unchanged and demands this in its own endpoint callback if it wants it.
