"""Retain artifact sets by workflow, branch, channel, target, and kind."""

import json
import os
import re
import sys
from collections import Counter
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen

SEGMENT = r"([a-z0-9]+(?:-[a-z0-9]+)*)"
NAME = re.compile(rf"vibe--{SEGMENT}--{SEGMENT}--{SEGMENT}--([a-f0-9]{{40}})")
REPO = os.environ["GITHUB_REPOSITORY"]
RUN_ID = int(os.environ["GITHUB_RUN_ID"])
ROOT = f"{os.environ.get('GITHUB_API_URL', 'https://api.github.com')}/repos/{REPO}"
HEADERS = {
    "Authorization": f"Bearer {os.environ['GH_TOKEN']}",
    "Accept": "application/vnd.github+json",
    "X-GitHub-Api-Version": "2022-11-28",
}


def api(path, method="GET"):
    with urlopen(Request(ROOT + path, headers=HEADERS, method=method), timeout=30) as response:
        return json.load(response) if method == "GET" else None


def paginate(path, key):
    page = 1
    while True:
        separator = "&" if "?" in path else "?"
        items = api(f"{path}{separator}per_page=100&page={page}")[key]
        yield from items
        if len(items) < 100:
            return
        page += 1


def belongs_to_branch(run, current):
    """Require the same source repository and branch, including on forked runs."""
    repository_id = current["repository"]["id"]
    return (
        run["head_branch"] == current["head_branch"]
        and (run.get("head_repository") or {}).get("id") == repository_id
    )


def verify_replacements(expected):
    """Fail before deletion if any required replacement is missing or ambiguous."""
    path = f"/actions/runs/{RUN_ID}/artifacts"
    uploaded = Counter(
        item["name"]
        for item in paginate(path, "artifacts")
        if not item["expired"] and item["size_in_bytes"] > 0
    )
    missing = sorted(name for name in expected if uploaded[name] != 1)
    if missing:
        raise RuntimeError(f"Expected one available artifact for each replacement: {missing}")


def deletion_candidates(current, slots):
    """Select superseded slots and defer if another producer may be using them."""
    artifacts = []
    for artifact in paginate("/actions/artifacts", "artifacts"):
        match = NAME.fullmatch(artifact["name"])
        run = artifact.get("workflow_run") or {}
        if (
            not artifact["expired"]
            and run.get("id") not in (None, RUN_ID)
            and run.get("head_branch") == current["head_branch"]
            and run.get("head_repository_id") == current["repository"]["id"]
            and match
            and match[4] == run.get("head_sha")
            and match.group(1, 2, 3) in slots
        ):
            artifacts.append(artifact)
    if not artifacts:
        return []

    query = urlencode({"branch": current["head_branch"]})
    path = f"/actions/workflows/{current['workflow_id']}/runs?{query}"
    older_ids = set()
    for run in paginate(path, "workflow_runs"):
        if not belongs_to_branch(run, current) or run["id"] == RUN_ID:
            continue
        if run["status"] != "completed" or (
            run["run_number"] > current["run_number"] and run["conclusion"] == "success"
        ):
            print("Another producer is active or newer; leaving artifacts unchanged.")
            return []
        if run["run_number"] < current["run_number"]:
            older_ids.add(run["id"])
    return [item for item in artifacts if item["workflow_run"]["id"] in older_ids]


def main():
    expected_names = os.environ["EXPECTED_ARTIFACT_NAMES"].split()
    if not expected_names or len(expected_names) != len(set(expected_names)):
        raise RuntimeError("Supply a nonempty set of distinct expected artifact names")

    current = api(f"/actions/runs/{RUN_ID}")
    if os.environ["GITHUB_REF_TYPE"] != "branch" or not belongs_to_branch(current, current):
        print("Artifact cleanup applies to branch runs in this repository.")
        return

    slots = set()
    for name in expected_names:
        match = NAME.fullmatch(name)
        if not match or match[4] != current["head_sha"]:
            raise RuntimeError(f"Invalid artifact name for the current source commit: {name}")
        slots.add(match.group(1, 2, 3))

    verify_replacements(expected_names)
    for artifact in deletion_candidates(current, slots):
        verify_replacements(expected_names)
        try:
            api(f"/actions/artifacts/{artifact['id']}", "DELETE")
        except HTTPError as error:
            if error.code in (404, 410):
                continue
            raise
        print(f"Deleted superseded artifact {artifact['name']}")


if __name__ == "__main__":
    try:
        main()
    except (RuntimeError, HTTPError) as error:
        sys.exit(str(error))
