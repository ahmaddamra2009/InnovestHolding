using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// The data steps of AlignForumFooterLinksAndPackagesEn. Every literal is FROZEN here.
    /// Up: (1) the log table; (2) the footer's quick links copied from their old keys into forum_footer_links (only while the
    /// list has no row), each inserted Id logged; (3) each package's English bullets replaced while the cell still equals the
    /// old text byte for byte (BIN2), the row Id logged first. A re-run changes nothing.
    /// Down: (1) a logged package row whose cell still equals the new text gets the old text back; (2) the logged footer rows
    /// are deleted; (3) the log table is dropped.
    /// </summary>
    public partial class AlignForumFooterLinksAndPackagesEn
    {
        private const string Bin = "COLLATE Latin1_General_100_BIN2";

        /// <summary>The migration-owned log (not an EF entity): (Step, RowId) — "link" = a footer row Up inserted,
        /// "package{n}" = a package row whose English bullets edit n changed.</summary>
        public const string LogTable = "__AlignForumFooterLinksAndPackagesEnLog";

        /// <summary>The list (ContentItemGroups.ForumFooterLinks at the time of writing).</summary>
        public const string Group = "forum_footer_links";

        /// <summary>The copied links in the old footer's order (the register tabs in page order, ForumRegisterTabs.All, then
        /// the volunteers and the videos): the old key and the target the footer gave it.</summary>
        public static readonly (string Key, string Target)[] Links =
        [
            ("forum_footer_link_attend", "#register-attend"),
            ("forum_footer_link_package", "#register-package"),
            ("forum_footer_link_exhibit", "#register-exhibit"),
            ("forum_footer_link_partner", "#register-partner"),
            ("forum_footer_link_startup", "#register-startup"),
            ("forum_footer_link_volunteer", "#volunteer"),
            ("forum_footer_link_videos", "#videos"),
        ];

        /// <summary>The keys the list replaces: no longer read nor in the registry (ContentKeys); left in SiteContents.</summary>
        public static readonly string[] RetiredKeys = [.. Links.Select(l => l.Key)];

        /// <summary>F20 (lead): the figures strip and the programme's tracks render no lead sentence, so their intro fields
        /// left the admin editor and the registry (ContentItemGroups: intro: false). No longer edited; the rows (inserted by
        /// AddForumLanding) stay in SiteContents, unread. This migration does not touch them.</summary>
        public static readonly string[] RetiredIntroKeys = ["section_forum_stats_intro", "section_forum_tracks_intro"];

        /// <summary>An English bullets edit of a package (matched by its English title; Ids differ across databases).</summary>
        public sealed record PackageEdit(string TextEn, string Old, string New);

        public static readonly PackageEdit[] PackageEdits =
        [
            new("Premium participation",
                "The opening at the League of Arab States\nA dedicated podcast episode and a TV appearance\nB2B meetings on all forum days\nThe closing dinner and a photo session\n5 extra invitations {(general admission)}\n50% off INNOVEST events in 2027",
                "Arab League opening\nDedicated podcast episode and TV appearance\nB2B meetings on all days\nClosing dinner and photo session\n5 extra invitations {(general admission)}\n50% off INNOVEST events in 2027"),
            new("Gold participation",
                "The opening at the League of Arab States\nParticipation in a podcast episode\nB2B meetings and media coverage\nThe closing dinner and a photo session\n3 extra invitations {(general admission)}\n25% off INNOVEST events in 2027",
                "Arab League opening\nPodcast participation\nB2B meetings and media coverage\nClosing dinner and photo session\n3 extra invitations {(general admission)}\n25% off INNOVEST events in 2027"),
            new("Silver participation",
                "B2B business meetings\nExhibition access\nMedia coverage and a photo session\nA participation shield\n1 extra invitation {(general admission)}\n10% off INNOVEST events in 2027",
                "B2B meetings\nExhibition access\nMedia coverage and photo session\nParticipation shield\n1 extra invitation {(general admission)}\n10% off INNOVEST events in 2027"),
            new("General admission",
                "Forum events on 12 and 13 January only\nCairo International Exhibition & Convention Centre",
                "12 and 13 January only\nCairo International Exhibition & Convention Centre"),
            new("Exhibition booth",
                "A private 3 × 2 m space on 12 and 13 January\nB2B meetings, media coverage and a business dinner invitation",
                "Private 3 × 2 m space on 12 and 13 January\nB2B meetings, media coverage and a business dinner invitation"),
        ];

        private static string L(string value) => value is null ? "NULL" : "N'" + value.Replace("'", "''") + "'";

        private static string PackageRow(PackageEdit e) => $"[Group] = 'forum_packages' AND TextEn {Bin} = {L(e.TextEn)}";

        /// <summary>The statements of Up, in order (a re-run is a no-op).</summary>
        public static IReadOnlyList<string> UpSql()
        {
            var sql = new List<string>
            {
                $"IF OBJECT_ID(N'[{LogTable}]') IS NULL CREATE TABLE [{LogTable}] (" +
                "[Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY, [Step] varchar(20) NOT NULL, [RowId] int NOT NULL);",
            };
            // Footer links: label → Text, trimmed (English NULL when blank: the page falls back to Arabic), target → LinkUrl.
            // Only a key whose Arabic label is not blank (a blank one showed nothing).
            var sources = string.Join(",\n", Links.Select((l, i) => $"({i + 1}, {L(l.Key)}, {L(l.Target)})"));
            sql.Add($"IF NOT EXISTS (SELECT 1 FROM ContentItems WHERE [Group] = '{Group}')\n" +
                    "INSERT INTO ContentItems ([Group], SortOrder, TextAr, TextEn, LinkUrl, IsActive, CreatedAt)\n" +
                    $"OUTPUT 'link', inserted.Id INTO [{LogTable}] ([Step], [RowId])\n" +
                    $"SELECT '{Group}', ROW_NUMBER() OVER (ORDER BY v.O), LEFT(LTRIM(RTRIM(c.ContentAr)), 500), LEFT(NULLIF(LTRIM(RTRIM(c.ContentEn)), N''), 500), v.U, 1, SYSUTCDATETIME()\n" +
                    $"FROM (VALUES\n{sources}\n) v(O, K, U)\n" +
                    "JOIN SiteContents c ON c.SectionKey = v.K\n" +
                    "WHERE ISNULL(LTRIM(RTRIM(c.ContentAr)), N'') <> N'';");
            for (var i = 0; i < PackageEdits.Length; i++)
            {
                var e = PackageEdits[i];
                var where = $"{PackageRow(e)} AND DescriptionEn {Bin} = {L(e.Old)}";
                sql.Add($"INSERT INTO [{LogTable}] ([Step], [RowId]) SELECT 'package{i}', Id FROM ContentItems WHERE {where};");
                sql.Add($"UPDATE ContentItems SET DescriptionEn = {L(e.New)} WHERE {where};");
            }
            return sql;
        }

        /// <summary>The statements of Down, in order.</summary>
        public static IReadOnlyList<string> DownSql()
        {
            var sql = new List<string>();
            for (var i = PackageEdits.Length - 1; i >= 0; i--)
            {
                var e = PackageEdits[i];
                sql.Add($"UPDATE t SET t.DescriptionEn = {L(e.Old)} FROM ContentItems t JOIN [{LogTable}] l ON l.[Step] = 'package{i}' AND l.[RowId] = t.Id " +
                        $"WHERE t.DescriptionEn {Bin} = {L(e.New)};");
            }
            sql.Add($"DELETE FROM ContentItems WHERE [Group] = '{Group}' AND Id IN (SELECT [RowId] FROM [{LogTable}] WHERE [Step] = 'link');");
            sql.Add($"IF OBJECT_ID(N'[{LogTable}]') IS NOT NULL DROP TABLE [{LogTable}];");
            return sql;
        }
    }
}
