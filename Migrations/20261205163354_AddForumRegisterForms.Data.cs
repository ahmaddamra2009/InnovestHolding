using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// The data steps of AddForumRegisterForms (F13b). Every literal is FROZEN here: the Arabic verbatim from the INNOVEST 2027
    /// landing (`.claude/work/f13-forum-landing/source/index.html`, register section: intros, options — dates unchanged), the
    /// English from Layla's UX-SPEC §7 (the three options UX left as "…" from Khaled's ARCHITECTURE-F13b §3.1, marked †).
    ///
    /// Up, in order: (1) the log table; (2) the register section's content keys, each INSERTed only where missing; (3) the
    /// seven option lists, a group only while it has no row; (4) the forum page's `register` section row where missing
    /// (logged); (5) the landing's buttons that still hold F13a's seed switched to the on-page forms (#register-…), each
    /// changed cell logged — an admin's own choice is never overwritten. No lead row is touched.
    /// Down: (0) THROW while any of the four forum register tables holds a row (personal data is never dropped silently;
    /// A9); (1) the buttons back where they still hold Up's value; (2) the section row Up inserted; (3) the option rows and
    /// keys while byte-equal to what Up wrote; (4) the log table. The tables themselves are dropped by the schema part.
    /// </summary>
    public partial class AddForumRegisterForms
    {
        private const string Bin = "COLLATE Latin1_General_100_BIN2";

        /// <summary>The migration-owned log (not an EF entity): what Up changed or inserted, for Down.</summary>
        public const string LogTable = "__AddForumRegisterFormsLog";

        /// <summary>The four tables (Down refuses while any holds a row).</summary>
        public static readonly string[] FormTables =
            ["ForumAttendRegistrations", "ForumExhibitBookings", "ForumPartnerRequests", "ForumStartupApplications"];

        public const string RefuseDownMessage =
            "Forum register tables hold submissions: export and delete them before rolling back AddForumRegisterForms.";

        // ── SiteContents: key, Arabic, English (NULL = neutral or no English) ──

        public const string AttendIntroAr =
            "التسجيل المسبق ليومي 12 و13 يناير في قاعة نفرتيتي. حضور يوم 11 يناير في الجامعة العربية بالدعوة، ويمكنك طلب دعوة من هنا.";
        public const string ExhibitIntroAr =
            "المعرض يومي 12 و13 يناير في قاعة نفرتيتي. خصم 20% للحجز حتى 14 ديسمبر، وآخر موعد للحجز 31 ديسمبر.";
        public const string PartnerIntroAr =
            "اطلب ملف الرعاية، وسيرتب فريقنا اجتماعاً لعرض الباقات القطاعية المناسبة لأهدافكم.";
        public const string StartupIntroAr =
            "التقديم في المسابقة من 4 إلى 17 ديسمبر 2026. تتأهل 50 شركة للمعرض، والنهائي أمام شبكة الملائكة العرب يوم 13 يناير.";

        private const string SuccessAr = "تم استلام طلبك بنجاح. سيتواصل معك فريق المنتدى قريباً.";
        private const string SuccessEn = "Your request has been received. The forum team will be in touch shortly.";

        public static readonly string[][] NewKeys =
        [
            ["forum_register_kicker", "التسجيل", "Registration"],
            ["forum_register_title", "اختر طريقة {مشاركتك}", "Choose how you'll {take part}"],
            ["forum_register_text", "سجّل بياناتك وسيتواصل معك فريق المنتدى لتأكيد التسجيل.",
                "Submit your details and the forum team will contact you to confirm your registration."],
            ["forum_register_tablist_label", "نوع التسجيل", "Registration type"],

            ["forum_reg_attend_on", "1", null],
            ["forum_reg_attend_tab", "الحضور", "Attend"],
            ["forum_reg_attend_title", "سجّل حضورك", "Register to attend"],
            ["forum_reg_attend_intro", AttendIntroAr,
                "Advance registration for 12 and 13 January in Nefertiti Hall. Attendance on 11 January at the Arab League is by invitation; you can request an invitation here."],
            ["forum_reg_attend_submit", "أرسل التسجيل", "Submit registration"],
            ["forum_reg_attend_consent", "أوافق على تواصل فريق المنتدى معي بخصوص التسجيل والتحديثات.",
                "I agree to the forum team contacting me about my registration and updates."],
            ["forum_reg_attend_foot", "", null],
            ["forum_reg_attend_success", SuccessAr, SuccessEn],

            ["forum_reg_exhibit_on", "1", null],
            ["forum_reg_exhibit_tab", "المعرض", "Exhibit"],
            ["forum_reg_exhibit_title", "احجز جناحك في المعرض", "Book your exhibition booth"],
            ["forum_reg_exhibit_intro", ExhibitIntroAr,
                "The exhibition runs on 12 and 13 January in Nefertiti Hall. Book by 14 December for a 20% discount; the final booking deadline is 31 December."],
            ["forum_reg_exhibit_submit", "اطلب عرض الأجنحة", "Request the booth offer"],
            ["forum_reg_exhibit_consent", "أوافق على تواصل فريق المنتدى معي لإرسال عرض الأجنحة.",
                "I agree to the forum team contacting me to send the booth offer."],
            ["forum_reg_exhibit_foot", "سنرسل لك المخطط والأسعار خلال يومي عمل", "We'll send you the floor plan and prices within two working days"],
            ["forum_reg_exhibit_success", SuccessAr, SuccessEn],

            ["forum_reg_partner_on", "1", null],
            ["forum_reg_partner_tab", "الشراكات", "Partner"],
            ["forum_reg_partner_title", "كن شريكاً أو راعياً", "Become a partner or sponsor"],
            ["forum_reg_partner_intro", PartnerIntroAr,
                "Request the sponsorship pack and our team will arrange a meeting to present the sector packages that fit your goals."],
            ["forum_reg_partner_submit", "اطلب ملف الرعاية", "Request the sponsorship pack"],
            ["forum_reg_partner_consent", "أوافق على تواصل فريق المنتدى معي.", "I agree to the forum team contacting me."],
            ["forum_reg_partner_foot", "", null],
            ["forum_reg_partner_success", SuccessAr, SuccessEn],

            ["forum_reg_startup_on", "1", null],
            ["forum_reg_startup_tab", "الشركات الناشئة", "Startups"],
            ["forum_reg_startup_title", "قدّم شركتك الناشئة", "Apply with your startup"],
            ["forum_reg_startup_intro", StartupIntroAr,
                "Competition applications run from 4 to 17 December 2026. Fifty companies qualify for the exhibition, and the final is before the Arab Angel Investors Network on 13 January."],
            ["forum_reg_startup_submit", "أرسل طلب التقديم", "Submit application"],
            ["forum_reg_startup_consent", "أوافق على شروط المسابقة وتواصل فريق المنتدى معي.",
                "I accept the competition terms and agree to the forum team contacting me."],
            ["forum_reg_startup_foot", "", null],
            ["forum_reg_startup_success", SuccessAr, SuccessEn],
        ];

        // ── ContentItems: the seven option lists (Arabic = the source's <option> texts, in order) ──

        public static readonly (string Group, (string Ar, string En)[] Rows)[] OptionGroups =
        [
            ("forum_attend_roles",
            [
                ("رائد أعمال", "Entrepreneur"), ("مستثمر", "Investor"), ("جهة حكومية", "Government entity"),
                ("شركة / مؤسسة", "Company / organisation"), ("أكاديمي / طالب", "Academic / student"), ("إعلام", "Media"), ("أخرى", "Other"),
            ]),
            ("forum_attend_days",
            [
                ("12 و13 يناير (قاعة نفرتيتي)", "12 and 13 January (Nefertiti Hall)"), ("12 يناير فقط", "12 January only"),
                ("13 يناير فقط", "13 January only"),
                ("طلب دعوة ليوم 11 يناير (الجامعة العربية)", "Request an invitation for 11 January (Arab League)"),
            ]),
            ("forum_exhibit_sectors",
            [
                ("تكنولوجيا مالية وبنوك", "Fintech and banking"), ("اتصالات وتكنولوجيا", "Telecom and technology"),
                ("طاقة واقتصاد أخضر", "Energy and green economy"), ("صحة", "Health"), ("تعليم وحاضنات أعمال", "Education and incubators"),
                ("عقارات ومقاولات", "Real estate and construction"), // †
                ("استشارات وخدمات", "Consulting and services"),     // †
                ("أخرى", "Other"),
            ]),
            ("forum_booth_types",
            [
                ("جناح عارض (شركة / مؤسسة)", "Exhibitor booth (company / organisation)"), ("جناح شركة ناشئة", "Startup booth"),
                ("أحتاج استشارة لاختيار الجناح", "I need advice choosing a booth"),
            ]),
            ("forum_partner_types",
            [
                ("شريك استراتيجي", "Strategic partner"), ("شريك ذهبي", "Gold partner"), ("شريك فضي", "Silver partner"),
                ("شريك إعلامي", "Media partner"), ("شراكة عينية (ضيافة / خدمات)", "In-kind partner (hospitality / services)"),
                ("لم نحدد بعد", "Not decided yet"),
            ]),
            ("forum_startup_sectors",
            [
                ("تكنولوجيا مالية", "Fintech"), ("ذكاء اصطناعي", "Artificial intelligence"), ("صحة", "Health"), ("تعليم", "Education"),
                ("اقتصاد أخضر وطاقة", "Green economy and energy"), ("تجارة إلكترونية", "E-commerce"),
                ("زراعة وغذاء", "Agriculture and food"), // †
                ("أخرى", "Other"),
            ]),
            ("forum_startup_stages",
            [
                ("فكرة / نموذج أولي", "Idea / prototype"), ("منتج في السوق", "Product on the market"), ("إيرادات منتظمة", "Regular revenue"),
                ("جولة تمويل سابقة", "Previous funding round"),
            ]),
        ];

        // ── PageSections of /forum: after the tiers (180) and patronage (185), before the venues (200) ──

        public const string Section = "register";
        public const int SectionOrder = 190;

        // ── The landing's buttons: F13a's seed → the on-page form (only where the cell still holds the seed) ──

        public static readonly (string Key, string Seed, string Target)[] ButtonSwaps =
        [
            ("forum_hero_cta1_link", "forum.registration", "#register-attend"),
            ("forum_hero_cta2_link", "forum.partners", "#register-exhibit"),
            ("forum_hero_cta3_link", "forum.partners", "#register-partner"),
            ("forum_startups_cta_link", "network.join", "#register-startup"),
            ("forum_tiers_cta_link", "forum.partners", "#register-partner"),
        ];

        /// <summary>The two exhibition cards (forum_exhibit_cards), found by their F13a chip text (TagAr).</summary>
        public static readonly (string TagAr, string Seed, string Target)[] CardSwaps =
        [
            ("للشركات والمؤسسات", "forum.partners", "#register-exhibit"),
            ("للشركات الناشئة", "network.join", "#register-startup"),
        ];

        // ── SQL builders (same conventions as AddForumLanding) ──

        /// <summary>N'…' with quotes doubled; NULL for null.</summary>
        private static string L(string value) => value is null ? "NULL" : "N'" + value.Replace("'", "''") + "'";

        private static string T(string value, string type) => value is null ? $"CAST(NULL AS {type})" : $"CAST({L(value)} AS {type})";

        /// <summary>A text equal to <paramref name="value"/> (binary), NULL-safe.</summary>
        private static string Eq(string column, string value) =>
            value is null ? $"{column} IS NULL" : $"{column} {Bin} = {L(value)}";

        private const string LogColumns = "([Step], [TableName], [ColumnName], [RowId], [OldValue], [NewValue])";

        private static string CardWhere(string tagAr) => $"[Group] = 'forum_exhibit_cards' AND {Eq("TagAr", tagAr)}";

        /// <summary>The statements of Up's data part, in order (the tests run them a second time: a re-run is a no-op).</summary>
        public static IReadOnlyList<string> UpSql()
        {
            var sql = new List<string>
            {
                // 1. The log.
                $"IF OBJECT_ID(N'[{LogTable}]') IS NULL CREATE TABLE [{LogTable}] (" +
                "[Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY, [Step] varchar(20) NOT NULL, [TableName] varchar(64) NOT NULL, " +
                "[ColumnName] varchar(64) NOT NULL, [RowId] int NOT NULL, [OldValue] nvarchar(max) NULL, [NewValue] nvarchar(max) NULL);",
            };

            // 2. Content keys, each only when missing.
            var keys = string.Join(",\n", NewKeys.Select(r => $"({L(r[0])}, {L(r[1])}, {T(r[2], "nvarchar(max)")})"));
            sql.Add("INSERT INTO SiteContents (SectionKey, ContentAr, ContentEn, UpdatedAt)\n" +
                    $"SELECT v.K, v.Ar, v.En, SYSUTCDATETIME() FROM (VALUES\n{keys}\n) v(K, Ar, En) " +
                    "WHERE NOT EXISTS (SELECT 1 FROM SiteContents s WHERE s.SectionKey = v.K);");

            // 3. The option lists: a group only while the table holds no row of it (the admin's own list wins).
            foreach (var (group, rows) in OptionGroups)
            {
                var values = string.Join(",\n", rows.Select((r, i) => $"({L(r.Ar)}, {L(r.En)}, {i + 1})"));
                sql.Add($"IF NOT EXISTS (SELECT 1 FROM ContentItems WHERE [Group] = '{group}')\n" +
                        "INSERT INTO ContentItems ([Group], TextAr, TextEn, SortOrder, IsActive, CreatedAt)\n" +
                        $"SELECT '{group}', v.TA, v.TE, v.S, 1, SYSUTCDATETIME() FROM (VALUES\n{values}\n) v(TA, TE, S);");
            }

            // 4. The register section, where missing (logged: Down deletes only the row Up created).
            sql.Add($"IF NOT EXISTS (SELECT 1 FROM PageSections WHERE PageKey = 'forum' AND SectionKey = '{Section}')\nBEGIN\n" +
                    $"INSERT INTO PageSections (PageKey, SectionKey, IsVisible, SortOrder, UpdatedAt) VALUES ('forum', '{Section}', 1, {SectionOrder}, SYSUTCDATETIME());\n" +
                    $"INSERT INTO [{LogTable}] {LogColumns} VALUES ('inserted', 'PageSections', '', SCOPE_IDENTITY(), NULL, NULL);\nEND");

            // 5. The buttons: only a cell that still holds F13a's seed (binary) changes; old → new logged first.
            foreach (var (key, seed, target) in ButtonSwaps)
            {
                var where = $"SectionKey = {L(key)} AND {Eq("ContentAr", seed)}";
                sql.Add($"INSERT INTO [{LogTable}] {LogColumns} SELECT 'swap', 'SiteContents', 'ContentAr', Id, ContentAr, {L(target)} " +
                        $"FROM SiteContents WHERE {where};");
                // UpdatedAt is left as it is (both ways), so Down restores the row exactly.
                sql.Add($"UPDATE SiteContents SET ContentAr = {L(target)} WHERE {where};");
            }
            foreach (var (tag, seed, target) in CardSwaps)
            {
                var where = $"{CardWhere(tag)} AND {Eq("LinkUrl", seed)}";
                sql.Add($"INSERT INTO [{LogTable}] {LogColumns} SELECT 'swap', 'ContentItems', 'LinkUrl', Id, LinkUrl, {L(target)} " +
                        $"FROM ContentItems WHERE {where};");
                sql.Add($"UPDATE ContentItems SET LinkUrl = {L(target)} WHERE {where};");
            }
            return sql;
        }

        /// <summary>The statements of Down's data part (run before the four tables are dropped).</summary>
        public static IReadOnlyList<string> DownSql()
        {
            var any = string.Join(" OR ", FormTables.Select(t => $"EXISTS (SELECT 1 FROM [{t}])"));
            var sql = new List<string>
            {
                // 0. Personal data is never dropped silently (A9): the whole rollback stops here (EF's transaction).
                $"IF {any} THROW 50000, N'{RefuseDownMessage}', 1;",
            };

            // 1. The buttons back, only where the cell still holds what Up wrote (an admin's later choice stays).
            sql.Add($"UPDATE s SET s.ContentAr = l.[OldValue] FROM SiteContents s JOIN [{LogTable}] l " +
                    "ON l.[Step] = 'swap' AND l.[TableName] = 'SiteContents' AND l.[RowId] = s.Id " +
                    $"WHERE s.ContentAr {Bin} = l.[NewValue] {Bin};");
            sql.Add($"UPDATE i SET i.LinkUrl = l.[OldValue] FROM ContentItems i JOIN [{LogTable}] l " +
                    "ON l.[Step] = 'swap' AND l.[TableName] = 'ContentItems' AND l.[RowId] = i.Id " +
                    $"WHERE i.LinkUrl {Bin} = l.[NewValue] {Bin};");

            // 2. The section row Up created (structure only).
            sql.Add($"DELETE s FROM PageSections s JOIN [{LogTable}] l ON l.[Step] = 'inserted' AND l.[TableName] = 'PageSections' AND l.[RowId] = s.Id;");

            // 3. Option rows and keys, while still equal to what Up wrote.
            foreach (var (group, rows) in OptionGroups)
                foreach (var (ar, en) in rows)
                    sql.Add($"DELETE FROM ContentItems WHERE [Group] = '{group}' AND {Eq("TextAr", ar)} AND {Eq("TextEn", en)} " +
                            "AND DescriptionAr IS NULL AND DescriptionEn IS NULL AND IconKey IS NULL;");
            foreach (var r in NewKeys)
                sql.Add($"DELETE FROM SiteContents WHERE SectionKey = {L(r[0])} AND {Eq("ContentAr", r[1])} AND {Eq("ContentEn", r[2])};");

            // 4. The log.
            sql.Add($"DROP TABLE [{LogTable}];");
            return sql;
        }

        private static void UpData(MigrationBuilder mb)
        {
            foreach (var s in UpSql()) mb.Sql(s);
        }

        private static void DownData(MigrationBuilder mb)
        {
            foreach (var s in DownSql()) mb.Sql(s);
        }
    }
}
