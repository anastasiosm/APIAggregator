# ADR 0001: Secrets management

- **Status:** Accepted
- **Date:** 2027-01-01

## Context

The service needs API keys for IPStack and OpenWeatherMap. `appsettings.json` is tracked by Git and the repository is public, so a key stored there is easily published by mistake. Removing it later is not enough, because it stays in the Git history.

## Decision

No secret is stored in code or in tracked configuration. The application reads keys through `IConfiguration`, so the source can change per environment without code changes.

| Environment | Source of secrets |
|---|---|
| Local, `dotnet run` | `dotnet user-secrets` |
| Local, Docker Compose | `.env`, ignored by Git |
| CI | None needed. External APIs are not called |
| Production on Azure | Key Vault, accessed with a managed identity |
| Production on own servers | A vault, accessed with a certificate installed by an administrator |

Only the local and CI rows are implemented. The production rows describe the intended approach.

## Why a managed identity or a certificate

Both let the application prove its identity to the vault without a password in its configuration. Developers never need to see production keys.

A managed identity is preferred where available, because Azure manages and rotates its credentials. A certificate suits servers outside Azure, but someone must renew it before it expires.

Neither replaces the API keys. They only protect how the application obtains them.

## Consequences

- Anyone who clones the repository needs their own free keys.
- User secrets and `.env` are plain text on the developer's machine. They prevent accidental commits, not access to the machine.
- A key that reaches Git must be revoked at the provider, not just deleted.
