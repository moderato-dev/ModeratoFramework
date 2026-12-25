# Personal keys (Moderato.Modules.AuthorizationServer)

A user's own secret for a program (the factory reads the KB through MCP): `IPersonalKeys` (scoped).
- Opt in: `server.AllowPersonalKeys("read", "propose")`: the groups a key may have, never `decide`. Without it no key can be made.
- `CreateAsync(user, scheme, new NewPersonalKey(name, expiresAt, groups) { Tenants = [...] }, ct)`: the secret `mod_pk_...` is in the answer once; only its hash is stored. `scheme`: the sign-in scheme of the user's session (`BffDefaults.SignInSchemeClaimType` claim). Expiry is required, at most `PersonalKeyMaximumLifetime` (default 365 days). `Tenants` empty: the current tenant.
- `ListAsync` (never the secret), `RegenerateAsync(user, id, expiresAt, ct)` (new secret, same name, groups and tenants; the old one stops), `RevokeAsync`. Only the owner. Creating and revoking are security events (`KeyCreated`, `KeyRevoked`).
- Send it as `Authorization: Bearer <secret>` to endpoints with `AcceptAccessToken()`/`RequireAccessToken()` and to MCP. It is checked at every call: revoked, expired, blocked user, suspended tenant: 401. The call has the permissions of the groups within what the user may do now. Audit: `application` = `personal-key:<id>` (`PersonalKeyInfo.ClientId`), channel `api` (`mcp` on an MCP endpoint), user = the owner.
- A key of several tenants works in the tenant the request names (path, host); one that names none gets the key's only tenant.
- Not yet: limiting a key to units (#493).
