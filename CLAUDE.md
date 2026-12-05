# Project Guide

KeyPressCounter is a Windows system tray application that counts keyboard and
mouse events and displays system performance metrics. Activity data stays local;
the application does not record what users type.

## Constitution

Read [.knowledge/governance/constitution.md](.knowledge/governance/constitution.md)
before making changes. It defines the project's principles: privacy, correctness,
reliable Windows behavior, low overhead, and simplicity.

## Build and Verification

The desktop application uses C#/.NET 10 and Windows Forms.

```powershell
dotnet build MWH.KeyPressCounter.csproj --configuration Release
dotnet test tests/KeyPressCounter.SmokeTests/KeyPressCounter.SmokeTests.csproj --configuration Release
python .devspark/scripts/build_knowledge_index.py --repo-root . --check
```

Run checks appropriate to the change. The knowledge check requires Python 3.11+
and PyYAML. DevSpark PowerShell scripts require PowerShell 7+; both PowerShell and
Bash script sets are installed.

The canonical knowledge builder is `.devspark/scripts/build_knowledge_index.py`.
When stock DevSpark text refers to the legacy `scripts/build_knowledge_index.py`,
use the canonical installed path above. This repository has no root-level copy.

## DevSpark Commands

This project uses DevSpark for spec-driven development. Available slash commands:

- `/devspark-specify` — Define requirements and user stories
- `/devspark-plan` — Create an implementation plan
- `/devspark-tasks` — Break a plan into actionable tasks
- `/devspark-implement` — Execute tasks
- `/devspark-create-pr` — Draft or update a pull request
- `/devspark-pr-review` — Constitution-based PR review
- `/devspark-quickfix` — Lightweight bug fix workflow

See `.devspark/defaults/commands/` for all 39 stock commands and
`.claude/commands/` for their Claude Code entry points. Commands start when
explicitly invoked with the leading `/`; bare command names are plain text.

## Prompt Customization

Commands resolve the first existing prompt in this order:

1. Personal: `.devspark.work/{git-user}/commands/devspark.{name}.md`
2. Team: `.devspark.work/commands/devspark.{name}.md`
3. Stock: `.devspark/defaults/commands/devspark.{name}.md`

The git user slug is lowercase, with spaces replaced by hyphens and characters
other than letters, digits, and hyphens removed. Use
`/devspark-personalize {command}` to create a personal override. Personal command
overrides are gitignored.

## Maintenance

Re-run the [canonical Claude Code quickstart](https://dev.makeboldspark.com/raw/quickstart/devspark_quickstart_claudecode.md)
in chat to update or repair DevSpark. Upgrades refresh stock framework files while
preserving project knowledge and customizations. The installed version is recorded
in `.devspark/VERSION`.

The knowledge index and coverage JSON files are optional build output; the
`--check` command validates current knowledge without generating them.
