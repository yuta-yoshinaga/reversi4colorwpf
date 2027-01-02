# Reversi4ColorWpf

## Overview

Reversi4ColorWpf is a four-color Reversi game for WPF on .NET 10. Black is player 1, white is player 2, blue is player 3, and red is player 4. There is no web server.

## Required tools

- Docker, or a host .NET 10 SDK. `global.json` is the only place that names the SDK version; `scripts/dotnet.sh` uses the host only when it fits that file, otherwise it uses the matching Docker image.
- Bash, Python 3, jq, and git for repository scripts and hooks.
- Windows 10 version 1607 or later, 64 bit, is required to run the self-contained app. .NET does not need to be installed. Visual Studio is not required; Inno Setup 6 on Windows is required to build the installer.

## Commands

```sh
bash scripts/lint.sh
bash scripts/test.sh
bash scripts/test.sh --filter FullyQualifiedName~MyReversiTest
bash .claude/skills/coverage-gate/scripts/coverage-gate.sh
bash scripts/hooks-test.sh
scripts/shared-hooks.sh check
.claude/receipt-check.sh
```

## Architecture

- `Reversi4ColorWpf/Model/` contains the game model. `MyReversi` owns the board, legal moves, counts, and history; `ReversiPlay` runs turn and CPU play; `ReversiSearch` searches CPU moves, `ReversiCursor` tracks keyboard selection, and `ReversiTheme` defines display themes; `ReversiSetting` stores game and display settings; `ReversiRecord` and `ReversiSave` store CPU results and unfinished games in `Record.xml` and `Save.xml` next to `AppSetting.xml`; `ReversiConst` defines game constants; `ReversiPoint` stores board coordinates; `ReversiHistory` stores a move and its color; `ReversiAnz` stores move analysis; and `HslColor` converts HSL and RGB colors.
- `Model/ReversiUpdater` checks GitHub Releases; `UpdateHost` connects it to WPF, and `App.OnStartup` starts the check after the main window renders. The installer asset name, digest, tag form, and `/UPDATE=1` are release contracts and must never change.
- `MainWindow` is the game window and `SettingWindow` edits settings. `ReversiPlay` calls the window through the `viewMsgDlg`, `drawSingle`, `curColMsg`, `curStsMsg`, `moves`, `lastMove`, and `gameResult` delegates. Call `ReversiPlay` only from a `Task`; its lock is held while UI callbacks wait for the dispatcher.
- `tools/WindowTest` builds the WPF app and exercises the real windows. `Reversi4ColorWpf.Tests` links `Model/*.cs` and runs on .NET 10. Keep WPF types out of `Model/`; use C# 14 without setting `LangVersion`. Raise all projects together at a new major .NET version; `.claude/hooks/dotnet-version.test.sh` checks this.
- SDK default globs include source files; do not register files manually.
- The namespace is `Reversi4colorWpf` (lowercase `c`), unlike the `Reversi4ColorWpf` directory and assembly name.

## Testing

Tests use xUnit in `Reversi4ColorWpf.Tests/`. Keep tests deterministic. Set board positions with `setMasuStsForcibly` and recalculate with `AnalysisReversi`. `ReversiPlay`'s `Random` cannot be replaced. Write expected values directly. The changed-line coverage gate requires 80% coverage per changed in-scope file.

## Self-review checklist

1. Run `bash scripts/lint.sh` and `bash scripts/test.sh` for C# or XAML changes.
2. Run the coverage gate for changes in `Model/`.
3. Run `bash scripts/hooks-test.sh` for hook, workflow, or repository instruction changes.
4. `tools/WindowTest` plays a few moves in the real window; its pictures are the `screen` artifact. Look at them after a change to the windows. Say so when a change to the forms was not tried by hand on Windows.
5. Review the diff for unintended files and confirm documented paths and commands exist.

## CI

