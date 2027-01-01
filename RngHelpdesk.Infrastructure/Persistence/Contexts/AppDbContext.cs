using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder model)
    {
        ConfigureEventStore(model);
        ConfigureProjections(model);
        ConfigureIdentity(model);
        ConfigurePoints(model);
        ConfigureDink(model);
        ConfigureGuides(model);
    }

    private static void ConfigureEventStore(ModelBuilder model)
    {
        model.Entity<EventStreamRow>(e =>
        {
            e.ToTable("event_streams", "eventstore");
            e.HasKey(x => new { x.StreamType, x.StreamId });

            e.Property(x => x.StreamType).IsRequired();
            e.Property(x => x.StreamId).IsRequired();
            e.Property(x => x.CurrentVersion).IsRequired();

            e.Property(x => x.CreatedUtc)
                .HasColumnType("timestamp with time zone")
                .IsRequired();

            e.Property(x => x.UpdatedUtc)
                .HasColumnType("timestamp with time zone")
                .IsRequired();
        });

        model.Entity<EventRecordRow>(e =>
        {
            e.ToTable("event_store", "eventstore");
            e.HasKey(x => x.GlobalPosition);

            e.HasIndex(x => new { x.StreamType, x.StreamId, x.StreamVersion })
                .IsUnique();

            e.HasIndex(x => x.GlobalPosition).IsUnique();

            e.Property(x => x.EventType).IsRequired();
            e.Property(x => x.StreamType).IsRequired();

            e.Property(x => x.Payload)
                .HasColumnType("jsonb")
                .IsRequired();

            e.Property(x => x.Metadata)
                .HasColumnType("jsonb")
                .IsRequired();

            e.Property(x => x.OccurredUtc)
                .HasColumnType("timestamp with time zone")
                .IsRequired();

            e.Property(x => x.RecordedUtc)
                .HasColumnType("timestamp with time zone")
                .IsRequired();
        });
    }

    private static void ConfigureProjections(ModelBuilder model)
    {
        model.Entity<ProjectionCheckpointRow>(e =>
        {
            e.ToTable("projection_checkpoints", "projections");
            e.HasKey(x => x.ProjectionName);

            e.Property(x => x.LastPosition).IsRequired();

            e.Property(x => x.UpdatedUtc)
                .HasColumnType("timestamp with time zone")
                .IsRequired();
        });
    }

    private static void ConfigureIdentity(ModelBuilder model)
    {
        model.Entity<AuthUserRow>(e =>
        {
            e.ToTable("auth_users", "identity");
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).ValueGeneratedNever();

            e.Property(x => x.Username).IsRequired();
            e.Property(x => x.NormalizedUsername).IsRequired();
            e.HasIndex(x => x.NormalizedUsername).IsUnique();
            e.Property(x => x.PasswordHash).IsRequired();
        });

        model.Entity<SignInNameChangeRow>(e =>
        {
            e.ToTable("sign_in_name_changes", "identity");
            e.HasKey(x => x.Id);

            e.Property(x => x.OldUsername).IsRequired();
            e.Property(x => x.NormalizedOldUsername).IsRequired();
            e.Property(x => x.NewUsername).IsRequired();

            e.Property(x => x.ChangedUtc)
                .HasColumnType("timestamp with time zone")
                .IsRequired();

            e.HasIndex(x => x.UserId);
            e.HasIndex(x => new { x.NormalizedOldUsername, x.ChangedUtc });
        });
    }

    private static void ConfigurePoints(ModelBuilder model)
    {
        model.Entity<RankThresholdRow>(e =>
        {
            e.ToTable("rank_thresholds", "points");
            e.HasKey(x => x.Id);

            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.Name).IsRequired();
            e.Property(x => x.PointsRequired).IsRequired();
            e.Property(x => x.IsStaff).IsRequired();
            e.Property(x => x.IconName);

            e.HasIndex(x => x.Name).IsUnique();

            // Point ranks order by points, so two cannot share a threshold. Staff guides are unconstrained.
            e.HasIndex(x => x.PointsRequired)
                .IsUnique()
                .HasFilter("\"IsStaff\" = false");
        });
    }

    private static void ConfigureDink(ModelBuilder model)
    {
        model.Entity<DinkConfigRow>(e =>
        {
            e.ToTable("dink_config", "dink");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Json).HasColumnType("jsonb").IsRequired();
            e.Property(x => x.UpdatedUtc).HasColumnType("timestamp with time zone").IsRequired();
        });

        model.Entity<DinkTokenRow>(e =>
        {
            e.ToTable("ingest_token", "dink");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.TokenHash).IsRequired();
            e.Property(x => x.RotatedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<DinkPrimaryWebhookRow>(e =>
        {
            e.ToTable("primary_webhook", "dink");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.WebhookUrl).IsRequired();
        });

        model.Entity<DinkTypeWebhookRow>(e =>
        {
            e.ToTable("type_webhooks", "dink");
            e.HasKey(x => x.Type);
            e.Property(x => x.Type).HasMaxLength(50);
            e.Property(x => x.WebhookUrl).IsRequired();
        });

        model.Entity<DinkAccountBindingRow>(e =>
        {
            e.ToTable("account_bindings", "dink");
            e.HasKey(x => x.Rsn);
            e.Property(x => x.AccountHash).IsRequired();
            e.Property(x => x.BoundUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<DinkRequestLogRow>(e =>
        {
            e.ToTable("request_log", "dink");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.ReceivedUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.Reason).IsRequired();
            e.Property(x => x.Outcome).IsRequired();
            e.Property(x => x.PayloadJson).HasColumnType("jsonb");
            e.HasIndex(x => x.ReceivedUtc);
            e.HasIndex(x => x.Outcome);
        });

        model.Entity<BigDropRow>(e =>
        {
            e.ToTable("big_drops", "dink");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.RecordedUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.Rsn).IsRequired();
            e.Property(x => x.ItemName).IsRequired();
            e.HasIndex(x => x.RecordedUtc);
        });

        model.Entity<ApplicationRow>(e =>
        {
            e.ToTable("applications", "discord");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.DiscordUsername).IsRequired();
            e.Property(x => x.Rsns).IsRequired();
            e.Property(x => x.FavoriteBoss).IsRequired();
            e.Property(x => x.Interests).IsRequired();
            e.Property(x => x.HowFound).IsRequired();
            e.Property(x => x.Status).IsRequired();
            e.Property(x => x.CreatedUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.DecidedUtc).HasColumnType("timestamp with time zone");
            // One open application per Discord ID.
            e.HasIndex(x => x.DiscordId).IsUnique().HasFilter("\"Status\" = 'Pending'");
        });

        model.Entity<PointRequestRow>(e =>
        {
            e.ToTable("point_requests", "discord");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.DiscordUsername).IsRequired();
            e.Property(x => x.Description).IsRequired();
            e.Property(x => x.Status).IsRequired();
            e.Property(x => x.CreatedUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.DecidedUtc).HasColumnType("timestamp with time zone");
            e.HasIndex(x => new { x.DiscordId, x.Status });
        });

        model.Entity<ClanEventRow>(e =>
        {
            e.ToTable("events", "events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.Name).IsRequired();
            e.Property(x => x.Description).IsRequired();
            e.Property(x => x.Category).IsRequired();
            e.Property(x => x.Metrics).IsRequired();
            e.Property(x => x.Status).IsRequired();
            e.Property(x => x.StartUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.EndUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.CreatedUtc).HasColumnType("timestamp with time zone");
            e.HasIndex(x => x.Status);
        });

        model.Entity<ClanEventParticipantRow>(e =>
        {
            e.ToTable("participants", "events");
            e.HasKey(x => new { x.EventId, x.UserId });
            e.Property(x => x.EnrolledUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.ReachedTargetUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.PointsAppliedUtc).HasColumnType("timestamp with time zone");
            e.HasOne<ClanEventRow>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<WomCompetitionRow>(e =>
        {
            e.ToTable("wom_competitions", "events");
            e.HasKey(x => new { x.EventId, x.Metric });
            e.Property(x => x.LastAttemptUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.DeletedUtc).HasColumnType("timestamp with time zone");
            e.HasOne<ClanEventRow>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<DiscordEventRow>(e =>
        {
            e.ToTable("discord_events", "events");
            e.HasKey(x => x.EventId);
            e.Property(x => x.EventId).ValueGeneratedNever();
            e.Property(x => x.LastAttemptUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.DoneUtc).HasColumnType("timestamp with time zone");
            e.HasOne<ClanEventRow>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<ItemIconRow>(e =>
        {
            e.ToTable("item_icons", "dink");
            e.HasKey(x => x.ItemId);
            e.Property(x => x.ItemId).ValueGeneratedNever();
            e.Property(x => x.Content).IsRequired();
            e.Property(x => x.ContentType).IsRequired();
            e.Property(x => x.FetchedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<NpcImageRow>(e =>
        {
            e.ToTable("npc_images", "dink");
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).ValueGeneratedNever();
            e.Property(x => x.Content).IsRequired();
            e.Property(x => x.ContentType).IsRequired();
            e.Property(x => x.FetchedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<NewsletterRow>(e =>
        {
            e.ToTable("newsletters", "discord");
            e.HasKey(x => x.Month);
            e.Property(x => x.Month).ValueGeneratedNever();
            e.Property(x => x.Title).IsRequired().HasMaxLength(256);
            e.Property(x => x.Body).IsRequired();
            e.Property(x => x.Status).IsRequired().HasMaxLength(16);
            e.Property(x => x.CreatedUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.EditedUtc).HasColumnType("timestamp with time zone");
            e.Property(x => x.PostedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<ExportRunRow>(e =>
        {
            e.ToTable("export_runs", "discord");
            e.HasKey(x => x.Month);
            e.Property(x => x.Month).ValueGeneratedNever();
            e.Property(x => x.StartedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<ActivitySettingsRow>(e =>
        {
            e.ToTable("activity_settings", "points");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.UpdatedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<ActivityAwardRow>(e =>
        {
            e.ToTable("activity_awards", "points");
            e.HasKey(x => new { x.Month, x.UserId });
            e.Property(x => x.AwardedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<ActivityRunRow>(e =>
        {
            e.ToTable("activity_runs", "points");
            e.HasKey(x => x.Month);
            e.Property(x => x.Month).ValueGeneratedNever();
            e.Property(x => x.CompletedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<ClogRarityRow>(e =>
        {
            e.ToTable("clog_rarity", "dink");
            e.HasKey(x => x.ItemId);
            e.Property(x => x.ItemId).ValueGeneratedNever();
            e.Property(x => x.Name).IsRequired();
            e.Property(x => x.Tab).IsRequired();
            e.Property(x => x.FetchedUtc).HasColumnType("timestamp with time zone");
        });
    }

    private static void ConfigureGuides(ModelBuilder model)
    {
        model.Entity<GuideSectionRow>(e =>
        {
            e.ToTable("sections", "guides");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(50);
            e.Property(x => x.NormalizedName).IsRequired().HasMaxLength(50);
            e.HasIndex(x => x.NormalizedName).IsUnique();
        });

        model.Entity<GuidePageRow>(e =>
        {
            e.ToTable("pages", "guides");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(100);
            e.Property(x => x.NormalizedName).IsRequired().HasMaxLength(100);
            e.Property(x => x.Kind).IsRequired().HasMaxLength(16);
            e.Property(x => x.CreatedUtc).HasColumnType("timestamp with time zone");
            e.HasIndex(x => x.NormalizedName).IsUnique();
            e.HasIndex(x => x.SectionId);
        });

        model.Entity<GuideVersionRow>(e =>
        {
            e.ToTable("page_versions", "guides");
            e.HasKey(x => new { x.PageId, x.Version });
            e.Property(x => x.Body).IsRequired();
            e.Property(x => x.Summary).HasMaxLength(200);
            e.Property(x => x.CreatedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<GuideLinkRow>(e =>
        {
            e.ToTable("page_links", "guides");
            e.HasKey(x => new { x.PageId, x.TargetName });
            e.Property(x => x.TargetName).IsRequired().HasMaxLength(100);
            e.HasIndex(x => x.TargetName);
        });

        model.Entity<GuideItemLinkRow>(e =>
        {
            e.ToTable("item_links", "guides");
            e.HasKey(x => x.NormalizedName);
            e.Property(x => x.NormalizedName).HasMaxLength(100);
            e.Property(x => x.Name).IsRequired().HasMaxLength(100);
            e.Property(x => x.CreatedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<GuideSettingsRow>(e =>
        {
            e.ToTable("settings", "guides");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.UpdatedUtc).HasColumnType("timestamp with time zone");
        });

        model.Entity<DisplayNameRow>(e =>
        {
            e.ToTable("display_names", "guides");
            e.HasKey(x => x.MemberId);
            e.Property(x => x.MemberId).ValueGeneratedNever();
            e.Property(x => x.Name).IsRequired().HasMaxLength(64);
        });
    }
}
