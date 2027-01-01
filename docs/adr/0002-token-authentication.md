# ADR 0002: Token authentication

- **Status:** Accepted
- **Date:** 2027-01-02

## Context

The API was open to everyone. Callers could use up the quotas of the external APIs and read internal statistics.

## Decision

The API validates JWT bearer tokens and does not issue them. There is no login endpoint and no password in this service.

- Signature, issuer, audience and expiry are checked for every request.
- `GET /api/aggregation` needs the `aggregation.read` scope.
- `GET /api/statistics` needs the `admin` role, because it shows internal data.
- Every other endpoint needs at least a valid token, unless it is explicitly opened.
- Swagger stays open, because the source code is public anyway.

For development, `dotnet user-jwts` creates tokens without an identity provider.

## Alternatives

- **Our own login endpoint.** Rejected. Passwords, lockout and multi-factor sign-in belong to a dedicated identity provider.
- **Keycloak in Docker Compose.** Postponed. It shows the complete flow, but makes the project heavier to start.

## Consequences

- Production needs an identity provider, such as Keycloak or Microsoft Entra ID. Until one is configured, every request returns `401`.
- Providers name their claims differently. The code expects `scope` and `role` or `roles`. Entra ID uses `scp` for scopes, so it would need a small change.
- A token stays valid until it expires, even if the user loses access. Short lifetimes limit this.
