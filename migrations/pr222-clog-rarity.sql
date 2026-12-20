START TRANSACTION;
CREATE TABLE dink.clog_rarity (
    "ItemId" integer NOT NULL,
    "Name" text NOT NULL,
    "Tab" text NOT NULL,
    "CompletionPercent" double precision NOT NULL,
    "FetchedUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_clog_rarity" PRIMARY KEY ("ItemId")
);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261220143556_ClogRarity', '10.0.15');

COMMIT;
