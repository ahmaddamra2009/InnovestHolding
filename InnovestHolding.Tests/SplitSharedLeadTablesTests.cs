using InnovestHolding.Data;
using InnovestHolding.Migrations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InnovestHolding.Tests;

/// <summary>
/// F14 SplitSharedLeadTables on a database holding realistic rows of every kind (synthetic people, @example.com):
/// Up moves the forum registrations, startup applications and Forum sponsorship enquiries to their own tables with their
/// ids and every value; the staying rows keep every remaining column; Down puts the database back exactly (rows, schema,
/// indexes, defaults, foreign keys); Up again reaches the same state; a row id taken in the meantime is re-assigned and
/// logged, never lost; the guards refuse a database where a dropped column holds data (and nothing is changed).
/// Own local migration test database (MigrationTests.Database).
/// </summary>
[Collection("App")]
public class SplitSharedLeadTablesTests
{
    private static (string Before, string Target) Ids(AppDbContext db)
    {
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var i = all.FindIndex(m => m.EndsWith("_SplitSharedLeadTables", StringComparison.Ordinal));
        Assert.True(i > 0, "SplitSharedLeadTables not found");
        return (all[i - 1], all[i]);
    }

    // Ids interleave on purpose: quick 1, forum 2, quick 3, forum 4, quick 5, forum 6 (and the same pattern in the other
    // two tables), so ids are not contiguous in either table and a collision can be produced after Up.
    private const string Fixture = """
        INSERT INTO InterestOptions (NameAr, NameEn, SortOrder, IsActive, CreatedAt) VALUES (N'خيار الاختبار', N'Test option', 99, 1, '2026-11-01T10:00:00');
        DECLARE @opt int = SCOPE_IDENTITY();
        INSERT INTO Events (Slug, TitleAr, DescriptionAr, EventDay, EventMonthAr, LocationAr, TimeAr, IsActive, SortOrder, CreatedAt, DateIsMonth, RegistrationOpen)
            VALUES ('f14-split-event', N'فعالية الاختبار', N'وصف', 12, N'يناير', N'القاهرة', N'صباحاً', 1, 99, '2026-11-01T10:00:00', 0, 1);
        DECLARE @evt int = SCOPE_IDENTITY();
        DECLARE @pkg int = (SELECT MIN(Id) FROM SponsorshipPackages WHERE Unit = 'forum');
        DECLARE @tvpkg int = (SELECT MIN(Id) FROM SponsorshipPackages WHERE Unit = 'tv');

        INSERT INTO Registrations (Kind, FullName, Email, Phone, Interest, InterestOptionId, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('quick', N'سريع أول', N'q1@example.com', N'+20 100', N'خيار الاختبار', @opt, N'ar', 0, 0, NULL, '2026-10-01T08:00:00.1234567');
        INSERT INTO Registrations (Kind, FullName, Email, Phone, Interest, InterestOptionId, EventId, EventTitle, Organization, JobTitle, Country, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('forum', N'منتدى أول', N'f1@example.com', N'+20 101', N'خيار الاختبار', @opt, @evt, N'فعالية الاختبار', N'جهة', N'مدير', N'مصر', '2026-10-02T09:00:00.7654321', N'en', 1, 1, N'ملاحظة "مقتبسة"', '2026-10-02T09:00:00.7654321');
        INSERT INTO Registrations (Kind, FullName, Email, Phone, Interest, InterestOptionId, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('quick', N'Quick Two', N'q2@example.com', N'', N'', NULL, N'en', 1, 2, N'done', '2026-10-03T10:00:00');
        INSERT INTO Registrations (Kind, FullName, Email, Phone, Interest, InterestOptionId, EventId, EventTitle, Organization, JobTitle, Country, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('forum', N'منتدى ثان', N'f2@example.com', N'', N'', NULL, NULL, N'فعالية حُذفت', NULL, NULL, NULL, '2026-10-04T11:00:00', N'ar', 0, 0, NULL, '2026-10-04T11:00:00');
        INSERT INTO Registrations (Kind, FullName, Email, Phone, Interest, InterestOptionId, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('quick', N'سريع ثالث', N'q3@example.com', N'+971 5', N'خيار الاختبار', @opt, N'ar', 0, 1, N'=formula', '2026-10-05T12:00:00');
        INSERT INTO Registrations (Kind, FullName, Email, Phone, Interest, InterestOptionId, EventId, EventTitle, Organization, JobTitle, Country, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('forum', N'Forum Three', N'f3@example.com', N'+1 555', N'خيار الاختبار', @opt, @evt, N'فعالية الاختبار', N'Org', N'CTO', N'UAE', '2026-10-06T13:00:00', N'en', 0, 2, NULL, '2026-10-06T13:00:00');

        INSERT INTO NetworkApplications (Kind, FullName, Email, Phone, Country, Organization, InvestorType, TicketSize, Sectors, LinkedInUrl, Message, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('investor', N'مستثمر أول', N'i1@example.com', N'+20 1', N'مصر', N'صندوق', N'ملاك', N'كبير', N'تقنية، صحة', N'https://www.linkedin.com/in/x', N'رسالة', '2026-10-01T08:00:00', N'ar', 0, 0, NULL, '2026-10-01T08:00:00');
        INSERT INTO NetworkApplications (Kind, FullName, Email, Phone, Country, Organization, Sectors, Stage, FundingSought, WebsiteUrl, Pitch, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('startup', N'مؤسس أول', N's1@example.com', NULL, N'الأردن', N'ناشئة أولى', N'تقنية مالية', N'نمو', N'1-5 مليون', N'https://s1.example', N'نبذة', '2026-10-02T09:00:00.5', N'ar', 1, 1, N'ملاحظة', '2026-10-02T09:00:00.5');
        INSERT INTO NetworkApplications (Kind, FullName, Email, Phone, Country, Organization, InvestorType, TicketSize, Sectors, LinkedInUrl, Message, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('investor', N'Investor Two', N'i2@example.com', NULL, N'UAE', NULL, NULL, NULL, N'', NULL, NULL, '2026-10-03T10:00:00', N'en', 1, 2, N'closed', '2026-10-03T10:00:00');
        INSERT INTO NetworkApplications (Kind, FullName, Email, Phone, Country, Organization, Sectors, Stage, FundingSought, WebsiteUrl, Pitch, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('startup', N'Founder Two', N's2@example.com', N'+44 7', N'UK', N'Startup Two', NULL, NULL, NULL, NULL, NULL, '2026-10-04T11:00:00', N'en', 0, 0, NULL, '2026-10-04T11:00:00');

        INSERT INTO SponsorshipEnquiries (Unit, PackageId, PackageTitle, CompanyName, ContactName, Email, Phone, Message, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('tv', @tvpkg, N'باقة تلفزيون', N'شركة أولى', N'مسؤول', N't1@example.com', N'+20 2', N'نريد الرعاية', '2026-10-01T08:00:00', N'ar', 0, 0, NULL, '2026-10-01T08:00:00');
        INSERT INTO SponsorshipEnquiries (Unit, PackageId, PackageTitle, CompanyName, ContactName, Email, Phone, Message, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('forum', @pkg, N'باقة المنتدى', N'شركة المنتدى', N'Contact', N'fs1@example.com', NULL, NULL, '2026-10-02T09:00:00', N'en', 1, 1, N'call back', '2026-10-02T09:00:00');
        INSERT INTO SponsorshipEnquiries (Unit, PackageId, PackageTitle, CompanyName, ContactName, Email, Phone, Message, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('tv', NULL, NULL, N'Co Three', N'Person', N't2@example.com', NULL, NULL, '2026-10-03T10:00:00', N'en', 1, 2, NULL, '2026-10-03T10:00:00');
        INSERT INTO SponsorshipEnquiries (Unit, PackageId, PackageTitle, CompanyName, ContactName, Email, Phone, Message, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt)
            VALUES ('forum', NULL, N'باقة حُذفت', N'شركة رابعة', N'مسؤول رابع', N'fs2@example.com', N'+20 3', N'سطر\nسطر', '2026-10-04T11:00:00', N'ar', 0, 0, NULL, '2026-10-04T11:00:00');
        """;

