# Sitecore API Helpers - Copilot Instructions

This repository contains tooling and automation workflows for Sitecore XM/SXA modernization, including headless migration, content transformation, and API-driven operations.

These instructions are shared by GitHub Copilot and Claude Code (`CLAUDE.md` imports this file). Keep them tool-neutral.

## For Contributors
- Documentation map: `AI/README.md`
- Agent playbooks: `AI/AGENT_API_PLAYBOOK.md`, `AI/AGENT_PROMPT_TEMPLATE.md`
- Machine-readable API/auth index: `AI/agent-api-index.json`
- Skill docs: `.github/skills/sitecore-layout-xml/SKILL.md` (single source; `.claude/skills/` only wraps it)
- Validation and open questions: `AI/DOCUMENTATION-VALIDATION.md`

## Build And Run
- `dotnet build`, `dotnet run` (interactive example menu: auth mode, then API module).
- Settings come from `appsettings.Local.json` (git-ignored); template: `appsettings.example.json`.

## Authentication Guidelines
- Auth profiles: `authoring-cli` (Sitecore CLI user.json, read-only), `interactive` (SitecoreCommander's own device code login, `Login/DeviceCodeLogin.cs`), `jwt` (client credentials). See `AI/AGENT_API_PLAYBOOK.md`.
- When using CLI user.json authentication in this app, ensure connection validation clearly catches expired token scenarios.
- Never store or derive an empty/broken host (`https://xmc-.sitecorecloud.io`). Organization-level logins have no tenant claim; the host comes from `DeviceLoginHost`, the Deploy API environment picker, or manual input.
- Edge (`/sitecore/api/graph/edge`) needs an `sc_apikey` for the selected environment; prefer Authoring API reads (bearer token only) in shared flows such as test data setup.
- Never commit `appsettings.Local.json` or `.sitecore/user.json` (tokens/secrets).

## Operational Rules
- Do not auto-publish after write operations; publish is an explicit step.
- Ask for confirmation before destructive operations (delete, bulk update, unpublish).