`.github/workflows/ci.yml` runs four jobs: Hook Tests, Lint, Tests, and Windows App. Windows App is the only one that publishes the self-contained `Reversi4ColorWpf.csproj` with `scripts/build-app.ps1`; `scripts/build-app.ps1 -Version` stamps the version into the executable. `scripts/smoke-app.ps1` checks only that its window opens. Windows App also builds the installer, and `scripts/test-installer.ps1` installs, updates, starts, and uninstalls it. That script runs only in CI because it changes Windows for the current user. It also lets the installed app update itself with its own windows; `tools/WindowTest/FakeGitHub.cs` answers for GitHub through `HTTPS_PROXY`, so the app has no switch for tests. The other scripts that start the app set `HTTPS_PROXY` to a closed port, so CI never asks GitHub. Windows App also runs `tools/WindowTest`, which plays a few moves in the real window; its pictures are the `screen` artifact. Look at them after a change to the windows. Its `app`, `installer`, and `screen` artifacts are retained for 14 days. `scripts/lint.sh` builds `tools/WindowTest` and the tests on Linux as a compile check. `develop` and `master` require these four jobs and the CodeQL checks (`Analyze (csharp, none)` and `CodeQL`) to pass. When a job is renamed, change the required checks in the branch protection and in `merge-gate.sh` too. `develop` also requires Build API Docs; do not require it on `master` because it does not run for pull requests targeting `master`. Administrators can still bypass them; do not do that without an explicit instruction.

The default `GITHUB_TOKEN` permission is read-only. A workflow that writes must declare its own `permissions`. Dependabot opens security fixes. `renovate.json` configures the other updates (Mondays, against `develop`): NuGet packages, GitHub Actions, the SDK in `global.json`, and Doxygen in `.github/workflows/api-docs.yml`. Doxygen updates are grouped and need a person to merge them; its pull request changes the release and `DOXYGEN_SHA256` together. GitHub merges the minor and patch updates by itself when the required checks pass; major updates and the actions of `release-tag.yml` wait for a person. Only .NET versions with long-term support are offered, and a new one also needs a higher `TargetFramework` in every project. It works only while the Renovate app has access to this repository. The app holds .NET itself, so its security fixes reach the players only with a release: merge `develop` into `master` after an update of the SDK.

## Git workflow

- The commit hooks refuse `git commit -a`, `-p`, `--interactive`, and a commit with paths: run `git add <file>` first. A commit while C#, XAML, or project files are changed runs `scripts/lint.sh`.
- `develop` is the default branch and the target for pull requests.
- Pushes, pull requests, and merges require an explicit instruction in the current session.
- A push to `master` creates a version tag without a `v` prefix and a GitHub Release (`.github/workflows/release-tag.yml`). Confirm a merge into `master` separately with the user. No pull request check tries this workflow. The zip from `scripts/package-app.sh` and installer from `scripts/build-installer.ps1` are both built and tested before the tag exists. `immutableCreate` prevents a release without the files. The release is a draft until its files are uploaded; after a failed run, delete the draft and rerun.
- `.github/workflows/api-docs.yml` generates API documentation from comments with `Doxygen/Doxyfile.doxy` and publishes it to https://yuta-yoshinaga.github.io/reversi4colorwpf/ on every push to `develop`; pull requests only generate it. Existing comments have many deficiencies, so warnings do not fail the build, but add explanations to new members. Do not commit `Doxygen/html/`.
- Never change the `AppId` in `installer/Reversi4ColorWpf.iss`.
- Shared hooks are copies from `repo-standards`. Do not fix their copies here; use `scripts/shared-hooks.sh sync <SHA>` with the source commit.
- In this repository, some files of `Model/` are copies of reversiform and reversi4colorform; `scripts/check_design.py` of repo-standards has the list, and CI fails when one differs from `develop` there. Change them in the source, then run `check_design.py sync reversi4colorwpf`.

## Commit message format

Use Conventional Commits: `<type>[optional scope]: <description>`. Use a lowercase imperative description without a trailing period. Common types are `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, and `chore`. Mark breaking changes with `!` or a `BREAKING CHANGE:` footer.

## Core principles

- Find the root cause and keep changes focused.
- Add or update a unit test with implementation changes.
- Keep tests deterministic and make failures easy to understand.
- Preserve existing file encoding, byte order mark, line endings, tabs, and spacing when editing legacy files.

## Skill routing

- Coverage analysis and coverage improvement: `.claude/skills/coverage-gate/SKILL.md`.
- Preparing and landing a pull request: `.claude/skills/land-pr/SKILL.md`. Merge only after an explicit instruction in the current session.
- Demonstrating that a test catches a regression: `.claude/skills/mutation-proof/SKILL.md`.
- Reviewing tests for assertions that pass without checking behavior: `vacuous-test-hunter` agent.
- C# development rules: `.claude/rules/csharp.md`.
- Repository acceptance check: run `.claude/receipt-check.sh` directly. `dele-receipt` checks only Go and frontend changes, so it reports `ok` for broken C#.
