# SitecoreCommander

SitecoreCommander is a .NET/C# automation toolkit for SitecoreAI and Sitecore 10.3+.

It is built for developers, technical content teams, and administrators who need reliable API automation for real projects, not one-off requests. Instead of isolated calls in Postman or GraphQL Playground, SitecoreCommander helps you compose reusable command chains that execute multiple API steps safely and consistently.

The toolkit is designed for a productive programming workflow in Visual Studio and Visual Studio Code: strong typing, refactoring support, debugging, and source-controlled automation code. Visual Studio Code offers excellent GitHub Copilot and Claude Code support for fast iteration, while Visual Studio provides a more advanced debugging experience for complex flows.

## Overview
SitecoreCommander provides a script-like automation approach in C#, with production-oriented engineering practices. It is well suited for multi-step and high-volume API workflows where reliability, diagnostics, and maintainability matter.

Typical workflow shape:
1. Run one operation to discover context (for example sites/items/pages).
2. Feed results into follow-up operations (update, move, publish, verify).
3. Validate outcomes and rerun safely when needed.

It covers:
- Sitecore Agent API (REST)
- Sitecore Authoring API (GraphQL)
- Sitecore Edge API (GraphQL)
- SitecoreAI Content Transfer API and Item Transfer API (REST)
- Sitecore ItemService (REST)
- WordPress XML import and transformation helpers
- Optional Content Hub integration helpers (Content Hub API; service-based integration layer)
- Optional Bynder DAM integration helpers (Bynder API v4 REST)

## Why SitecoreCommander
- Not-from-scratch advantage: start from existing wrappers, examples, and operational patterns instead of rebuilding plumbing.
- Reliability for larger runs: designed for pagination, batch-oriented processing, and limit-aware API usage patterns.
- Better debugging and maintenance: C# tooling in Visual Studio and Visual Studio Code makes multi-step flows easier to inspect, refactor, and test, with the deepest debugger capabilities in Visual Studio.
- Safer automation: encourage explicit prechecks, controlled mutations, and explicit publish steps.
- AI-ready execution layer: AI can generate tasks quickly, while SitecoreCommander provides structure and guardrails for real execution.

## Why Not Start From Scratch
A blank script can work for small one-off tasks, but larger Sitecore automation often fails on details such as pagination, query limits, inconsistent retry/error handling, and partial result interpretation.

SitecoreCommander reduces that risk by providing:
1. Reusable API wrappers and examples.
2. Repeatable workflow patterns for multi-step operations.
3. A typed C# codebase that is easier to review and maintain over time.
4. A stronger debugging experience than ad-hoc request collections.

## AI-Assisted Workflow
SitecoreCommander works well with GitHub Copilot, Claude Code, and other AI assistants when you want fast iteration without losing operational discipline.

Recommended flow:
1. Ask AI to draft a workflow goal and required operations.
2. Map each step to existing wrappers/examples.
3. Add prechecks and rollback/compensation for mutating operations.
4. Execute in controlled batches and validate output.
5. Keep the result as reusable C# code in source control.

## Typical Use Cases
- Content migration and bulk content updates
- Automated creation, update, and deletion of items
- Publication and versioning workflows
- Repetitive maintenance and cleanup tasks
- Data import/export and system integration pipelines

## Important Note
This is an actively evolving toolkit. Some scenarios may require customization for your implementation model, templates, and governance rules. The codebase is intentionally extensible so you can adapt and grow it per project.

## What It Includes
- Sitecore Authoring API (GraphQL)
- Sitecore Agent API (REST)
- Sitecore Edge API (GraphQL)
- SitecoreAI Content Transfer API and Item Transfer API (REST)
- Sitecore ItemService (REST)
- WordPress XML import helpers
- Optional Content Hub integration helpers (Content Hub API; service-based integration layer)
- Optional Bynder DAM integration helpers (Bynder API v4 REST)

## Documentation Structure For Contributors
- `README.md`: product overview, setup, and quick operational guidance.
- `AI/`: human-facing playbooks, templates, and checklists for implementation and review.
- `.github/skills/`: agent-invocable deep technical rules (placeholder/layout mechanics).
- `.github/copilot-instructions.md` / `CLAUDE.md`: entry points for GitHub Copilot and Claude Code.
- `.claude/skills/`: Claude Code skill wrappers pointing to `.github/skills/`.
- `Examples/`: executable examples aligned with playbooks.

