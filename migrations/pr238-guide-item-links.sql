START TRANSACTION;
CREATE TABLE guides.item_links (
    "NormalizedName" character varying(100) NOT NULL,
    "Name" character varying(100) NOT NULL,
    "ItemId" integer NOT NULL,
    "CreatedBy" bigint NOT NULL,
    "CreatedUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_item_links" PRIMARY KEY ("NormalizedName")
);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261220164706_GuideItemLinks', '10.0.15');

COMMIT;
