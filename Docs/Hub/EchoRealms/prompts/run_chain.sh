#!/usr/bin/env bash
# Usage: run_chain.sh B2 B3 B4 ...  Runs Codex Sol packages serially; stops on FAIL or no result.
R="C:/Users/pontu/Desktop/GameDev_repo/Dungeon-Game"
D="$R/Docs/Hub/EchoRealms"
cd "$R" || exit 1
for P in "$@"; do
  echo "[chain] start $P $(date +%H:%M)"
  cat "$D/prompts/sol_common_header.md" "$D/prompts/sol_$P.md" > "$D/prompts/_full_$P.md"
  codex exec -C "$R" -m "${CODEX_MODEL:-gpt-6-luna}" -c model_reasoning_effort=high -s workspace-write -c approval_policy="never" \
    --add-dir "C:/Users/pontu/.claude/skills/shifting-reliquary" --add-dir "D:/GameAssets/catalog" --skip-git-repo-check \
    -o "$D/logs/sol_${P}_last.md" - < "$D/prompts/_full_$P.md" > "$D/logs/sol_${P}_run.log" 2>&1
  rc=$?
  first=$(head -1 "$D/logs/sol_${P}_last.md" 2>/dev/null)
  echo "[chain] end $P rc=$rc first='$first' $(date +%H:%M)"
  case "$first" in *"RESULT: PASS"*) ;; *) echo "[chain] STOP after $P"; exit 2;; esac
done
echo "[chain] ALL DONE"
