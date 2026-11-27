# SitecoreCommander - Claude Code Instructions

The project instructions are shared with GitHub Copilot and maintained in one place:

@.github/copilot-instructions.md

## Claude Code Specifics
- Skills: `.claude/skills/` contains thin wrappers; the actual rules live in `.github/skills/`. Edit the
  `.github/skills/` files, not the wrappers.
- Start with `AI/README.md` for the documentation map and `AI/AGENT_API_PLAYBOOK.md` for API/auth selection.
- If `dotnet build` fails because `bin/Debug/net8.0/SitecoreCommander.exe` is locked (the app is still
  running), do not kill the user's process; verify compilation with `dotnet build -o <temp folder>` instead.
- User-facing console text in the code is English.