Start points:
- `AI/README.md` for the documentation map.
- `.github/skills/sitecore-layout-xml/SKILL.md` for layout XML and placeholder rules.

## Quick Start
1. Create or update local settings in `appsettings.Local.json`.
2. Use `appsettings.example.json` as a template.
3. Choose an authentication method (see [Authentication Options](#authentication-options)):
   - Interactive SitecoreAI login (browser login, then pick an environment) — no configuration needed
   - JWT client credentials (`JwtClientId` + `JwtClientSecret`)
   - Sitecore CLI `user.json` (`XMCloudUserJsonPath`)
4. Run:
   - `dotnet build`
   - `dotnet run`

## Authentication Options
When you start the examples (`dotnet run`), the **Authentication mode** menu shows which settings
file was loaded and, per option, where the credentials come from and which host will be used:

```
Authentication mode:
Settings: C:\projects\SitecoreCommander\appsettings.Local.json
  1. Auto (recommended)
     tries option 3 first, then option 2 → Host: https://xmc-yourorg-yourproj-acceptance.sitecorecloud.io/
  2. JWT (JwtClientId/JwtClientSecret)
     JwtClientId/JwtClientSecret from appsettings, RestFullApiHostname → Host: https://xmcloudcm.localhost
  3. Sitecore CLI user.json
     C:\...\.sitecore\user.json, endpoint 'xmcloud-acc' → Host: https://xmc-yourorg-yourproj-acceptance.sitecorecloud.io/
  4. Interactive SitecoreAI login
     browser login, then pick an environment
```

| # | Mode | Credentials | Host | Best for |
|---|------|-------------|------|----------|
| 1 | Auto | Tries user.json (3), then JWT (2) | From user.json, else `RestFullApiHostname` | Default |
| 2 | JWT | `JwtClientId` + `JwtClientSecret` (client credentials) | `RestFullApiHostname` | Unattended automation, Agent API |
| 3 | Sitecore CLI user.json | `XMCloudUserJsonPath` + `EnvironmentName` endpoint (read-only, owned by the CLI) | `host` of that endpoint | Reusing an existing `dotnet sitecore cloud login` |
| 4 | Interactive SitecoreAI login | OAuth2 device code flow in the browser; tokens stored in SitecoreCommander's own `WritableUserJsonPath` (default `.sitecore/user.json`) | Picked after login (see below) | Developers without CLI/JWT setup, switching environments |

### Interactive SitecoreAI login (option 4)
Works like `dotnet sitecore cloud login` + `cloud environment connect`, without installing the CLI:

1. A browser opens on `https://auth.sitecorecloud.io/activate`; sign in and confirm the code shown in the console.
2. The target host is resolved (a host is always required):
   1. `SitecoreCommander:DeviceLoginHost` when configured (like the CLI's `--cm`);
   2. the token's tenant claim, when you picked a specific environment in the browser;
   3. otherwise the environments you have access to are listed via the XM Cloud Deploy API
      (`DeployApiBaseUrl`) and you pick one — a single environment is selected automatically;
   4. if none can be listed, you enter the instance URL manually.
3. Tokens and host are saved under the `xmCloud` endpoint (`DeviceLoginEndpointName`). Selecting
   option 4 always starts a fresh login. From code, reuse the stored login (with automatic token
   refresh) via `SitecoreCommander.Lib.Login.GetWritableSitecoreEnvironment()`, or start a login
   with `await SitecoreCommander.Login.DeviceCodeLogin.LoginAsync()`.

Optional settings (all have working defaults): `DeviceLoginHost`, `DeviceLoginEndpointName`,
`WritableUserJsonPath`, `DeployApiBaseUrl`, `CloudAuthority`, `CloudAudience`, `DeviceClientId`,
`DeviceScope`. See `appsettings.example.json` and `Examples/README.md`.

> The Edge API on the CM (`/sitecore/api/graph/edge`) still requires an `sc_apikey` (`ApiKey`) that
> belongs to the **selected** environment; a bearer token alone is not enough for Edge. Authoring,
> Agent, and Transfer APIs work with the token only.

### Create a valid user.json with Sitecore CLI
1. Install Sitecore CLI (if not already installed):
   - `dotnet tool install -g Sitecore.CLI`
2. Authenticate:
   - `dotnet sitecore cloud login`
3. Confirm the file exists at:
   - `%USERPROFILE%/.sitecore/user.json`
4. Point `SitecoreCommander:XMCloudUserJsonPath` to that file.

### Security
`.sitecore/user.json` (written by option 4) and `appsettings.Local.json` contain tokens/secrets and
are git-ignored; never commit them.

## Configuration Priority
1. `appsettings.Local.json`
2. Environment variables (if a key is not set in local settings)

## Content Transfer / Item Transfer APIs
The transfer APIs support content migration between two SitecoreAI environments. Content Transfer runs across source and destination environments to create `.raif` files, then Item Transfer consumes those `.raif` blobs in the destination database.

Required local settings:

```json
{
   "SitecoreCommander": {
      "TransferSourceHost": "source-environment.sitecorecloud.io",
      "TransferSourceAuthMode": "Auto",
      "TransferSourceJwtClientId": "source-automation-client-id",
      "TransferSourceJwtClientSecret": "source-automation-client-secret",
      "TransferSourceUserJsonEnvironmentName": "xmcloud-acc",
      "TransferSourceApiKey": "",
      "TransferDestinationHost": "destination-environment.sitecorecloud.io",
      "TransferDestinationAuthMode": "Auto",
      "TransferDestinationJwtClientId": "destination-automation-client-id",
      "TransferDestinationJwtClientSecret": "destination-automation-client-secret",
      "TransferDestinationUserJsonEnvironmentName": "xmcloud-acc",
      "TransferDestinationApiKey": "",
      "TransferDatabase": "master",
      "TransferItemPath": "/sitecore/content/Home",
      "TransferScope": "SingleItem",
      "TransferMergeStrategy": "KeepExistingItem"
   }
}
```

Notes:
- Use SitecoreAI Deploy environment automation credentials. The JWT audience is `https://api.sitecorecloud.io`.
- `TransferSourceAuthMode` / `TransferDestinationAuthMode` support: `Auto`, `Jwt`, `UserJson`, `ApiKey`.
- `Auto` resolution order:
  - Local host (`localhost` / `127.0.0.1`) + API key configured -> `ApiKey`
  - JWT credentials configured -> `Jwt`
  - Valid `XMCloudUserJsonPath` configured -> `UserJson`
  - API key configured -> `ApiKey`
- `UserJson` mode reads access token from `SitecoreCommander:XMCloudUserJsonPath` and can use `Transfer*UserJsonEnvironmentName` to select endpoint.
- `ApiKey` mode sends `sc_apikey` and is useful for local Sitecore CM scenarios.
- The caller must be an Organization Admin or Organization Owner.
- Ensure the destination parent chain exists with the same item IDs, or transfer from a common ancestor with `ItemAndDescendants`.
- `OverrideExistingTree` can delete an existing destination tree before writing transferred items.
- Chunk bytes must be forwarded exactly as received; do not decompress, decrypt, re-encode, or wrap them.
- The Item Transfer upload endpoint is intended only for small ad hoc `.raif` files under 100 MB. The primary workflow uses Content Transfer chunks.

## Notes
- `appsettings.Local.json` is intended for local values and should not be committed.
- Publish operations should be executed explicitly; avoid automatic publish after write operations.

## AI Agent Docs
The same documentation is used by GitHub Copilot and Claude Code:
- GitHub Copilot: `.github/copilot-instructions.md`, skills in `.github/skills/`.
- Claude Code: `CLAUDE.md` (imports the Copilot instructions), skills in `.claude/skills/` (thin
  wrappers that point to `.github/skills/`, so rules are maintained in one place).

Docs:
- `AI/AGENT_API_PLAYBOOK.md`
- `AI/AGENT_PROMPT_TEMPLATE.md`
- `AI/agent-api-index.json`
- `AI/README.md`
- `AI/DOCUMENTATION-VALIDATION.md`

## Troubleshooting
If Authoring API search returns Solr schema/index errors, verify that the relevant index is populated and up to date.
