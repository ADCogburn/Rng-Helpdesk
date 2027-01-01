# PR previews

Every same-repo pull request gets a live preview at its own `workers.dev` address
(`.github/workflows/preview.yml`), posted as one comment on the PR. It stays up while the PR is
open and is deleted when the PR closes. Production is never touched.

- It uses Cloudflare Worker Previews (`wrangler preview --name pr-<n>`) on a separate Worker,
  `rnghelpdesk-preview` (`deploy/cloudflare/wrangler.preview.jsonc`), reusing `src/index.ts`.
  Each Preview gets its own Durable Object namespace and container app.
- The container is `Dockerfile.preview`: the PR's API in Development mode plus a throwaway
  Postgres (`deploy/preview/entrypoint.sh`). CI writes an idempotent EF migration script to
  `deploy/preview/migrate.sql` (git-ignored) before the image is built; the entrypoint applies it,
  starts the API (Development seeds `admin` / `password`, Owner) and seeds three members and six
  point changes (`deploy/preview/seed.sh`). Data lives on the container disk, so it is reseeded
  whenever the container starts again after sleeping (10 minutes idle).
- The Preview has no secrets and no production settings: the Worker passes no JWT key or
  connection string (the entrypoint makes its own), and Discord, Wise Old Man, Dink and the
  newsletter are unconfigured, so nothing is sent anywhere.
- Fork PRs get no preview, because their code would get the Cloudflare token.
- Uses the deploy's `CLOUDFLARE_API_TOKEN` and `CLOUDFLARE_ACCOUNT_ID` secrets. To preview
  something that needs other data, extend `seed.sh`.
- History: the first version ran the stack on a GitHub runner behind a quick tunnel (see the
  commits on PR 252). It held a CI job open, so it was replaced.
