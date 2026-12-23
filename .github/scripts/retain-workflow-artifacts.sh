#!/usr/bin/env bash
set -euo pipefail

# Preserve every artifact from the current successful packaging run.
count=$(gh api "repos/$GITHUB_REPOSITORY/actions/runs/$GITHUB_RUN_ID/artifacts" --jq '.total_count')
if (( count == 0 )); then
  echo 'No artifacts in this run; refusing to remove earlier artifacts.' >&2
  exit 1
fi

# Workflow concurrency serializes runs. Only remove artifacts from older,
# completed runs of this same workflow; GitHub Releases are unaffected.
gh api --paginate "repos/$GITHUB_REPOSITORY/actions/workflows/$WORKFLOW_FILE/runs?per_page=100" |
  jq -r --argjson run "$GITHUB_RUN_NUMBER" '.workflow_runs[] | select(.status == "completed" and .run_number < $run) | .id' |
  while IFS= read -r run_id; do
    gh api --paginate "repos/$GITHUB_REPOSITORY/actions/runs/$run_id/artifacts?per_page=100" --jq '.artifacts[].id' |
      while IFS= read -r artifact_id; do
        gh api --method DELETE "repos/$GITHUB_REPOSITORY/actions/artifacts/$artifact_id"
      done
  done
