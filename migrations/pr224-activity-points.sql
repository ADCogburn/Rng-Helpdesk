START TRANSACTION;
CREATE TABLE points.activity_awards (
    "Month" date NOT NULL,
    "UserId" bigint NOT NULL,
    "Points" integer NOT NULL,
    "AwardedUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_activity_awards" PRIMARY KEY ("Month", "UserId")
);

CREATE TABLE points.activity_runs (
    "Month" date NOT NULL,
    "CompletedUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_activity_runs" PRIMARY KEY ("Month")
);

CREATE TABLE points.activity_settings (
    "Id" integer NOT NULL,
    "MinimumXp" integer NOT NULL,
    "Points" integer NOT NULL,
    "UpdatedBy" bigint,
    "UpdatedUtc" timestamp with time zone,
    CONSTRAINT "PK_activity_settings" PRIMARY KEY ("Id")
);

-- The month that has just ended is not paid retroactively: mark it done so the first award is for the month after this deploy.
INSERT INTO points.activity_runs ("Month", "CompletedUtc")
VALUES ((date_trunc('month', now() AT TIME ZONE 'UTC') - interval '1 month')::date, now());

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261220144535_ActivityPoints', '10.0.15');

COMMIT;


