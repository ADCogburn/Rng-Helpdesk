START TRANSACTION;
CREATE TABLE discord.newsletters (
    "Month" date NOT NULL,
    "Title" character varying(256) NOT NULL,
    "Body" text NOT NULL,
    "Status" character varying(16) NOT NULL,
    "CreatedUtc" timestamp with time zone NOT NULL,
    "EditedUtc" timestamp with time zone,
    "PostedUtc" timestamp with time zone,
    "PostedBy" bigint,
    "DiscordMessageId" text,
    CONSTRAINT "PK_newsletters" PRIMARY KEY ("Month")
);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261220151033_Newsletters', '10.0.15');

COMMIT;


