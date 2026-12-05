using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// F13a — the forum landing (INNOVEST 2027) on /forum. Schema: 8 optional ContentItems columns (kicker, tag, link,
    /// hide-after), Faqs.Scope (general | forum, default general: Home and Contact unchanged) and the sponsorship package's
    /// badge and tone. Data: AddForumLanding.Data.cs (the forum's Arabic name without hamza, the landing's content, its
    /// sections, the forum page's intro and meta — every change to an existing row logged for Down).
    /// </summary>
    public partial class AddForumLanding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BadgeAr",
                table: "SponsorshipPackages",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BadgeEn",
                table: "SponsorshipPackages",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tone",
                table: "SponsorshipPackages",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Scope",
                table: "Faqs",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "general");

            migrationBuilder.AddColumn<DateTime>(
                name: "HideAfterUtc",
                table: "ContentItems",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "ContentItems",
                type: "nvarchar(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LocalityAr",
                table: "ContentItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LocalityEn",
                table: "ContentItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KickerAr",
                table: "ContentItems",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KickerEn",
                table: "ContentItems",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkLabelAr",
                table: "ContentItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkLabelEn",
                table: "ContentItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkUrl",
                table: "ContentItems",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TagAr",
                table: "ContentItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TagEn",
                table: "ContentItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_SponsorshipPackages_Tone",
                table: "SponsorshipPackages",
                sql: "[Tone] IS NULL OR [Tone] IN (N'strategic', N'gold', N'silver')");

            migrationBuilder.CreateIndex(
                name: "IX_Faqs_Scope_IsActive_SortOrder",
                table: "Faqs",
                columns: new[] { "Scope", "IsActive", "SortOrder" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Faqs_Scope",
                table: "Faqs",
                sql: "[Scope] IN (N'general', N'forum')");

            UpData(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DownData(migrationBuilder);

            migrationBuilder.DropCheckConstraint(
                name: "CK_SponsorshipPackages_Tone",
                table: "SponsorshipPackages");

            migrationBuilder.DropIndex(
                name: "IX_Faqs_Scope_IsActive_SortOrder",
                table: "Faqs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Faqs_Scope",
                table: "Faqs");

            migrationBuilder.DropColumn(
                name: "BadgeAr",
                table: "SponsorshipPackages");

            migrationBuilder.DropColumn(
                name: "BadgeEn",
                table: "SponsorshipPackages");

            migrationBuilder.DropColumn(
                name: "Tone",
                table: "SponsorshipPackages");

            migrationBuilder.DropColumn(
                name: "Scope",
                table: "Faqs");

            migrationBuilder.DropColumn(
                name: "HideAfterUtc",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "LocalityAr",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "LocalityEn",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "KickerAr",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "KickerEn",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "LinkLabelAr",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "LinkLabelEn",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "LinkUrl",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "TagAr",
                table: "ContentItems");

            migrationBuilder.DropColumn(
                name: "TagEn",
                table: "ContentItems");
        }
    }
}
