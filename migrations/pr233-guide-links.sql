START TRANSACTION;
CREATE TABLE guides.page_links (
    "PageId" bigint NOT NULL,
    "TargetName" character varying(100) NOT NULL,
    CONSTRAINT "PK_page_links" PRIMARY KEY ("PageId", "TargetName")
);

CREATE INDEX "IX_page_links_TargetName" ON guides.page_links ("TargetName");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261220162721_GuidePageLinks', '10.0.15');

COMMIT;

