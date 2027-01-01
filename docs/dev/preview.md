# PR previews

Every same-repo pull request gets a live preview (`.github/workflows/preview.yml`). It is ephemeral:
nothing is deployed to Cloudflare and production is never touched.

- The workflow starts a throwaway Postgres, applies the migrations, runs the PR's API in
  `Development` (seeds `admin` / `password`, Owner), seeds three members and six point changes
  (`deploy/preview/seed.sh`), builds `web/`, and serves both from one origin
  (`deploy/preview/serve.mjs`: static files plus `/api/*` with the prefix stripped).
- A Cloudflare quick tunnel (`trycloudflare.com`, no account or secrets) gives it a public URL. The
  workflow posts that URL in a single comment on the PR (`.github/scripts/preview-comment.sh`).
- Discord, Wise Old Man, Dink and the newsletter are unconfigured, so nothing is sent anywhere.
  The JWT key is random per run.
- The preview lives while the job runs: until the PR closes (the closed run cancels it and marks the
  comment stopped), the next push (a new run and a new URL), or about 2 hours (job timeout).
- Fork PRs get no preview, since their code would run on the runner.
- To preview something that needs other data, extend `seed.sh`.
