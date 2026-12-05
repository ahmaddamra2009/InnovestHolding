using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// F14 — one form, one table. Forum registrations move from Registrations (Kind = forum) to ForumRegistrations, startup
    /// applications from NetworkApplications (Kind = startup) to StartupApplications (Organization → StartupName,
    /// Sectors → Sector), Forum sponsorship enquiries from SponsorshipEnquiries (Unit = forum) to ForumSponsorshipEnquiries;
    /// ids and every value kept. The discriminators and the columns only the moved kind used are dropped. Guards, the
    /// move, its checks and the lossless Down are in SplitSharedLeadTables.Data.cs. RE-SCAFFOLDING (e.g. after F13b's
    /// migration): keep UpBefore() as the FIRST and UpAfter() as the LAST statement of Up, DownBefore() FIRST and
    /// DownAfter() LAST in Down, and keep the .Data.cs file name in step with the new timestamp.
    /// </summary>
    public partial class SplitSharedLeadTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            UpBefore(migrationBuilder); // guards; the moved rows to the stash (hand-written, .Data.cs)

            migrationBuilder.DropForeignKey(
                name: "FK_Registrations_Events_EventId",
                table: "Registrations");

            migrationBuilder.DropIndex(
                name: "IX_Registrations_EventId",
                table: "Registrations");

            migrationBuilder.DropIndex(
                name: "IX_Registrations_IsRead",
                table: "Registrations");

            migrationBuilder.DropIndex(
                name: "IX_NetworkApplications_IsRead",
                table: "NetworkApplications");

            migrationBuilder.DropIndex(
                name: "IX_NetworkApplications_Kind_CreatedAt",
                table: "NetworkApplications");

            migrationBuilder.DropColumn(
                name: "Unit",
                table: "SponsorshipEnquiries");

            migrationBuilder.DropColumn(
                name: "ConsentAt",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "EventId",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "EventTitle",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "JobTitle",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "Organization",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "FundingSought",
                table: "NetworkApplications");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "NetworkApplications");

            migrationBuilder.DropColumn(
                name: "Pitch",
                table: "NetworkApplications");

            migrationBuilder.DropColumn(
                name: "Stage",
                table: "NetworkApplications");

            migrationBuilder.DropColumn(
                name: "WebsiteUrl",
                table: "NetworkApplications");

            migrationBuilder.CreateTable(
                name: "ForumRegistrations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Interest = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    InterestOptionId = table.Column<int>(type: "int", nullable: true),
                    EventId = table.Column<int>(type: "int", nullable: true),
                    EventTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Organization = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    JobTitle = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ConsentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Culture = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AdminNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForumRegistrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ForumRegistrations_Events_EventId",
                        column: x => x.EventId,
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ForumRegistrations_InterestOptions_InterestOptionId",
                        column: x => x.InterestOptionId,
                        principalTable: "InterestOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ForumSponsorshipEnquiries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PackageId = table.Column<int>(type: "int", nullable: true),
                    PackageTitle = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CompanyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ConsentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Culture = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AdminNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForumSponsorshipEnquiries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ForumSponsorshipEnquiries_SponsorshipPackages_PackageId",
                        column: x => x.PackageId,
                        principalTable: "SponsorshipPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "StartupApplications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartupName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Sector = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Stage = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FundingSought = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WebsiteUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Pitch = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ConsentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Culture = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AdminNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StartupApplications", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_IsRead",
                table: "Registrations",
                column: "IsRead",
                filter: "[IsRead] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_NetworkApplications_IsRead",
                table: "NetworkApplications",
                column: "IsRead",
                filter: "[IsRead] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ForumRegistrations_CreatedAt",
                table: "ForumRegistrations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ForumRegistrations_EventId",
                table: "ForumRegistrations",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_ForumRegistrations_InterestOptionId",
                table: "ForumRegistrations",
                column: "InterestOptionId");

            migrationBuilder.CreateIndex(
                name: "IX_ForumRegistrations_IsRead",
                table: "ForumRegistrations",
                column: "IsRead",
                filter: "[IsRead] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ForumSponsorshipEnquiries_CreatedAt",
                table: "ForumSponsorshipEnquiries",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ForumSponsorshipEnquiries_IsRead",
                table: "ForumSponsorshipEnquiries",
                column: "IsRead",
                filter: "[IsRead] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ForumSponsorshipEnquiries_PackageId",
                table: "ForumSponsorshipEnquiries",
                column: "PackageId");

            migrationBuilder.CreateIndex(
                name: "IX_StartupApplications_CreatedAt",
                table: "StartupApplications",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_StartupApplications_IsRead",
                table: "StartupApplications",
                column: "IsRead",
                filter: "[IsRead] = 0");

            UpAfter(migrationBuilder); // the stash into the new tables, ids kept; counts checked (hand-written, .Data.cs)
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DownBefore(migrationBuilder); // the new tables' rows to the stash (hand-written, .Data.cs)

            migrationBuilder.DropTable(
                name: "ForumRegistrations");

            migrationBuilder.DropTable(
                name: "ForumSponsorshipEnquiries");

            migrationBuilder.DropTable(
                name: "StartupApplications");

            migrationBuilder.DropIndex(
                name: "IX_Registrations_IsRead",
                table: "Registrations");

            migrationBuilder.DropIndex(
                name: "IX_NetworkApplications_IsRead",
                table: "NetworkApplications");

            migrationBuilder.AddColumn<string>(
                name: "Unit",
                table: "SponsorshipEnquiries",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ConsentAt",
                table: "Registrations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Registrations",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EventId",
                table: "Registrations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EventTitle",
                table: "Registrations",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JobTitle",
                table: "Registrations",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Registrations",
                type: "varchar(20)",
                unicode: false,
                maxLength: 20,
                nullable: false,
                defaultValue: "quick");

            migrationBuilder.AddColumn<string>(
                name: "Organization",
                table: "Registrations",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FundingSought",
                table: "NetworkApplications",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "NetworkApplications",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Pitch",
                table: "NetworkApplications",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Stage",
                table: "NetworkApplications",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WebsiteUrl",
                table: "NetworkApplications",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_EventId",
                table: "Registrations",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_IsRead",
                table: "Registrations",
                column: "IsRead",
                filter: "[IsRead] = 0")
                .Annotation("SqlServer:Include", new[] { "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_NetworkApplications_IsRead",
                table: "NetworkApplications",
                column: "IsRead",
                filter: "[IsRead] = 0")
                .Annotation("SqlServer:Include", new[] { "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_NetworkApplications_Kind_CreatedAt",
                table: "NetworkApplications",
                columns: new[] { "Kind", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Registrations_Events_EventId",
                table: "Registrations",
                column: "EventId",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            DownAfter(migrationBuilder); // every row back, ids kept where free (hand-written, .Data.cs)
        }
    }
}
