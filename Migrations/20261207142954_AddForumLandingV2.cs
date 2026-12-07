using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// F19 (Anas, 2026-12-07: «بدي ياها زيها بالضبط و بنفس المحتوى، وكل اشي يتم التحكم فيه من خلال الادمن») — /forum becomes the
    /// second reference landing. Schema: ContentItems gains an uploaded image (ImageId → MediaFiles, one row per file), a
    /// bundled image path and a variant; ForumPackageRequests holds the new «طلب سعر باقة» form. Data:
    /// AddForumLandingV2.Data.cs (runs after the schema in Up, before it in Down).
    /// F19 (Anas): the hero's chips and buttons and the header's links become lists, their rows copied from the old keys at
    /// migration time (AddForumLandingV2.CopySql).
    /// Down is lossy: it drops ForumPackageRequests (every package price request is lost); it deletes every row of the eight
    /// lists (forum_logos, forum_gallery, forum_videos, forum_tiktok, forum_packages, and the copied forum_hero_chips,
    /// forum_hero_buttons, forum_nav_links), the admin's own added rows and edits made in those lists included (the old
    /// keys, never deleted, still hold the values they had before Up); and it leaves the MediaFiles rows those rows' uploaded images pointed to in place (no row refers to them
    /// any more). The new SiteContents keys are deleted only while they still hold the inserted values.
    /// </summary>
    public partial class AddForumLandingV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ImageId",
                table: "ContentItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImagePath",
                table: "ContentItems",
                type: "varchar(200)",
                unicode: false,
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Variant",
                table: "ContentItems",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ForumPackageRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Package = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Organization = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    UtmSource = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UtmMedium = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UtmCampaign = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UtmTerm = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UtmContent = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ConsentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Culture = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AdminNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForumPackageRequests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContentItems_ImageId",
                table: "ContentItems",
                column: "ImageId",
                unique: true,
                filter: "[ImageId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ForumPackageRequests_CreatedAt",
                table: "ForumPackageRequests",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ForumPackageRequests_IsRead",
                table: "ForumPackageRequests",
                column: "IsRead",
                filter: "[IsRead] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_ContentItems_MediaFiles_ImageId",
                table: "ContentItems",
                column: "ImageId",
                principalTable: "MediaFiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            foreach (var sql in UpSql()) migrationBuilder.Sql(sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var sql in DownSql()) migrationBuilder.Sql(sql);

            migrationBuilder.DropForeignKey(
                name: "FK_ContentItems_MediaFiles_ImageId",
                table: "ContentItems");

            migrationBuilder.DropTable(
                name: "ForumPackageRequests");

            migrationBuilder.DropIndex(
                name: "IX_ContentItems_ImageId",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "ImageId",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "ImagePath",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "Variant",
                table: "ContentItems");
        }
    }
}
