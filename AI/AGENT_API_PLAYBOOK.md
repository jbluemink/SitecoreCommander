# SitecoreCommander Agent API Playbook

This document helps AI agents choose the correct API wrapper and authentication profile.

## API Family Selection
1. Use Authoring wrappers (`Authoring/`) by default for complete content operations.
2. Use Agent wrappers (`Agent/`) for site/page listings, job workflows, and stream-style operations (paginated, long-running, or multi-step orchestration flows).
3. Use Edge wrappers for read-focused GraphQL queries.
4. Use Content Items wrappers (`ContentItems/ContentItemsClient`) for REST item CRUD by ID: create, partial
   update (PATCH), full replace (PUT, clears omitted fields), delete (recycle bin by default), versions,
   validation, translation, and hierarchy. Field values are addressed by field ID, not by field name.

## Content Items API Notes
- Endpoint: `https://edge-platform.sitecorecloud.io/authoring/api/v1` (`Config.ContentItemsApiBaseUrl`).
  The URL has no environment; the target environment comes from the token's tenant claim.
- Auth: `jwt` (environment automation client). `authoring-cli` / `interactive` tokens only work when they
  carry a tenant claim; check `ContentItemsApiContext.TenantName` before writing.
- The item ID cannot be chosen on create (verified: an `id` in the body is silently ignored). Use the Item
  Transfer API when IDs must be preserved.
- Read/update return `null` on 404, delete returns `false`, other failures throw `ContentItemsApiException`.

## Authentication Profiles
- `authoring-cli`: Use `EnvironmentConfiguration` from Sitecore CLI `user.json`.
- `jwt`: Use `JwtTokenResponse`; pass `host` for Authoring calls.
- `interactive`: Use `EnvironmentConfiguration` from SitecoreCommander's own writable user.json
  (`WritableUserJsonPath`), filled by the device code login (`DeviceCodeLogin.LoginAsync`) and
  read with automatic token refresh via `Login.GetWritableSitecoreEnvironment()`.

## Authentication Decision Matrix
1. Prefer `authoring-cli` for interactive developer workflows where Sitecore CLI is already logged in.
2. Use `jwt` for unattended automation and as the default for Agent wrapper operations.
3. If the user asks for "user.json" auth, assume `authoring-cli` and verify `XMCloudUserJsonPath` exists.
4. Use `interactive` when the user wants to log in with their own account without Sitecore CLI or
   JWT credentials, or wants to pick/switch the target environment.
5. For `Agent/` wrappers, `authoring-cli` and `interactive` may still work when the user.json access token has valid audience/scope for the cloud Agent endpoint.

## Sitecore CLI user.json Preconditions
Before selecting `authoring-cli`, confirm:
1. `dotnet sitecore cloud login` has been executed.
2. `SitecoreCommander:XMCloudUserJsonPath` points to a valid file.
3. The requested endpoint exists in `user.json` (`EnvironmentName` or default endpoint).

## Interactive Login Preconditions
Before selecting `interactive`, confirm:
1. A login exists in `WritableUserJsonPath` under `DeviceLoginEndpointName` (default `xmCloud`),
   or run `DeviceCodeLogin.LoginAsync()` (needs a console and a browser).
2. The stored `host` is a real instance URL (never `https://xmc-.sitecorecloud.io`). Organization-level
   logins have no tenant claim; the host comes from `DeviceLoginHost`, the Deploy API environment
   picker, or manual input.
3. Edge calls additionally need an `ApiKey` that belongs to the selected environment.

## Operational Rules
- Keep source systems read-only in migration scenarios.
- Do not auto-publish after write operations.
- Use publish as an explicit, planned step.
- Job-id logging is optional.

## Typical Agent Workflow
1. Resolve auth profile.
2. Run prechecks (token validity, host, item/site existence).
3. Execute wrapper methods.
4. Validate response/errors.
5. Emit logs for observability and reruns.

## Output Contract for Planning Agents
- `api_family`
- `auth_profile`
- `operation`
- `input_summary`
- `prechecks`
- `execution_steps`
- `rollback_strategy`
- `observability`
