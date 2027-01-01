START TRANSACTION;
CREATE TABLE discord.export_runs (
    "Month" date NOT NULL,
    "StartedUtc" timestamp with time zone NOT NULL,
    "Sent" integer,
    "Failed" integer,
    CONSTRAINT "PK_export_runs" PRIMARY KEY ("Month")
);

-- January 2027 was already sent by hand; this stops the new worker from sending it again.
INSERT INTO discord.export_runs ("Month", "StartedUtc", "Sent", "Failed")
VALUES ('2027-01-01', '2027-01-01 18:00:00+00', NULL, NULL);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20270101181118_ExportRuns', '10.0.15');

COMMIT;
