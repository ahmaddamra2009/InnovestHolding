using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    // F14 — the hand-written data steps of SplitSharedLeadTables, kept apart from the scaffolded schema operations so the
    // migration can be re-scaffolded after another branch's migration (F13b) without touching this file: the scaffolded
    // Up() must call UpBefore() FIRST and UpAfter() LAST; Down() calls DownBefore() FIRST and DownAfter() LAST.
    //
    // Up (inside EF's migration transaction; any THROW rolls everything back, nothing half-moved):
    //   UpBefore  0. the three old tables are locked (TABLOCKX, HOLDLOCK) until commit (concurrent writes wait).
    //             1. guards — every discriminator value is known; the STAYING kind holds nothing in a column that is about
    //                to be dropped; the MOVED kind holds nothing in a column its new table does not have, and a value in
    //                every column the new table makes NOT NULL.
    //             2. the moved rows are copied (every column, unchanged) to a stash table and deleted from the old table;
    //                their count goes to the log table.
    //   (scaffold) the discriminator and the dropped columns go, the three new tables are created.
    //   UpAfter   3. the stash goes into the new table with its ids (IDENTITY_INSERT); count checked against the log; the
    //                stash is dropped; the log keeps (Split, Moved, HighWaterId).
    // Down (no up-front guards; stops with 50107 and rolls back if a row cannot go back — never loses a row):
    //   DownBefore 0. the three new AND the three old tables are locked (TABLOCKX, HOLDLOCK) until commit;
    //              1. the new tables' rows are copied to a stash.
    //   (scaffold) the new tables go; the discriminator and the dropped columns come back (NULL / the default).
    //   DownAfter  the remaining rows get the staying value; every stashed row goes back with the moved value — with its
    //              own id when that id is free in the old table, otherwise with a new id, the pair (old id → new id) being
    //              logged in __SplitSharedLeadTablesReId (created only when it happens; it stays for the admin/Ahmed);
    //              count checked; the default the scaffold had to add to a NOT NULL column that never had one is dropped;
    //              stash and log dropped.
    public partial class SplitSharedLeadTables
    {
        public const string LogTable = "__SplitSharedLeadTablesLog";
        public const string ReIdTable = "__SplitSharedLeadTablesReId";
        public const string StashPrefix = "__SplitSharedLeadTablesStash_";

        /// <summary>One split: rows whose <see cref="Discriminator"/> is <see cref="MovedValue"/> move to <see cref="NewTable"/>.</summary>
        /// <param name="Columns">Every column of the new table, as (old column, new column); Id first.</param>
        /// <param name="StayingDropped">Columns dropped from the old table: must be NULL on every staying row.</param>
        /// <param name="MovedNotCarried">Columns of the old table the new table does not have: must be NULL on every moved row.</param>
        /// <param name="MovedRequired">Columns NOT NULL in the new table but nullable in the old: must be set on every moved row.</param>
        /// <param name="DropDefaultOnDown">The discriminator had no default before Up: Down drops the one the scaffold adds.</param>
        public sealed record Split(string Key, string OldTable, string NewTable, string Discriminator, string MovedValue,
            string StayingValue, (string Old, string New)[] Columns, string[] StayingDropped, string[] MovedNotCarried,
            string[] MovedRequired, bool DropDefaultOnDown);

        private static (string, string)[] Same(params string[] columns) => columns.Select(c => (c, c)).ToArray();

        public static readonly Split[] Splits =
        [
            new("forum-registrations", "Registrations", "ForumRegistrations", "Kind", "forum", "quick",
                Same("Id", "FullName", "Email", "Phone", "Interest", "InterestOptionId", "EventId", "EventTitle", "Organization",
                    "JobTitle", "Country", "ConsentAt", "Culture", "IsRead", "Status", "AdminNote", "CreatedAt"),
                StayingDropped: ["EventId", "EventTitle", "Organization", "JobTitle", "Country", "ConsentAt"],
                MovedNotCarried: [],
                MovedRequired: ["ConsentAt"],
                DropDefaultOnDown: false),
            new("startup-applications", "NetworkApplications", "StartupApplications", "Kind", "startup", "investor",
                [
                    ("Id", "Id"), ("FullName", "FullName"), ("Email", "Email"), ("Phone", "Phone"), ("Country", "Country"),
                    ("Organization", "StartupName"), ("Sectors", "Sector"), ("Stage", "Stage"), ("FundingSought", "FundingSought"),
                    ("WebsiteUrl", "WebsiteUrl"), ("Pitch", "Pitch"), ("ConsentAt", "ConsentAt"), ("Culture", "Culture"),
                    ("IsRead", "IsRead"), ("Status", "Status"), ("AdminNote", "AdminNote"), ("CreatedAt", "CreatedAt"),
                ],
                StayingDropped: ["Stage", "FundingSought", "WebsiteUrl", "Pitch"],
                MovedNotCarried: ["InvestorType", "TicketSize", "LinkedInUrl", "Message"],
                MovedRequired: [],
                DropDefaultOnDown: true),
            new("forum-sponsorship", "SponsorshipEnquiries", "ForumSponsorshipEnquiries", "Unit", "forum", "tv",
                Same("Id", "PackageId", "PackageTitle", "CompanyName", "ContactName", "Email", "Phone", "Message", "ConsentAt",
                    "Culture", "IsRead", "Status", "AdminNote", "CreatedAt"),
                StayingDropped: [],
                MovedNotCarried: [],
                MovedRequired: [],
                DropDefaultOnDown: true),
        ];

        // The discriminator is compared byte for byte: «Forum» (binary collation) or «forum » (DATALENGTH: SQL Server's `=`
        // ignores trailing spaces under every collation) is not a known value and stops the migration (50101) instead of
        // being moved or kept. The discriminators are varchar, so DATALENGTH counts one byte per ASCII character.
        private static string Is(Split s, string value) =>
            $"([{s.Discriminator}] COLLATE Latin1_General_100_BIN2 = '{value}' AND DATALENGTH([{s.Discriminator}]) = {value.Length})";

        private static string Stash(Split s) => StashPrefix + s.NewTable;

        private static string Cols(IEnumerable<string> columns) => string.Join(", ", columns.Select(c => "[" + c + "]"));

        private static string AnySet(string[] columns) => string.Join(" OR ", columns.Select(c => $"[{c}] IS NOT NULL"));

        /// <summary>
        /// F14 delta review: every hand-written block runs as <c>EXEC(N'…')</c>. Through <c>MigrateAsync</c> each
        /// <c>Sql()</c> is already its own command; in a <c>dotnet ef migrations script</c> (Ahmed's rollback.sql) the whole
        /// migration is ONE batch, which SQL Server compiles at once: a repeated <c>DECLARE</c> (error 134) or a column
        /// the scaffold adds earlier in the same batch (error 207) would stop the script before it starts. EXEC compiles
        /// each block when it runs, in the same transaction; a THROW inside still stops the migration with its number.
        /// </summary>
        private static void Run(MigrationBuilder migrationBuilder, string sql) =>
            migrationBuilder.Sql("EXEC(N'" + sql.Replace("'", "''") + "');");

        private static string Fail(int number, string message) =>
            $"BEGIN THROW {number}, N'SplitSharedLeadTables: {message.Replace("'", "''")} Nothing was changed.', 1; END;";

        /// <summary>The guards of <see cref="UpBefore"/> (also run by the tests on their own).</summary>
        public static IReadOnlyList<string> GuardSql() => Splits.Select(s =>
        {
            var sql = $"IF EXISTS (SELECT 1 FROM [{s.OldTable}] WHERE NOT ({Is(s, s.MovedValue)} OR {Is(s, s.StayingValue)})) " +
                      Fail(50101, $"{s.OldTable}.{s.Discriminator} holds a value other than '{s.MovedValue}' / '{s.StayingValue}'.") + "\n";
            if (s.StayingDropped.Length > 0)
                sql += $"IF EXISTS (SELECT 1 FROM [{s.OldTable}] WHERE {Is(s, s.StayingValue)} AND ({AnySet(s.StayingDropped)})) " +
                       Fail(50102, $"a '{s.StayingValue}' row of {s.OldTable} holds a value in a column that would be dropped ({string.Join(", ", s.StayingDropped)}).") + "\n";
            if (s.MovedNotCarried.Length > 0)
                sql += $"IF EXISTS (SELECT 1 FROM [{s.OldTable}] WHERE {Is(s, s.MovedValue)} AND ({AnySet(s.MovedNotCarried)})) " +
                       Fail(50103, $"a '{s.MovedValue}' row of {s.OldTable} holds a value in a column {s.NewTable} does not have ({string.Join(", ", s.MovedNotCarried)}).") + "\n";
            foreach (var c in s.MovedRequired)
                sql += $"IF EXISTS (SELECT 1 FROM [{s.OldTable}] WHERE {Is(s, s.MovedValue)} AND [{c}] IS NULL) " +
                       Fail(50104, $"a '{s.MovedValue}' row of {s.OldTable} has no {c} ({s.NewTable}.{c} is required).") + "\n";
            return sql;
        }).ToList();

        /// <summary>
        /// F14 security M1: the three old tables are locked exclusively until the migration's transaction commits, BEFORE the
        /// guards. An old worker process that writes a lead while the migration runs then waits (and fails after commit,
        /// visibly, because the column is gone) instead of slipping a row between the stash and the DELETE (deleted) or
        /// between the DELETE and the DropColumn (stripped of its discriminator). The deploy note also asks for the site to
        /// be stopped (app_offline.htm) for the first start.
        /// </summary>
        public static string LockSql() => Lock(Splits.Select(s => s.OldTable));

        /// <summary>
        /// F14 delta review D-M1: Down takes the same exclusive locks FIRST, on the three new tables (an F14 process could
        /// write a lead between the stash and the DROP TABLE, and that row would be lost) and on the three old tables (the
        /// F14 code still writes quick registrations, investors and TV enquiries there while their columns come back).
        /// Held until Down's transaction commits. The deploy note also asks for app_offline.htm before the rollback.
        /// </summary>
        public static string DownLockSql() => Lock(Splits.Select(s => s.NewTable).Concat(Splits.Select(s => s.OldTable)));

        private static string Lock(IEnumerable<string> tables) =>
            string.Concat(tables.Select(t => $"SELECT TOP (0) 1 FROM [{t}] WITH (TABLOCKX, HOLDLOCK);\n"));

        /// <summary>
        /// F14 delta review D2-H1: the FIRST statement of Up and of Down, plain (a SET inside EXEC would end with it).
        /// XACT_ABORT ON: any runtime error (not only a THROW) rolls the whole transaction back and ends the batch, so the
        /// generated script (one batch under sqlcmd) is all-or-nothing like MigrateAsync; without it a statement error inside
        /// an EXEC ends that statement only and the batch runs on to COMMIT. QUOTED_IDENTIFIER ON: the classic Windows
        /// sqlcmd connects with it OFF unless -I is given, and DML on a table with a filtered index (IsRead = 0) then fails.
        /// </summary>
        public const string SessionSql = "SET XACT_ABORT ON;\nSET QUOTED_IDENTIFIER ON;";

        internal static void UpBefore(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SessionSql);
            migrationBuilder.Sql(LockSql());   // inside EF's migration transaction (never suppressTransaction): held to commit
            foreach (var sql in GuardSql()) Run(migrationBuilder, sql);

            Run(migrationBuilder, $"CREATE TABLE [{LogTable}] ([Split] nvarchar(40) NOT NULL CONSTRAINT [PK_{LogTable}] PRIMARY KEY, [Moved] int NOT NULL, [HighWaterId] int NULL);");
            foreach (var s in Splits)
                Run(migrationBuilder, $"""
                    SELECT {Cols(s.Columns.Select(c => c.Old))} INTO [{Stash(s)}] FROM [{s.OldTable}] WHERE {Is(s, s.MovedValue)};
                    INSERT INTO [{LogTable}] ([Split], [Moved]) SELECT N'{s.Key}', COUNT(*) FROM [{Stash(s)}];
                    DELETE FROM [{s.OldTable}] WHERE {Is(s, s.MovedValue)};
                    IF (SELECT COUNT(*) FROM [{s.OldTable}] WHERE {Is(s, s.MovedValue)}) <> 0 {Fail(50105, $"rows of {s.OldTable} were left behind.")}
                    """);
        }

        internal static void UpAfter(MigrationBuilder migrationBuilder)
        {
            foreach (var s in Splits)
                Run(migrationBuilder, $"""
                    SET IDENTITY_INSERT [{s.NewTable}] ON;
                    INSERT INTO [{s.NewTable}] ({Cols(s.Columns.Select(c => c.New))})
                    SELECT {Cols(s.Columns.Select(c => c.Old))} FROM [{Stash(s)}] ORDER BY [Id];
                    SET IDENTITY_INSERT [{s.NewTable}] OFF;
                    IF (SELECT COUNT(*) FROM [{s.NewTable}]) <> (SELECT [Moved] FROM [{LogTable}] WHERE [Split] = N'{s.Key}') {Fail(50106, $"the row count of {s.NewTable} does not match the rows moved.")}
                    UPDATE [{LogTable}] SET [HighWaterId] = (SELECT MAX([Id]) FROM [{s.NewTable}]) WHERE [Split] = N'{s.Key}';
                    DROP TABLE [{Stash(s)}];
                    """);
        }

        internal static void DownBefore(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SessionSql);
            migrationBuilder.Sql(DownLockSql());   // inside EF's migration transaction: held to commit
            foreach (var s in Splits)
                Run(migrationBuilder, $"SELECT {Cols(s.Columns.Select(c => c.New))} INTO [{Stash(s)}] FROM [{s.NewTable}];");
        }

        internal static void DownAfter(MigrationBuilder migrationBuilder)
        {
            foreach (var s in Enumerable.Reverse(Splits))
            {
                var oldCols = Cols(s.Columns.Select(c => c.Old));
                var oldColsNoId = Cols(s.Columns.Where(c => c.Old != "Id").Select(c => c.Old));
                var newColsNoId = Cols(s.Columns.Where(c => c.New != "Id").Select(c => c.New));
                var taken = Stash(s) + "_Taken";

                // The rows that stayed get the staying value (the scaffold's AddColumn gave them its default).
                Run(migrationBuilder, $"UPDATE [{s.OldTable}] SET [{s.Discriminator}] = '{s.StayingValue}';");
                if (s.DropDefaultOnDown)
                    Run(migrationBuilder, $"""
                        DECLARE @df sysname = (SELECT d.[name] FROM sys.default_constraints d
                            JOIN sys.columns c ON c.[object_id] = d.parent_object_id AND c.column_id = d.parent_column_id
                            WHERE d.parent_object_id = OBJECT_ID(N'[{s.OldTable}]') AND c.[name] = N'{s.Discriminator}');
                        IF @df IS NOT NULL EXEC(N'ALTER TABLE [{s.OldTable}] DROP CONSTRAINT [' + @df + N']');
                        """);

                // Ids taken in the old table since Up (both identities moved on independently).
                Run(migrationBuilder, $"SELECT s.[Id] INTO [{taken}] FROM [{Stash(s)}] s WHERE EXISTS (SELECT 1 FROM [{s.OldTable}] o WHERE o.[Id] = s.[Id]);");
                Run(migrationBuilder, $"""
                    IF EXISTS (SELECT 1 FROM [{taken}]) AND OBJECT_ID(N'[{ReIdTable}]') IS NULL
                        CREATE TABLE [{ReIdTable}] ([Split] nvarchar(40) NOT NULL, [OldId] int NOT NULL, [NewId] int NOT NULL,
                            [At] datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
                    """);
                Run(migrationBuilder, $"""
                    DECLARE @moved int, @old int, @new int, @rc int;
                    SET IDENTITY_INSERT [{s.OldTable}] ON;
                    INSERT INTO [{s.OldTable}] ([{s.Discriminator}], {oldCols})
                    SELECT '{s.MovedValue}', {Cols(s.Columns.Select(c => c.New))} FROM [{Stash(s)}]
                    WHERE [Id] NOT IN (SELECT [Id] FROM [{taken}]) ORDER BY [Id];
                    SET @moved = @@ROWCOUNT;
                    SET IDENTITY_INSERT [{s.OldTable}] OFF;
                    DECLARE reid CURSOR LOCAL FAST_FORWARD FOR SELECT [Id] FROM [{taken}] ORDER BY [Id];
                    OPEN reid;
                    FETCH NEXT FROM reid INTO @old;
                    WHILE @@FETCH_STATUS = 0
                    BEGIN
                        INSERT INTO [{s.OldTable}] ([{s.Discriminator}], {oldColsNoId})
                        SELECT '{s.MovedValue}', {newColsNoId} FROM [{Stash(s)}] WHERE [Id] = @old;
                        SELECT @rc = @@ROWCOUNT, @new = CAST(SCOPE_IDENTITY() AS int);
                        IF @rc <> 1 OR @new IS NULL {Fail(50107, $"Down could not move row of {s.NewTable} back under a new id.")}
                        SET @moved += @rc;
                        INSERT INTO [{ReIdTable}] ([Split], [OldId], [NewId]) VALUES (N'{s.Key}', @old, @new);
                        FETCH NEXT FROM reid INTO @old;
                    END;
                    CLOSE reid;
                    DEALLOCATE reid;
                    IF @moved <> (SELECT COUNT(*) FROM [{Stash(s)}])
                       OR (SELECT COUNT(*) FROM [{s.OldTable}] WHERE {Is(s, s.MovedValue)}) <> (SELECT COUNT(*) FROM [{Stash(s)}])
                        {Fail(50107, $"Down could not move every row of {s.NewTable} back.")}
                    DROP TABLE [{taken}];
                    DROP TABLE [{Stash(s)}];
                    """);
            }
            Run(migrationBuilder, $"DROP TABLE IF EXISTS [{LogTable}];");
        }
    }
}
