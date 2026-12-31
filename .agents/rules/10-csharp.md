---
trigger: always_on
---
# C# Rules

- Preserve existing tabs, spaces, byte order marks, and line endings. Do not reformat legacy files as a whole.
- Keep `Model/` free of WPF types. The app and its projects use .NET 10 and C# 14; do not set `LangVersion`.
- Run `bash scripts/lint.sh` and `bash scripts/test.sh` after C# changes.
- Use TDD: write a failing test, make it pass, then refactor.
- Keep tests deterministic. Do not depend on reset randomness or CPU move selection.
- Write expected values directly in tests. `ReversiConst` is reachable from them because the model is linked in, but using it would hide a wrong constant.
- Run the changed-line coverage gate for C# changes.
- The SDK version is defined only in `global.json`; raise all projects together when moving to a new major .NET version.
- SDK projects use default globs; do not register source files manually.
