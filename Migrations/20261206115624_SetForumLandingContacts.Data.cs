using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// The data steps of SetForumLandingContacts. Every literal is FROZEN here: the Arabic verbatim from the reference landing's
    /// footer (`Landing-Page-منتدى-الابتكار-2027/index.html`), the English address written for it. Phones in the admin's
    /// international form (rule Phone), in the reference's order. Neutral keys keep their English column NULL.
    /// Up: (1) the log table; (2) for each key, a cell pair that differs (BIN2) from the target is logged (Id, ContentAr,
    /// ContentEn) and set. A re-run changes nothing. Down: each logged row whose cells still hold Up's value gets its logged
    /// values back; the log table dropped.
    /// </summary>
    public partial class SetForumLandingContacts
    {
        private const string Bin = "COLLATE Latin1_General_100_BIN2";

        /// <summary>The migration-owned log (not an EF entity): the SiteContents rows Up changed and their earlier values.</summary>
        public const string LogTable = "__SetForumLandingContactsLog";

        /// <summary>Key, Arabic, English (null = the neutral key's English column stays NULL).</summary>
        public static readonly string[][] Contacts =
        [
            ["forum_contact_email", "info@innovest-arab.com", null],
            ["forum_contact_phone", "+20 10 0082 0029", null],
            ["forum_contact_phone_2", "+20 11 4141 0808", null],
            ["forum_contact_phone_3", "+20 15 1520 4475", null],
            ["forum_contact_address",
                "3 عمارات العبور، الدور التاسع، شارع صلاح سالم، القاهرة، مصر",
                "3 Al-Obour Buildings, 9th Floor, Salah Salem St., Cairo, Egypt"],
            ["forum_contact_website", "https://www.innovest-arab.com", null],
        ];

        private static string L(string value) => value is null ? "NULL" : "N'" + value.Replace("'", "''") + "'";

        private static string Eq(string column, string value) =>
            // ISNULL: a NULL cell compares as empty, so NOT(...) is never unknown and a NULL cell is changed too.
            value is null ? $"{column} IS NULL" : $"ISNULL({column}, N'') {Bin} = {L(value)}";

        private static string Same(string alias, string[] r) => $"{Eq(alias + "ContentAr", r[1])} AND {Eq(alias + "ContentEn", r[2])}";

        /// <summary>The statements of Up, in order (a re-run is a no-op).</summary>
        public static IReadOnlyList<string> UpSql()
        {
            var sql = new List<string>
            {
                $"IF OBJECT_ID(N'[{LogTable}]') IS NULL CREATE TABLE [{LogTable}] (" +
                "[Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY, [RowId] int NOT NULL, [ContentAr] nvarchar(max) NULL, [ContentEn] nvarchar(max) NULL);",
            };
            foreach (var r in Contacts)
            {
                var differs = $"SectionKey = {L(r[0])} AND NOT ({Same("", r)})";
                sql.Add($"INSERT INTO [{LogTable}] ([RowId], [ContentAr], [ContentEn]) SELECT Id, ContentAr, ContentEn FROM SiteContents WHERE {differs};");
                sql.Add($"UPDATE SiteContents SET ContentAr = {L(r[1])}, ContentEn = {L(r[2])} WHERE {differs};");
            }
            return sql;
        }

        /// <summary>The statements of Down, in order.</summary>
        public static IReadOnlyList<string> DownSql()
        {
            var sql = new List<string>();
            foreach (var r in Contacts)
                sql.Add($"UPDATE s SET s.ContentAr = l.[ContentAr], s.ContentEn = l.[ContentEn] FROM SiteContents s JOIN [{LogTable}] l ON l.[RowId] = s.Id " +
                        $"WHERE s.SectionKey = {L(r[0])} AND {Same("s.", r)};");
            sql.Add($"DROP TABLE [{LogTable}];");
            return sql;
        }
    }
}
