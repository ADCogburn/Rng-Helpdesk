// Optional secrets that `wrangler types` can't infer (only `secrets.required` is generated).
// Merges into the global Env that worker-configuration.d.ts declares.
interface Env {
  BOOTSTRAP_OWNER_DISCORD_ID?: string
  BOOTSTRAP_OWNER_USERNAME?: string
  BOOTSTRAP_OWNER_PASSWORD?: string
}
