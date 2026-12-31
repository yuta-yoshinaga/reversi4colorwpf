---
trigger: always_on
---
# C# Rules

- Preserve existing tabs, spaces, byte order marks, and line endings. Do not reformat legacy files as a whole.
- Keep `Model/` free of WPF types and use C# 7.3 syntax supported by both `net461` and `net10.0`.
- Run `bash scripts/lint.sh` and `bash scripts/test.sh` after C# changes.
- Use TDD: write a failing test, make it pass, then refactor.
- Keep tests deterministic. Do not depend on reset randomness or CPU move selection.
- Write expected values directly in tests. `ReversiConst` is reachable from them because the model is linked in, but using it would hide a wrong constant.
- Run the changed-line coverage gate for C# changes.