    internal static async Task<AppDbContext> AtBeforeAsync()
    {
        var db = MigrationTests.NewContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Ids(db).Before);
        await db.Database.ExecuteSqlRawAsync(Fixture);
        return db;
    }

    private static Task<string> Json(AppDbContext db, string select) =>
        db.Database.SqlQueryRaw<string>("SELECT (" + select + " FOR JSON PATH, INCLUDE_NULL_VALUES) AS [Value]").SingleAsync().ContinueWith(t => t.Result ?? "[]");

    private static Task<int> Count(AppDbContext db, string sql) => db.Database.SqlQueryRaw<int>(sql).SingleAsync();

    /// <summary>
    /// The moved rows, before Up (old table) and after Up (new table, aliased to the old names). Written out here, NOT
    /// derived from the migration's own column map, so a wrong mapping in the migration is caught (negative control run).
    /// </summary>
    private static readonly Dictionary<string, (string Before, string After)> MovedSql = new()
    {
        ["forum-registrations"] = (
            "SELECT Id, FullName, Email, Phone, Interest, InterestOptionId, EventId, EventTitle, Organization, JobTitle, Country, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt FROM Registrations WHERE Kind = 'forum' ORDER BY Id",
            "SELECT Id, FullName, Email, Phone, Interest, InterestOptionId, EventId, EventTitle, Organization, JobTitle, Country, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt FROM ForumRegistrations ORDER BY Id"),
        ["startup-applications"] = (
            "SELECT Id, FullName, Email, Phone, Country, Organization, Sectors, Stage, FundingSought, WebsiteUrl, Pitch, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt FROM NetworkApplications WHERE Kind = 'startup' ORDER BY Id",
            "SELECT Id, FullName, Email, Phone, Country, StartupName AS Organization, Sector AS Sectors, Stage, FundingSought, WebsiteUrl, Pitch, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt FROM StartupApplications ORDER BY Id"),
        ["forum-sponsorship"] = (
            "SELECT Id, PackageId, PackageTitle, CompanyName, ContactName, Email, Phone, Message, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt FROM SponsorshipEnquiries WHERE Unit = 'forum' ORDER BY Id",
            "SELECT Id, PackageId, PackageTitle, CompanyName, ContactName, Email, Phone, Message, ConsentAt, Culture, IsRead, Status, AdminNote, CreatedAt FROM ForumSponsorshipEnquiries ORDER BY Id"),
    };

    /// <summary>The staying rows' columns that survive Up (every column but the discriminator and the dropped ones).</summary>
    private static async Task<(string Before, string After)> StayingAsync(AppDbContext db, SplitSharedLeadTables.Split s)
    {
        var cols = (await AdminControlMigrationTests.ColumnsAsync(db))[s.OldTable]
            .Where(c => c != s.Discriminator && !s.StayingDropped.Contains(c)).ToList();
        var list = string.Join(", ", cols.Select(c => "[" + c + "]"));
        return ($"SELECT {list} FROM [{s.OldTable}] WHERE [{s.Discriminator}] = '{s.StayingValue}' ORDER BY [Id]",
                $"SELECT {list} FROM [{s.OldTable}] ORDER BY [Id]");
    }

    /// <summary>The schema of the lead tables: columns (type, length, nullability, default), indexes (keys, includes, filter), FKs.</summary>
    internal static async Task<List<string>> SchemaAsync(AppDbContext db) => await db.Database.SqlQueryRaw<string>("""
        SELECT (t.name COLLATE DATABASE_DEFAULT) + '.' + (c.name COLLATE DATABASE_DEFAULT) + ' ' + (ty.name COLLATE DATABASE_DEFAULT) + '(' + CAST(c.max_length AS varchar(10)) + ') ' + IIF(c.is_nullable = 1, 'NULL', 'NOT NULL')
               + ' identity=' + CAST(c.is_identity AS varchar(1)) + ' default=' + ISNULL(d.definition COLLATE DATABASE_DEFAULT, '-') AS [Value]
        FROM sys.tables t JOIN sys.columns c ON c.object_id = t.object_id JOIN sys.types ty ON ty.user_type_id = c.user_type_id
        LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
        WHERE t.name IN ('Registrations', 'NetworkApplications', 'SponsorshipEnquiries', 'ForumRegistrations', 'StartupApplications', 'ForumSponsorshipEnquiries')
        UNION ALL
        SELECT 'index ' + (i.name COLLATE DATABASE_DEFAULT) + ' on ' + (OBJECT_NAME(i.object_id) COLLATE DATABASE_DEFAULT) + ' unique=' + CAST(i.is_unique AS varchar(1)) + ' filter=' + ISNULL(i.filter_definition COLLATE DATABASE_DEFAULT, '-')
               + ' keys=' + ISNULL((SELECT STRING_AGG(c.name COLLATE DATABASE_DEFAULT, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) FROM sys.index_columns ic JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                        WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 0), '-')
               + ' include=' + ISNULL((SELECT STRING_AGG(c.name COLLATE DATABASE_DEFAULT, ',') WITHIN GROUP (ORDER BY c.name) FROM sys.index_columns ic JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                        WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 1), '-')
        FROM sys.indexes i WHERE i.name IS NOT NULL AND OBJECT_NAME(i.object_id) IN ('Registrations', 'NetworkApplications', 'SponsorshipEnquiries', 'ForumRegistrations', 'StartupApplications', 'ForumSponsorshipEnquiries')
        UNION ALL
        SELECT 'fk ' + (fk.name COLLATE DATABASE_DEFAULT) + ' delete=' + (fk.delete_referential_action_desc COLLATE DATABASE_DEFAULT) FROM sys.foreign_keys fk
        WHERE OBJECT_NAME(fk.parent_object_id) IN ('Registrations', 'NetworkApplications', 'SponsorshipEnquiries', 'ForumRegistrations', 'StartupApplications', 'ForumSponsorshipEnquiries')
        UNION ALL
        SELECT 'table ' + (name COLLATE DATABASE_DEFAULT) FROM sys.tables WHERE name LIKE '[_][_]SplitSharedLeadTables%'
        """).ToListAsync().ContinueWith(t => t.Result.Order(StringComparer.Ordinal).ToList());

    /// <summary>Every row of the three old tables, every column, by name (column order on disk changes after Down).</summary>
    private static async Task<Dictionary<string, string>> OldTablesAsync(AppDbContext db, Dictionary<string, List<string>> columns)
    {
        var dump = new Dictionary<string, string>();
        foreach (var s in SplitSharedLeadTables.Splits)
            dump[s.OldTable] = await Json(db, "SELECT " + string.Join(", ", columns[s.OldTable].Order(StringComparer.Ordinal).Select(c => "[" + c + "]"))
                + $" FROM [{s.OldTable}] ORDER BY [Id]");
        return dump;
    }

    private static async Task<string> StateAfterUpAsync(AppDbContext db)
    {
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var parts = new List<string>();
        foreach (var s in SplitSharedLeadTables.Splits)
            foreach (var table in new[] { s.OldTable, s.NewTable })
                parts.Add(await Json(db, "SELECT " + string.Join(", ", columns[table].Select(c => "[" + c + "]")) + $" FROM [{table}] ORDER BY [Id]"));
        parts.Add(await Json(db, $"SELECT [Split], [Moved], [HighWaterId] FROM [{SplitSharedLeadTables.LogTable}] ORDER BY [Split]"));
        return string.Join("\n", parts);
    }

    [Fact] // Up moves every row of each moved kind with its id and every value; the staying rows keep theirs; counts match
    public async Task Up_moves_each_kind_to_its_own_table_with_ids_and_every_value()
    {
        await using var db = await AtBeforeAsync();
        var (_, target) = Ids(db);
        var before = new List<(SplitSharedLeadTables.Split S, string Moved, string Staying, int MovedCount, int StayingCount, string AfterMoved, string AfterStaying)>();
        foreach (var s in SplitSharedLeadTables.Splits)
        {
            var (movedSql, afterMovedSql) = MovedSql[s.Key];
            var (stayingSql, afterStayingSql) = await StayingAsync(db, s);
            before.Add((s, await Json(db, movedSql), await Json(db, stayingSql),
                await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{s.OldTable}] WHERE [{s.Discriminator}] = '{s.MovedValue}'"),
                await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{s.OldTable}] WHERE [{s.Discriminator}] = '{s.StayingValue}'"),
                afterMovedSql, afterStayingSql));
        }
        Assert.All(before, b => Assert.True(b.MovedCount >= 2 && b.StayingCount >= 2, b.S.Key)); // the fixture holds both kinds

        await db.GetService<IMigrator>().MigrateAsync(target);

        foreach (var b in before)
        {
            Assert.Equal(b.Moved, await Json(db, b.AfterMoved));           // ids, dates (100 ns), status, read, note, consent, FKs, snapshots
            Assert.Equal(b.Staying, await Json(db, b.AfterStaying));
            Assert.Equal(b.MovedCount, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{b.S.NewTable}]"));
            Assert.Equal(b.StayingCount, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{b.S.OldTable}]"));
            Assert.Equal(b.MovedCount, await Count(db, $"SELECT [Moved] AS [Value] FROM [{SplitSharedLeadTables.LogTable}] WHERE [Split] = N'{b.S.Key}'"));
            Assert.Equal(await Count(db, $"SELECT MAX([Id]) AS [Value] FROM [{b.S.NewTable}]"),
                await Count(db, $"SELECT [HighWaterId] AS [Value] FROM [{SplitSharedLeadTables.LogTable}] WHERE [Split] = N'{b.S.Key}'"));
        }
        // The discriminators are gone; no stash table is left behind.
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        Assert.DoesNotContain("Kind", columns["Registrations"]);
        Assert.DoesNotContain("Kind", columns["NetworkApplications"]);
        Assert.DoesNotContain("Unit", columns["SponsorshipEnquiries"]);
        Assert.Equal(0, await Count(db, "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name LIKE '%Stash%'"));

        // The model reads the moved rows (EF over the new tables): the forum registration with an event keeps the FK.
        Assert.Equal(2, await db.ForumRegistrations.CountAsync(r => r.EventId != null));
        Assert.Equal(3, await db.ForumRegistrations.CountAsync(r => r.Email.StartsWith("f")));
        // A new row continues after the highest moved id (no id is reused).
        var maxForum = await db.ForumRegistrations.MaxAsync(r => r.Id);
        db.ForumRegistrations.Add(new Models.ForumRegistration { FullName = "New", Email = "new@example.com", ConsentAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        Assert.True(await db.ForumRegistrations.MaxAsync(r => r.Id) > maxForum);
    }

    [Fact] // Down restores rows, schema, indexes, defaults and FKs exactly; Up again reaches the same state as the first Up
    public async Task Down_restores_exactly_and_Up_again_is_the_same()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var rowsBefore = await OldTablesAsync(db, columns);
        var schemaBefore = await SchemaAsync(db);

        await db.GetService<IMigrator>().MigrateAsync(target);
        var firstUp = await StateAfterUpAsync(db);
        var schemaUp = await SchemaAsync(db);
        Assert.NotEqual(schemaBefore, schemaUp);

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(rowsBefore, await OldTablesAsync(db, columns));
        Assert.Equal(schemaBefore, await SchemaAsync(db));   // no new table, no log, no re-id table, no extra default

        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal(firstUp, await StateAfterUpAsync(db));
        Assert.Equal(schemaUp, await SchemaAsync(db));
    }

    /// <summary>
    /// Ahmed's rollback is the generated script run by sqlcmd, not MigrateAsync: the same text as
    /// `dotnet ef migrations script SplitSharedLeadTables AddForumRegisterForms --idempotent`, sent batch by batch (split on
    /// GO lines only) over a plain connection, after <paramref name="session"/> (e.g. the classic sqlcmd's QI OFF).
    /// Returns the error that stopped it, or null. The connection is closed before returning (as sqlcmd exits).
    /// </summary>
    private static async Task<SqlException?> RunRollbackScriptAsync(AppDbContext db, string? session = null, bool twice = false)
    {
        var (before, target) = Ids(db);
        var script = db.GetService<IMigrator>().GenerateScript(target, before, MigrationsSqlGenerationOptions.Idempotent);
        var batches = System.Text.RegularExpressions.Regex.Split(script, @"^\s*GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Where(b => !string.IsNullOrWhiteSpace(b)).ToList();
        Assert.Single(batches);   // one transaction, one batch: every hand-written block must compile inside it
        // Not pooled: the session's SET options must not reach another test.
        await using var cn = new SqlConnection(new SqlConnectionStringBuilder(db.Database.GetConnectionString()) { Pooling = false }.ConnectionString);
        await cn.OpenAsync();
        if (session is not null)
        {
            await using var set = cn.CreateCommand();
            set.CommandText = session;
            await set.ExecuteNonQueryAsync();
        }
        try
        {
            for (var run = 0; run < (twice ? 2 : 1); run++)   // idempotent: a second run changes nothing
            {
                await using var cmd = cn.CreateCommand();
                cmd.CommandText = batches[0];
                await cmd.ExecuteNonQueryAsync();
            }
            return null;
        }
        catch (SqlException e) { return e; }
    }

    private static async Task<string> LastMigrationAsync(AppDbContext db) => (await db.Database.GetAppliedMigrationsAsync()).Last();

    [Theory] // F14 delta review: the generated script runs as written and restores exactly — also on the classic sqlcmd's QI OFF (D2-H1)
    [InlineData(null)]
    [InlineData("SET QUOTED_IDENTIFIER OFF;")]
    public async Task Rollback_script_runs_as_generated_and_restores_exactly(string? session)
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var rowsBefore = await OldTablesAsync(db, columns);
        var schemaBefore = await SchemaAsync(db);
        await db.GetService<IMigrator>().MigrateAsync(target);

        var error = await RunRollbackScriptAsync(db, session, twice: true);

        Assert.True(error is null, $"script stopped: {error?.Number} {error?.Message}; last migration now {await LastMigrationAsync(db)}");
        Assert.Equal(before, await LastMigrationAsync(db));
        Assert.Equal(rowsBefore, await OldTablesAsync(db, columns));
        Assert.Equal(schemaBefore, await SchemaAsync(db));
    }

    /// <summary>A failing rollback script leaves the database exactly at F14: history, rows, log and schema (D2-H1).</summary>
    private static async Task AssertScriptFailureLeavesF14Async(AppDbContext db, string sabotage, string undo, int expected)
    {
        var target = Ids(db).Target;
        await db.GetService<IMigrator>().MigrateAsync(target);
        await db.Database.ExecuteSqlRawAsync(sabotage);
        var state = await StateAfterUpAsync(db);
        var schema = await SchemaAsync(db);

        var error = await RunRollbackScriptAsync(db);

        var last = await LastMigrationAsync(db);
        var stateNow = await StateAfterUpAsync(db);   // throws if a new table is gone (a half rollback was committed)
        Assert.True(error is not null, $"the script did not stop; last migration now {last}");
        Assert.Equal(expected, error!.Number);
        Assert.Equal(target, last);
        Assert.Equal(state, stateNow);
        Assert.Equal(schema, await SchemaAsync(db));
        await db.Database.ExecuteSqlRawAsync(undo);
    }

    [Fact] // a statement error that is not a THROW (here 2714: the stash name is taken) stops the script before any row moves; history, rows and schema stay at F14
    public async Task Rollback_script_stopped_by_a_statement_error_leaves_F14_exactly()
    {
        await using var db = await AtBeforeAsync();
        var stash = SplitSharedLeadTables.StashPrefix + "ForumRegistrations";
        await AssertScriptFailureLeavesF14Async(db, $"CREATE TABLE [{stash}] ([x] int);", $"DROP TABLE [{stash}];", 2714);
    }

    [Fact] // the 50107 path through the script: rows that do not land in the old table stop Down, and nothing changes
    public async Task Rollback_script_stopped_by_50107_leaves_F14_exactly()
    {
        await using var db = await AtBeforeAsync();
        // An INSTEAD OF trigger swallows the inserts back into Registrations (the INSERT still reports its row count).
        await AssertScriptFailureLeavesF14Async(db,
            "EXEC(N'CREATE TRIGGER [__F14Swallow] ON [Registrations] INSTEAD OF INSERT AS BEGIN SET NOCOUNT ON; END');",
            "DROP TRIGGER [__F14Swallow];", 50107);
    }

    [Fact] // Down never loses a row: an id taken in the old table since Up gets a new id, logged; every other id is kept
    public async Task Down_re_ids_a_row_whose_id_was_taken_and_logs_it()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        await db.GetService<IMigrator>().MigrateAsync(target);

        // After Up both identities move on independently: a new quick registration and a new forum registration.
        db.Registrations.Add(new Models.Registration { FullName = "Quick After", Email = "qa@example.com", Culture = "ar", CreatedAt = new DateTime(2026, 12, 1) });
        await db.SaveChangesAsync();
        var quickId = await db.Registrations.Where(r => r.Email == "qa@example.com").Select(r => r.Id).SingleAsync();
        await db.Database.ExecuteSqlRawAsync(
            "SET IDENTITY_INSERT ForumRegistrations ON; INSERT INTO ForumRegistrations (Id, FullName, Email, Phone, Interest, ConsentAt, Culture, IsRead, Status, CreatedAt) " +
            "VALUES ({0}, N'Forum After', N'fa@example.com', N'', N'', '2026-12-02T10:00:00', N'en', 1, 1, '2026-12-02T10:00:00'); SET IDENTITY_INSERT ForumRegistrations OFF;", quickId);
        var forumIds = await db.ForumRegistrations.OrderBy(r => r.Id).Select(r => r.Id).ToListAsync();

        await db.GetService<IMigrator>().MigrateAsync(before);

        // The quick row kept its id; the colliding forum row got a new one; the other forum rows kept theirs.
        Assert.Equal("quick", await db.Database.SqlQueryRaw<string>("SELECT Kind AS [Value] FROM Registrations WHERE Id = {0}", quickId).SingleAsync());
        Assert.Equal("qa@example.com", await db.Database.SqlQueryRaw<string>("SELECT Email AS [Value] FROM Registrations WHERE Id = {0}", quickId).SingleAsync());
        var newId = await Count(db, "SELECT Id AS [Value] FROM Registrations WHERE Email = N'fa@example.com' AND Kind = 'forum'");
        Assert.NotEqual(quickId, newId);
        Assert.Equal((quickId, newId), await db.Database.SqlQueryRaw<ReId>(
            $"SELECT OldId, NewId FROM [{SplitSharedLeadTables.ReIdTable}] WHERE Split = N'forum-registrations'").SingleAsync().ContinueWith(t => (t.Result.OldId, t.Result.NewId)));
        foreach (var id in forumIds.Where(i => i != quickId))
            Assert.Equal("forum", await db.Database.SqlQueryRaw<string>("SELECT Kind AS [Value] FROM Registrations WHERE Id = {0}", id).SingleAsync());
        // Every value of the re-id'd row came back.
        Assert.Equal("""[{"FullName":"Forum After","ConsentAt":"2026-12-02T10:00:00","Culture":"en","IsRead":true,"Status":1}]""",
            await Json(db, "SELECT FullName, ConsentAt, Culture, IsRead, Status FROM Registrations WHERE Email = N'fa@example.com'"));
    }

    internal sealed class ReId
    {
        public int OldId { get; set; }
        public int NewId { get; set; }
    }

    /// <summary>One contaminated row each; the guard must stop Up and leave the database untouched.</summary>
    public static TheoryData<string, int> Contaminations => new()
    {
        { "UPDATE Registrations SET Organization = N'x' WHERE Email = 'q1@example.com'", 50102 },              // quick row, dropped column
        { "UPDATE Registrations SET ConsentAt = '2026-10-01' WHERE Email = 'q2@example.com'", 50102 },
        { "UPDATE NetworkApplications SET Pitch = N'x' WHERE Email = 'i1@example.com'", 50102 },               // investor, dropped column
        { "UPDATE NetworkApplications SET LinkedInUrl = N'x' WHERE Email = 's1@example.com'", 50103 },         // startup, column not carried
        { "UPDATE NetworkApplications SET Message = N'x' WHERE Email = 's2@example.com'", 50103 },
        { "UPDATE Registrations SET ConsentAt = NULL WHERE Email = 'f2@example.com'", 50104 },                // forum row, required in the new table
        { "UPDATE Registrations SET Kind = 'Forum' WHERE Email = 'f1@example.com'", 50101 },                  // unknown discriminator (case)
        { "UPDATE SponsorshipEnquiries SET Unit = 'radio' WHERE Email = 't1@example.com'", 50101 },
        // F14 security L1: SQL Server's `=` ignores trailing spaces; DATALENGTH makes «forum » an unknown value.
        { "UPDATE Registrations SET Kind = 'forum ' WHERE Email = 'f1@example.com'", 50101 },
        { "UPDATE NetworkApplications SET Kind = 'startup ' WHERE Email = 's1@example.com'", 50101 },
        { "UPDATE SponsorshipEnquiries SET Unit = 'tv ' WHERE Email = 't1@example.com'", 50101 },
    };

    [Theory]
    [MemberData(nameof(Contaminations))]
    public async Task Up_refuses_a_row_that_would_lose_data_and_changes_nothing(string contaminate, int error)
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        await db.Database.ExecuteSqlRawAsync(contaminate);
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var rows = await OldTablesAsync(db, columns);
        var schema = await SchemaAsync(db);

        var e = await Assert.ThrowsAsync<SqlException>(() => db.GetService<IMigrator>().MigrateAsync(target));
        Assert.Equal(error, e.Number);
        Assert.Contains("SplitSharedLeadTables", e.Message);
        Assert.DoesNotContain("@example.com", e.Message);   // no personal data in the error

        Assert.Equal(before, (await db.Database.GetAppliedMigrationsAsync()).Last());
        Assert.Equal(rows, await OldTablesAsync(db, columns));
        Assert.Equal(schema, await SchemaAsync(db));
    }

    /// <summary>
    /// Runs a probe from a SECOND connection when the migration reaches a given batch: a locking read of each old table
    /// with a short lock timeout. 1222 = blocked by the migration's lock; 0 = the read went through.
    /// </summary>
    private sealed class LockProbe(string connectionString, string[] tables, params string[] markers) : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
    {
        public readonly List<string> Results = [];
        private readonly HashSet<string> done = [];

        private async Task ProbeAsync(System.Data.Common.DbCommand command)
        {
            var marker = markers.FirstOrDefault(m => command.CommandText.Contains(m, StringComparison.Ordinal) && !done.Contains(m));
            if (marker is null) return;
            done.Add(marker);
            await using var other = new SqlConnection(connectionString);
            await other.OpenAsync();
            foreach (var table in tables)
            {
                await using var cmd = other.CreateCommand();
                cmd.CommandText = $"SET LOCK_TIMEOUT 300; SELECT COUNT(*) FROM [{table}] WITH (READCOMMITTEDLOCK);";
                try { await cmd.ExecuteScalarAsync(); Results.Add($"{marker}|{table}|0"); }
                catch (SqlException e) { Results.Add($"{marker}|{table}|{e.Number}"); }
            }
        }

        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> NonQueryExecutingAsync(
            System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await ProbeAsync(command);
            return result;
        }

        public override Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> NonQueryExecuting(
            System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result)
        {
            ProbeAsync(command).GetAwaiter().GetResult();
            return result;
        }
    }

    [Fact] // F14 security M1: from the guards to the commit, the old tables cannot be read or written by another connection
    public async Task Up_locks_the_old_tables_until_commit()
    {
        string cs, target;
        await using (var setup = await AtBeforeAsync())
        {
            cs = setup.Database.GetConnectionString()!;
            target = Ids(setup).Target;
        }
        // Two windows of the security review: the move (stash → DELETE) and the scaffold's DropColumn of the discriminator.
        var probe = new LockProbe(cs, OldTables, "THROW 50101", "INTO [" + SplitSharedLeadTables.StashPrefix + "ForumRegistrations]", "DROP COLUMN [Kind]");
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).AddInterceptors(probe).Options);
        await db.GetService<IMigrator>().MigrateAsync(target);

        Assert.Equal(9, probe.Results.Count);   // 3 windows × 3 tables (the probe ran at every window)
        Assert.All(probe.Results, r => Assert.EndsWith("|1222", r));
        Assert.Equal(target, (await db.Database.GetAppliedMigrationsAsync()).Last());
        // After commit the tables are free again.
        await using var after = new SqlConnection(cs);
        await after.OpenAsync();
        await using var read = after.CreateCommand();
        read.CommandText = "SET LOCK_TIMEOUT 300; SELECT COUNT(*) FROM [Registrations] WITH (READCOMMITTEDLOCK);";
        Assert.Equal(3, (int)(await read.ExecuteScalarAsync())!);
    }

    private static readonly string[] OldTables = ["Registrations", "NetworkApplications", "SponsorshipEnquiries"];
    private static readonly string[] NewTables = ["ForumRegistrations", "StartupApplications", "ForumSponsorshipEnquiries"];

    [Fact] // F14 delta review D-M1: Down locks the new tables (and the old ones) from its first statement until commit
    public async Task Down_locks_the_new_and_old_tables_until_commit()
    {
        string cs, before, target;
        await using (var setup = await AtBeforeAsync())
        {
            cs = setup.Database.GetConnectionString()!;
            (before, target) = Ids(setup);
            await setup.GetService<IMigrator>().MigrateAsync(target);
        }
        // Windows: the stash of the new rows, the scaffold's DROP TABLE of a new table, the rows going back (DownAfter).
        var probe = new LockProbe(cs, [.. NewTables, .. OldTables],
            "INTO [" + SplitSharedLeadTables.StashPrefix + "ForumRegistrations] FROM [ForumRegistrations]",
            "DROP TABLE [ForumRegistrations]",
            "SET IDENTITY_INSERT [Registrations] ON");
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).AddInterceptors(probe).Options);
        await db.GetService<IMigrator>().MigrateAsync(before);

        Assert.Equal(18, probe.Results.Count);   // 3 windows × 6 tables (the probe ran at every window)
        Assert.All(probe.Results, r => Assert.EndsWith("|1222", r));
        Assert.Equal(before, (await db.Database.GetAppliedMigrationsAsync()).Last());
        await using var after = new SqlConnection(cs);
        await after.OpenAsync();
        await using var read = after.CreateCommand();
        read.CommandText = "SET LOCK_TIMEOUT 300; SELECT COUNT(*) FROM [Registrations] WITH (READCOMMITTEDLOCK);";
        Assert.Equal(6, (int)(await read.ExecuteScalarAsync())!);
    }

    [Fact] // the guards pass on the clean fixture (so the refusals above are about the contamination, not the fixture)
    public async Task The_guards_pass_on_a_clean_database()
    {
        await using var db = await AtBeforeAsync();
        foreach (var sql in SplitSharedLeadTables.GuardSql()) await db.Database.ExecuteSqlRawAsync(sql);
    }
}
