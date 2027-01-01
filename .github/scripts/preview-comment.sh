#!/usr/bin/env bash
# Creates or updates the PR's single preview comment (the one containing <!-- rng-preview -->).
# Usage: preview-comment.sh <markdown file>. Needs GH_TOKEN, PR and GITHUB_REPOSITORY.
set -euo pipefail
id=$(gh api "repos/$GITHUB_REPOSITORY/issues/$PR/comments?per_page=100" \
  --jq '[.[] | select(.body | contains("<!-- rng-preview -->"))][0].id // empty')
if [ -n "$id" ]; then
  gh api -X PATCH "repos/$GITHUB_REPOSITORY/issues/comments/$id" -F body=@"$1" >/dev/null
else
  gh api -X POST "repos/$GITHUB_REPOSITORY/issues/$PR/comments" -F body=@"$1" >/dev/null
fi
