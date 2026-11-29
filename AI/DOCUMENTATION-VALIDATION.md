# Documentation Validation Notes

Date: 2026-06-07

## Scope
This note records validation status for AI and skill documentation in this repository.

## Validation Sources
- MCP server configured in `.vscode/mcp.json`: `sitecore-documentation-docs` (`https://sitecore.mcp.kapa.ai`)
- Internet sources:
  - `https://doc.sitecore.com/`
  - `https://doc.sitecore.com/xp`
  - `https://developers.sitecore.com/`

## Validation Outcome
1. MCP endpoint was reachable as configured, but content extraction through available tooling did not return usable documentation chunks.
2. Sitecore documentation root pages were reachable.
3. Multiple deep links for historical XP/XM pages returned 404 in this environment.
4. Because of (1) and (3), some detailed claims remain partially verified and should be treated as implementation guidance pending targeted source confirmation.

## Claims Considered Stable
- Shared and final layout need distinct handling in migration/analysis workflows.
- Placeholder identity is based on path semantics, not ordering attributes.
- Dynamic placeholder parsing requires robust parameter decoding and case-insensitive key handling.
- `defaultParameters` encoding quality has direct runtime impact.

## Claims Marked As Needs-Confirmation
- Exact field/attribute serialization variants across all Sitecore versions and environments.
- Strict mapping expectations between dynamic path GUID segments and parent rendering uid in every implementation.
- Version-specific behavior around Page Design / Partial Design resolution edge cases.

## Unclear Areas To Document Better
1. Shared vs final classification when snippets contain mixed-style clues.
2. Expected behavior when `dynamicplaceholderid` is absent but placeholder path carries GUID suffixes.
3. Clear fail/warn policy for unknown placeholder roots in dry-run versus apply mode.
4. Version scoping (XM Cloud vs XP 10.x) for each rule section.

## Recommended Additions
1. Add one explicit shared example and one explicit final example with field origin declared.
2. Add a matrix of required input fields for reliable XML analysis.
3. Add a compact rule table: hard-fail, soft-fail, warn-only.
4. Add contributor checklist for anonymizing datasource IDs before sharing outside private channels.

## Open Questions
1. Should docs enforce a canonical example style (final-style only) or always provide both shared and final examples?
2. Should migration rules default to strict mode (fail fast) or advisory mode (warn and continue)?
3. Which Sitecore versions should be treated as in-scope baseline behavior?

## Content Items API (v1)
Validated: 2026-11-29, against the published OpenAPI spec (`https://api-docs.sitecore.com/sai/content-items-api`,
OpenAPI 3.0.4, `info.version` v1) and a live test environment (JWT, environment automation client).

Verified live:
- Create, get, PATCH, list versions, validate and delete (recycle bin) work with an automation client JWT.
- A plain string is accepted as the value of a Single-Line Text field.
- An `id` in the create body is silently ignored: 201 with a new server-generated ID, no item with the
  requested ID. The item ID cannot be chosen.

Claims considered stable (taken directly from the spec):
- Server `https://edge-platform.sitecorecloud.io/authoring`, paths under `/api/v1/content-items`.
- Bearer JWT from an environment automation client (audience `https://api.sitecorecloud.io`).
- `environmentId` only supports `main`.
- The create schema (`CreateDatasourceInput`) has no `id` property and declares `additionalProperties: false`.
- PUT clears omitted fields; PATCH only changes what is sent; DELETE uses the recycle bin unless `permanently=true`.

Claims marked as needs-confirmation:
1. The expected value shape for complex field types (image, link, multilist); `UpdateFieldValue.value` is a
   free-form object and the spec example `{"title": "sample title"}` is a placeholder.
2. Whether user.json / interactive tokens WITH a tenant claim are accepted (only JWT is documented).

Observed (2026-11-29): an organization-level interactive login (environment picked afterwards from the Deploy
API, so the token has no tenant claim) gets `401 Unauthorized` on every call. The examples now detect a missing
tenant claim up front and offer to switch to the JWT client credentials.

## Is It Useful To Provide XML Examples?
Yes. XML examples are highly useful and reduce ambiguity significantly.

Most useful sample package:
1. Source field name (`__Renderings` or `__Final Renderings`).
2. Full `<d>` node for one device with all `<r>` children.
3. Raw attributes for `uid`, `id`/`s:id`, `ph`/`s:ph`, `par`/`s:par`, `ds`/`s:ds`.
4. Expected interpretation and target outcome.
5. One edge case (missing datasource, empty params, mixed casing, unknown placeholder root).
