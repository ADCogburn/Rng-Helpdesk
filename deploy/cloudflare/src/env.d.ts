// Optional secrets that `wrangler types` can't infer (only `secrets.required` is generated).
// Merges into the global Env that worker-configuration.d.ts declares.
interface Env {
  BOOTSTRAP_OWNER_DISCORD_ID?: string
  BOOTSTRAP_OWNER_USERNAME?: string
  BOOTSTRAP_OWNER_PASSWORD?: string
  DISCORD_PUBLIC_KEY?: string
  DISCORD_APPLICATION_ID?: string
  DISCORD_BOT_TOKEN?: string
  DISCORD_REVIEW_CHANNEL_ID?: string
  DISCORD_GUILD_ID?: string
  DISCORD_NEWS_CHANNEL_ID?: string
  EXPORT_TRIGGER_KEY?: string
  WOM_API_KEY?: string
  WOM_GROUP_ID?: string
  WOM_GROUP_VERIFICATION_CODE?: string
}
