using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// The data steps of AddForumLandingFooter (F18). Every literal is FROZEN here: the Arabic verbatim from the reference
    /// landing's footer (`Landing-Page-منتدى-الابتكار-2027/index.html`), the English written for it, the forum's names as
    /// AddForumLanding fixed them. The copyright's year is <c>{year}</c> (ContentText.WithYear).
    /// Up: (1) the log table; (2) the footer keys, each INSERTed only where missing; (3) the forum's email and two extra phones
    /// set to the reference's values where still empty, each logged; (4) /forum's patronage, editions and contact sections
    /// hidden where still visible, each logged. Down: the logged sections shown again where still hidden; the logged contact
    /// cells set back to their logged earlier value (empty, blank or NULL) where they still hold Up's value (a value that was there before Up is never logged, so never
    /// erased); the keys deleted while byte-equal to what Up wrote; the log table dropped.
    /// </summary>
    public partial class AddForumLandingFooter
    {
        private const string Bin = "COLLATE Latin1_General_100_BIN2";

        /// <summary>The migration-owned log (not an EF entity): the rows Up changed, for Down — the PageSections rows it hid and
    /// the SiteContents contact cells it filled (TableName + the row's Id, and the cell's earlier value).</summary>
        public const string LogTable = "__AddForumLandingFooterLog";

        // ── SiteContents: key, Arabic, English ──

        public static readonly string[][] NewKeys =
        [
            ["forum_footer_text",
                "منتدى الابتكار والاستثمار العربي – النسخة الخامسة، بالتعاون مع قطاع الشؤون الاقتصادية بجامعة الدول العربية.",
                "Arab Innovation & Investment Forum – 5th Edition, in cooperation with the Economic Affairs Sector of the League of Arab States."],
            ["forum_footer_contact_title", "تواصل معنا", "Contact us"],
            ["forum_footer_links_title", "روابط سريعة", "Quick links"],
            ["forum_footer_link_attend", "تسجيل الحضور", "Register to attend"],
            ["forum_footer_link_exhibit", "حجز جناح", "Book a booth"],
            ["forum_footer_link_partner", "الشراكات والرعاية", "Partnerships & sponsorship"],
            ["forum_footer_link_startup", "مسابقة الشركات الناشئة", "Startup competition"],
            ["forum_footer_copyright",
                "© {year} إنوفست القابضة للاستثمار والابتكار · منتدى الابتكار والاستثمار العربي",
                "© {year} Innovest Holding for Investment & Innovation · Arab Innovation & Investment Forum"],
        ];

        /// <summary>
        /// The reference footer's contact values for the three forum contact keys AddForumLanding seeded EMPTY (shown "once the
        /// admin fills them"): written only while the cell is still empty, so an admin's value is never overwritten. Neutral
        /// keys (Arabic column only). The address and the first phone already hold values and are not touched.
        /// </summary>
        public static readonly (string Key, string Value)[] FilledContacts =
        [
            ("forum_contact_email", "info@innovest-arab.com"),
            ("forum_contact_phone_2", "+20 10 0082 0029"),
            ("forum_contact_phone_3", "+20 11 4141 0808"),
        ];

        /// <summary>The legacy sections of /forum that the reference landing does not have (shown since F13a's MovedLegacy).</summary>
        public static readonly string[] HiddenSections = ["patronage", "editions", "contact"];

        private static string L(string value) => value is null ? "NULL" : "N'" + value.Replace("'", "''") + "'";

        private static string Eq(string column, string value) =>
            value is null ? $"{column} IS NULL" : $"{column} {Bin} = {L(value)}";

        /// <summary>The statements of Up, in order (a re-run is a no-op).</summary>
        public static IReadOnlyList<string> UpSql()
        {
            var sql = new List<string>
            {
                $"IF OBJECT_ID(N'[{LogTable}]') IS NULL CREATE TABLE [{LogTable}] (" +
                "[Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY, [TableName] varchar(20) NOT NULL, [RowId] int NOT NULL, [OldValue] nvarchar(max) NULL);",
            };
            var keys = string.Join(",\n", NewKeys.Select(r => $"({L(r[0])}, {L(r[1])}, CAST({L(r[2])} AS nvarchar(max)))"));
            sql.Add("INSERT INTO SiteContents (SectionKey, ContentAr, ContentEn, UpdatedAt)\n" +
                    $"SELECT v.K, v.Ar, v.En, SYSUTCDATETIME() FROM (VALUES\n{keys}\n) v(K, Ar, En) " +
                    "WHERE NOT EXISTS (SELECT 1 FROM SiteContents s WHERE s.SectionKey = v.K);");
            foreach (var (key, value) in FilledContacts)
            {
                const string empty = "LTRIM(RTRIM(ISNULL(ContentAr, N''))) = N''";
                sql.Add($"INSERT INTO [{LogTable}] ([TableName], [RowId], [OldValue]) SELECT 'SiteContents', Id, ContentAr FROM SiteContents WHERE SectionKey = {L(key)} AND {empty};");
                sql.Add($"UPDATE SiteContents SET ContentAr = {L(value)} WHERE SectionKey = {L(key)} AND {empty};");
            }
            var sections = string.Join(", ", HiddenSections.Select(s => $"'{s}'"));
            sql.Add($"INSERT INTO [{LogTable}] ([TableName], [RowId]) SELECT 'PageSections', Id FROM PageSections " +
                    $"WHERE PageKey = 'forum' AND SectionKey IN ({sections}) AND IsVisible = 1;");
            sql.Add($"UPDATE PageSections SET IsVisible = 0 WHERE PageKey = 'forum' AND SectionKey IN ({sections}) AND IsVisible = 1;");
            return sql;
        }

        /// <summary>The statements of Down, in order.</summary>
        public static IReadOnlyList<string> DownSql()
        {
            var sql = new List<string>
            {
                $"UPDATE s SET s.IsVisible = 1 FROM PageSections s JOIN [{LogTable}] l ON l.[TableName] = 'PageSections' AND l.[RowId] = s.Id WHERE s.IsVisible = 0;",
            };
            foreach (var (key, value) in FilledContacts)
                sql.Add($"UPDATE s SET s.ContentAr = l.[OldValue] FROM SiteContents s JOIN [{LogTable}] l ON l.[TableName] = 'SiteContents' AND l.[RowId] = s.Id " +
                        $"WHERE s.SectionKey = {L(key)} AND {Eq("s.ContentAr", value)};");
            foreach (var r in NewKeys)
                sql.Add($"DELETE FROM SiteContents WHERE SectionKey = {L(r[0])} AND {Eq("ContentAr", r[1])} AND {Eq("ContentEn", r[2])};");
            sql.Add($"DROP TABLE [{LogTable}];");
            return sql;
        }
    }
}
