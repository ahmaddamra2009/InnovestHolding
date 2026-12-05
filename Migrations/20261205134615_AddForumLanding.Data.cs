using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// The data steps of AddForumLanding (F13a). Every literal is FROZEN here: the Arabic from the INNOVEST 2027 landing
    /// (`.claude/work/f13-forum-landing/source`), the English from Layla's UX-SPEC §7 with Khaled's corrections (the `{…}`
    /// highlight, Western digits) and the forum's names as decided by Anas on 2026-12-05: «منتدى الابتكار والاستثمار العربي»
    /// (no hamza) / "Arab Innovation &amp; Investment Forum" (the English name, also Anas 2026-12-05, replacing "Innovest Arab Forum").
    ///
    /// Up, in order: (1) the forum's Arabic name loses its hamza, and the old English name "Innovest Arab Forum" becomes the
    /// new one, everywhere N8 renamed (plus ForumEditions, created later), each changed cell logged (steps 'rename' and
    /// 'rename_en'); (2) the landing's content keys, lists, forum FAQ and sponsorship tiers, each INSERTed only
    /// where missing; (3) the landing's sections, the legacy sections hidden or moved (logged); (4) the forum page's intro
    /// and meta overwritten (logged). Lead tables are never touched.
    /// Down reverses it: rows Up inserted are deleted only while they still equal what Up wrote, logged values are restored
    /// only where the cell still holds what Up wrote (an admin's later edit stays), then the log table goes.
    /// </summary>
    public partial class AddForumLanding
    {
        private const string Bin = "COLLATE Latin1_General_100_BIN2";

        /// <summary>The migration-owned log (not an EF entity): what Up changed in existing rows, for Down.</summary>
        public const string LogTable = "__AddForumLandingLog";

        // ── The names (frozen copies; Infrastructure/Content/ForumNames holds the live ones) ──

        /// <summary>The hamza spelling fixed on 2026-10-23 (RenameHoldingAndForum.ForumNameAr, frozen).</summary>
        public const string OldForumNameAr = "منتدى الإبتكار والإستثمار العربي";

        public const string ForumNameAr = "منتدى الابتكار والاستثمار العربي";
        public const string ForumNameEn = "Arab Innovation & Investment Forum";

        /// <summary>The English name until 2026-12-05 (frozen; never rewritten by N8).</summary>
        public const string OldForumNameEn = "Innovest Arab Forum";

        /// <summary>
        /// The English rename, applied in this order (longest phrase first, so the short one never consumes part of a long
        /// one). The two long forms carried the "for (Innovation &amp;) Investment" that is now inside the name itself.
        /// </summary>
        public static readonly (string Find, string Replace)[] EnglishPairs =
        [
            // Two seeded meta descriptions that the longer name would push past 160 characters (SiteRefinementTests),
            // shortened in the same step: the ecosystem page (RefineSiteStructure) and forum.editions (AddForumContent).
            (OldForumNameEn + ", the Arab Angel Investors Network and the TV Program, with services for startups",
                ForumNameEn + ", the Arab Angel Investors Network and the TV Program, serving startups"),
            ("Explore past editions of the " + OldForumNameEn + " since 2023: entrepreneurship and investment conferences",
                "Explore past editions of the " + ForumNameEn + " since 2023: entrepreneurship conferences"),
            (OldForumNameEn + " for Innovation & Investment", ForumNameEn),
            (OldForumNameEn + " for Investment", ForumNameEn),
            (OldForumNameEn, ForumNameEn),
        ];

        /// <summary>
        /// History, never renamed (CTO, F13a R5-9): forum_about_text (AddForumContent) says the editions were launched under
        /// the name "(Innovest Arab Forum – …)". Step 1 has already given its Arabic half the spelling without hamza; the
        /// English half stays the name the forum carried then. Both the Arabic and the English text hold this phrase.
        /// </summary>
        public const string HistoricalNameEn = "(" + OldForumNameEn + " \u2013 " + ForumNameAr + ")";

        /// <summary>Holds <see cref="HistoricalNameEn"/>'s place during the English REPLACE chain (no "Innovest Arab Forum" in it).</summary>
        private const string HistoricalSentinel = "(\u27E6F13a-historical-name\u27E7)";

        /// <summary>The columns renamed: N8's list (frozen there) + ForumEditions (created after N8 by AddForumContent).</summary>
        public static readonly (string Table, string[] Columns)[] RenameTargets =
        [
            .. RenameHoldingAndForum.Targets,
            ("ForumEditions", ["EditionLabelAr", "EditionLabelEn", "TitleAr", "TitleEn", "PlaceAr", "PlaceEn", "TextAr", "TextEn"]),
        ];

        // ── SiteContents: key, Arabic, English (NULL = neutral) ──

        public const string OverviewTextAr =
            ForumNameAr + " منصة إقليمية تُعقد بالتعاون مع قطاع الشؤون الاقتصادية بجامعة الدول العربية، وتجمع رواد الأعمال والمستثمرين " +
            "والقيادات التنفيذية والجهات الحكومية والخبراء، لدعم الابتكار والاستثمار المستدام والتحول إلى اقتصاد عربي قائم على المعرفة.\n\n" +
            "شهدت النسخة الرابعة في يناير 2026 حضوراً وزارياً رفيعاً، بمشاركة وزارات التخطيط والتنمية الاقتصادية، والشباب والرياضة، " +
            "والبيئة، والبنك المركزي المصري.";

        public const string OverviewTextEn =
            "The " + ForumNameEn + " is a regional platform held in cooperation with the Economic Affairs Sector of the League of Arab " +
            "States. It brings together entrepreneurs, investors, executives, government bodies and experts to support innovation, " +
            "sustainable investment and the shift to a knowledge-based Arab economy.\n\n" +
            "The 4th edition, in January 2026, saw senior ministerial attendance, with the ministries of planning and economic " +
            "development, youth and sports, and environment, and the Central Bank of Egypt taking part.";

        public static readonly string[][] NewKeys =
        [
            // Hero + countdown
            ["forum_hero_kicker", "النسخة الخامسة · INNOVEST 2027", "5th Edition · INNOVEST 2027"],
            ["forum_hero_tagline", "من القرار إلى الصفقة", "From decision to deal"],
            ["forum_hero_chip1_date", "11 يناير 2027", "11 January 2027"],
            ["forum_hero_chip1_place", "مقر جامعة الدول العربية", "League of Arab States headquarters"],
            ["forum_hero_chip2_date", "12 – 13 يناير 2027", "12–13 January 2027"],
            ["forum_hero_chip2_place", "مركز القاهرة الدولي للمؤتمرات · قاعة نفرتيتي", "Cairo International Convention Centre · Nefertiti Hall"],
            ["forum_hero_cta1_label", "سجّل حضورك", "Register to attend"],
            ["forum_hero_cta1_link", "forum.registration", null],
            ["forum_hero_cta2_label", "احجز جناحك", "Book your booth"],
            ["forum_hero_cta2_link", "forum.partners", null],
            ["forum_hero_cta3_label", "كن شريكاً", "Become a partner"],
            ["forum_hero_cta3_link", "forum.partners", null],
            ["forum_countdown_start_utc", "2027-01-11T07:00:00Z", null],
            ["forum_countdown_end_utc", "2027-01-13T16:00:00Z", null],
            ["forum_countdown_label", "العدّ التنازلي لافتتاح المنتدى", "Countdown to the opening"],
            ["forum_countdown_note", "الافتتاح الإثنين 11 يناير 2027 · مقر جامعة الدول العربية، القاهرة",
                "Opening on Monday, 11 January 2027 · League of Arab States headquarters, Cairo"],
            ["forum_countdown_live", "المنتدى منعقد الآن", "The forum is on now"],
            ["forum_countdown_after", "شكراً لكل من شارك في النسخة الخامسة", "Thank you to everyone who took part in the 5th edition"],
            // Sub-nav + section texts
            ["forum_nav_label_about", "عن المنتدى", "About"],
            ["forum_nav_label_program", "البرنامج", "Programme"],
            ["forum_nav_label_exhibit", "المعرض", "Exhibition"],
            ["forum_nav_label_startups", "الشركات الناشئة", "Startups"],
            ["forum_nav_label_partners", "الشراكات", "Partners"],
            ["forum_nav_label_faq", "الأسئلة الشائعة", "FAQ"],
            ["forum_nav_cta_label", "سجّل الآن", "Register now"],
            ["forum_overview_text", OverviewTextAr, OverviewTextEn],
            ["forum_startups_cta_label", "قدّم الآن", "Apply now"],
            ["forum_startups_cta_link", "network.join", null],
            ["forum_tiers_kicker", "الرعاية والشراكات", "Sponsorship and partnerships"],
            ["forum_tiers_title", "كن شريكاً في {المنصة العربية الرسمية} للابتكار والاستثمار",
                "Partner with the {official Arab platform} for innovation and investment"],
            ["forum_tiers_text", "نقدّم لشركائنا الوصول إلى الوزراء وصناع القرار والمستثمرين العرب في مكان واحد، مع باقات قطاعية تناسب أهداف كل شريك.",
                "We give our partners access to ministers, decision-makers and Arab investors in one place, with sector packages tailored to each partner's goals."],
            ["forum_tiers_cta_label", "اطلب ملف الرعاية", "Request the sponsorship pack"],
            ["forum_tiers_cta_link", "forum.partners", null],
            ["forum_tiers_note", "نرحّب أيضاً بالشراكات الإعلامية وشراكات الضيافة والخدمات.",
                "We also welcome media, hospitality and in-kind service partnerships."],
            ["forum_venues_map_label", "الموقع على الخريطة", "View on map"],
            ["forum_faq_kicker", "الأسئلة الشائعة", "FAQ"],
            ["forum_faq_title", "كل ما تحتاج {معرفته}", "Everything you need to {know}"],
            ["forum_final_title", "11 – 13 يناير 2027 · القاهرة", "11–13 January 2027 · Cairo"],
            ["forum_final_text", "المقاعد والأجنحة محدودة. سجّل الآن.", "Seats and booths are limited. Register now."],
            // Contact extras (Dana Q7 unconfirmed: empty = not shown)
            ["forum_contact_email", "", null],
            ["forum_contact_phone_2", "", null],
            ["forum_contact_phone_3", "", null],
            // Headings of the landing lists (section_{group}_title / _intro / _kicker)
            ["section_forum_stats_title", "المنتدى بالأرقام", "The forum in numbers"],
            ["section_forum_stats_intro", "", null],
            ["section_forum_overview_pillars_kicker", "عن المنتدى", "About the forum"],
            ["section_forum_overview_pillars_title", "منصة عربية {رسمية} تجمع القرار ورأس المال والابتكار",
                "An {official} Arab platform bringing together policy, capital and innovation"],
            ["section_forum_overview_pillars_intro", "", null],
            ["section_forum_angel_figures_kicker", "الحدث الأبرز في النسخة الخامسة", "The headline moment of the 5th edition"],
            ["section_forum_angel_figures_title", "إطلاق {شبكة الملائكة العرب} للاستثمار", "Launching the {Arab Angel Investors Network}"],
            ["section_forum_angel_figures_intro",
                "شبكة إقليمية تجمع المستثمرين الملائكة العرب لتمويل الشركات الناشئة الواعدة، تنطلق رسمياً من منصة المنتدى يوم 11 يناير 2027 في مقر جامعة الدول العربية.",
                "A regional network of Arab angel investors funding promising startups, officially launched from the forum stage on 11 January 2027 at the League of Arab States headquarters."],
            ["section_forum_program_days_kicker", "البرنامج", "Programme"],
            ["section_forum_program_days_title", "ثلاثة أيام في {مكانين}", "Three days in {two venues}"],
            ["section_forum_program_days_intro", "اليوم الأول للقرار والإعلانات الكبرى، واليومان التاليان للمعرض واللقاءات والصفقات.",
                "Day one is for policy and major announcements; the next two days are for the exhibition, meetings and deals."],
            ["section_forum_tracks_title", "محاور المنتدى", "Forum tracks"],
            ["section_forum_tracks_intro", "", null],
            ["section_forum_key_dates_kicker", "مواعيد مهمة", "Key dates"],
            ["section_forum_key_dates_title", "لا تفوّت {المواعيد}", "Don't miss the {deadlines}"],
            ["section_forum_key_dates_intro", "", null],
            ["section_forum_exhibit_cards_kicker", "معرض INNOVEST", "INNOVEST exhibition"],
            ["section_forum_exhibit_cards_title", "اعرض حلولك أمام {المستثمرين وصناع القرار}", "Showcase your solutions to {investors and decision-makers}"],
            ["section_forum_exhibit_cards_intro",
                "يومان في قاعة نفرتيتي بمركز القاهرة الدولي للمؤتمرات، مع منصة لحجز اللقاءات مسبقاً ودليل للعارضين يصل إلى كل الحضور.",
                "Two days in Nefertiti Hall at the Cairo International Convention Centre, with a platform for booking meetings in advance and an exhibitor directory that reaches every attendee."],
            ["section_forum_startup_steps_kicker", "مسابقة الشركات الناشئة", "Startup competition"],
            ["section_forum_startup_steps_title", "اعرض مشروعك أمام {شبكة الملائكة العرب}", "Pitch your project to the {Arab Angel Investors Network}"],
            ["section_forum_startup_steps_intro",
                "باب التقديم مفتوح من 4 حتى 17 ديسمبر 2026. تتأهل 50 شركة للعرض في المعرض، ويُقام النهائي يوم 13 يناير أمام المستثمرين.",
                "Applications are open from 4 to 17 December 2026. Fifty companies qualify to exhibit, and the final takes place on 13 January in front of investors."],
            ["section_forum_venues_kicker", "المكان", "Venues"],
            ["section_forum_venues_title", "موقعان في {القاهرة}", "Two venues in {Cairo}"],
            ["section_forum_venues_intro", "", null],
        ];

        // ── ContentItems (new columns: every statement naming them runs through EXEC) ──

        public sealed record Item(string TextAr, string TextEn, string DescriptionAr = null, string DescriptionEn = null,
            string KickerAr = null, string KickerEn = null, string TagAr = null, string TagEn = null, string LinkUrl = null,
            string LinkLabelAr = null, string LinkLabelEn = null, string HideAfterUtc = null,
            string LocalityAr = null, string LocalityEn = null, string CountryCode = null);

        private const string Day1Ar = "الافتتاح الرسمي بحضور الوزراء والسفراء\nجلسات السياسات والاستثمار\nإطلاق شبكة الملائكة العرب\nتوقيع مذكرات التفاهم";
        private const string Day1En = "Official opening in the presence of ministers and ambassadors\nPolicy and investment sessions\nLaunch of the Arab Angel Investors Network\nSigning of memoranda of understanding";
        private const string Day2Ar = "افتتاح معرض INNOVEST\nجلسات الذكاء الاصطناعي والاقتصاد الرقمي\nجلسات التكنولوجيا المالية والاقتصاد الأخضر\nلقاءات المستثمرين المحجوزة مسبقاً";
        private const string Day2En = "INNOVEST exhibition opens\nAI and digital economy sessions\nFintech and green economy sessions\nPre-booked investor meetings";
        private const string Day3Ar = "نهائي مسابقة الشركات الناشئة أمام شبكة الملائكة\nورش عمل تطبيقية\nتكريم النماذج الرائدة في الابتكار\nالختام";
        private const string Day3En = "Startup competition final before the Angel Network\nHands-on workshops\nRecognition of leading innovation models\nClosing";
        private const string HallAr = "قاعة نفرتيتي · مركز القاهرة الدولي للمؤتمرات";
        private const string HallEn = "Nefertiti Hall · Cairo International Convention Centre";
        private const string ByInvitationAr = "الحضور بالدعوة";
        private const string ByInvitationEn = "By invitation";
        private const string OpenAr = "مفتوح بالتسجيل المسبق";
        private const string OpenEn = "Open with advance registration";

        /// <summary>Each group is inserted only while the table holds no row of it.</summary>
        public static readonly (string Group, Item[] Rows)[] ItemGroups =
        [
            ("forum_stats",
            [
                new("5", "5", "نسخ للمنتدى", "forum editions"),
                new("2,000+", "2,000+", "متدرب في برامجنا", "trainees in our programmes"),
                new("459", "459", "مستفيداً من المسابقات", "competition beneficiaries"),
                new("300+", "300+", "استشارة ودراسة جدوى", "consultations and feasibility studies"),
                new("58+", "58+", "شركة تلقت دعماً", "companies supported"),
                new("$100M", "$100M", "مستهدف شبكة الملائكة العرب", "Arab Angel Investors Network target"),
            ]),
            ("forum_overview_pillars",
            [
                new("صناع القرار", "Decision-makers", "وزراء وسفراء وقيادات اقتصادية عربية في جلسة افتتاح رسمية بمقر الجامعة العربية.",
                    "Ministers, ambassadors and Arab economic leaders at an official opening session at the League of Arab States headquarters."),
                new("المستثمرون", "Investors", "مستثمرون من مصر والخليج والمنطقة، ولقاءات محجوزة مسبقاً مع الشركات الناشئة.",
                    "Investors from Egypt, the Gulf and the wider region, with pre-booked meetings with startups."),
                new("الشركات الناشئة", "Startups", "مسابقة تنتهي بالعرض أمام شبكة الملائكة العرب، ومعرض مفتوح لعرض الحلول.",
                    "A competition ending with a pitch to the Arab Angel Investors Network, and an open exhibition to showcase solutions."),
                new("الصفقات", "Deals", "توقيع مذكرات تفاهم وإعلان شراكات على منصة المنتدى.",
                    "Memoranda of understanding signed and partnerships announced on the forum stage."),
            ]),
            ("forum_angel_figures",
            [
                new("$100M", "$100M", "مستهدف الاستثمار", "investment target"),
                new("20", "20", "شركة ناشئة عربية", "Arab startups"),
                new("40–50", "40–50", "مستثمراً ملاكاً", "angel investors"),
            ]),
            ("forum_program_days",
            [
                new("مقر جامعة الدول العربية", "League of Arab States headquarters", Day1Ar, Day1En,
                    "الإثنين 11 يناير 2027", "Monday, 11 January 2027", ByInvitationAr, ByInvitationEn),
                new(HallAr, HallEn, Day2Ar, Day2En, "الثلاثاء 12 يناير 2027", "Tuesday, 12 January 2027", OpenAr, OpenEn),
                new(HallAr, HallEn, Day3Ar, Day3En, "الأربعاء 13 يناير 2027", "Wednesday, 13 January 2027", OpenAr, OpenEn),
            ]),
            ("forum_tracks",
            [
                new("الذكاء الاصطناعي والاقتصاد الرقمي", "AI and the digital economy"),
                new("التكنولوجيا المالية وتمويل المشروعات", "Fintech and project financing"),
                new("الاقتصاد الأخضر والطاقة المتجددة", "Green economy and renewable energy"),
                new("الصحة والسياحة العلاجية", "Health and medical tourism"),
                new("احتضان المشروعات الريادية", "Entrepreneurship incubation"),
            ]),
            // HideAfterUtc = the end of the date's last day in Cairo (UTC+2 in December), so the offer disappears by itself.
            ("forum_key_dates",
            [
                new("4 – 17 ديسمبر", "4–17 December", "التقديم في مسابقة الشركات الناشئة", "Startup competition applications",
                    HideAfterUtc: "2026-12-17T22:00:00"),
                new("حتى 14 ديسمبر", "Until 14 December", "خصم الحجز المبكر 20% لأجنحة المعرض", "20% early-booking discount on exhibition booths",
                    HideAfterUtc: "2026-12-14T22:00:00"),
                new("31 ديسمبر", "31 December", "آخر موعد لحجز أجنحة المعرض", "Last day to book exhibition booths",
                    HideAfterUtc: "2026-12-31T22:00:00"),
                new("11 – 13 يناير", "11–13 January", "المنتدى والمعرض", "Forum and exhibition"),
            ]),
            ("forum_exhibit_cards",
            [
                new("جناح عارض", "Exhibitor booth",
                    "جناح يومي 12 و13 يناير في قاعة نفرتيتي\nدخول منصة حجز اللقاءات مع المستثمرين\nظهور في دليل العارضين\nخصم 20% عند الحجز حتى 14 ديسمبر",
                    "A booth on 12 and 13 January in Nefertiti Hall\nAccess to the investor meeting-booking platform\nA listing in the exhibitor directory\n20% discount when booking by 14 December",
                    TagAr: "للشركات والمؤسسات", TagEn: "For companies and organisations", LinkUrl: "forum.partners",
                    LinkLabelAr: "احجز جناحك", LinkLabelEn: "Book your booth"),
                new("جناح شركة ناشئة", "Startup booth",
                    "طاولة عرض في منطقة الشركات الناشئة\nفرصة العرض أمام شبكة الملائكة العرب\nأولوية للمتأهلين من المسابقة\nعدد محدود: 30 جناحاً",
                    "A display table in the startup zone\nA chance to pitch to the Arab Angel Investors Network\nPriority for competition finalists\nLimited availability: 30 booths",
                    TagAr: "للشركات الناشئة", TagEn: "For startups", LinkUrl: "network.join",
                    LinkLabelAr: "قدّم شركتك", LinkLabelEn: "Apply with your startup"),
            ]),
            ("forum_startup_steps",
            [
                new("التقديم", "Apply", "من 4 إلى 17 ديسمبر عبر نموذج التسجيل.", "4 to 17 December through the registration form."),
                new("التقييم والتأهل", "Evaluation and selection", "اختيار 50 شركة متأهلة بحلول 24 ديسمبر.", "50 qualifying companies chosen by 24 December."),
                new("المعرض واللقاءات", "Exhibition and meetings", "جناح ولقاءات مع المستثمرين يومي 12 و13 يناير.", "A booth and investor meetings on 12 and 13 January."),
                new("النهائي", "The final", "العرض أمام شبكة الملائكة العرب يوم 13 يناير.", "A pitch to the Arab Angel Investors Network on 13 January."),
            ]),
            // Description: the address (first line, also the Event JSON-LD streetAddress) then the access note.
            ("forum_venues",
            [
                new("مقر جامعة الدول العربية", "League of Arab States headquarters",
                    "ميدان التحرير، القاهرة\n" + ByInvitationAr, "Tahrir Square, Cairo\n" + ByInvitationEn,
                    "الإثنين 11 يناير 2027", "Monday, 11 January 2027",
                    LinkUrl: "https://www.google.com/maps/search/?api=1&query=Arab+League+Headquarters+Cairo",
                    LocalityAr: "القاهرة", LocalityEn: "Cairo", CountryCode: "EG"),
                new(HallAr, HallEn, "مدينة نصر، القاهرة\n" + OpenAr, "Nasr City, Cairo\n" + OpenEn,
                    "الثلاثاء والأربعاء 12 – 13 يناير 2027", "Tuesday and Wednesday, 12–13 January 2027",
                    LinkUrl: "https://www.google.com/maps/search/?api=1&query=Cairo+International+Convention+Centre+Nasr+City",
                    LocalityAr: "القاهرة", LocalityEn: "Cairo", CountryCode: "EG"),
            ]),
        ];

        // ── Faqs (scope forum) ──

        public static readonly (string QuestionAr, string QuestionEn, string AnswerAr, string AnswerEn)[] ForumFaqs =
        [
            ("كيف أحضر يوم الافتتاح في جامعة الدول العربية؟", "How do I attend the opening day at the League of Arab States?",
                "حضور يوم 11 يناير بالدعوة. اختر «طلب دعوة ليوم 11 يناير» في نموذج الحضور، وسيتواصل معك الفريق.",
                "Attendance on 11 January is by invitation. Choose \"Request an invitation for 11 January\" in the attendance form and the team will contact you."),
            ("هل الحضور في قاعة نفرتيتي يتطلب تسجيلاً؟", "Do I need to register to attend in Nefertiti Hall?",
                "نعم، الحضور يومي 12 و13 يناير بالتسجيل المسبق عبر نموذج الحضور في هذه الصفحة.",
                "Yes. Attendance on 12 and 13 January is by advance registration through the attendance form on this page."),
            ("كيف أحجز جناحاً في المعرض؟", "How do I book an exhibition booth?",
                "املأ نموذج المعرض وسنرسل لك مخطط القاعة وعرض الأسعار. الحجز حتى 14 ديسمبر يحصل على خصم 20%، وآخر موعد للحجز 31 ديسمبر.",
                "Fill in the exhibition form and we'll send you the hall plan and price offer. Bookings made by 14 December get a 20% discount; the final deadline is 31 December."),
            ("من يمكنه التقديم في مسابقة الشركات الناشئة؟", "Who can apply to the startup competition?",
                "الشركات الناشئة العربية في أي مرحلة، من الفكرة حتى ما بعد جولة التمويل. التقديم من 4 إلى 17 ديسمبر 2026.",
                "Arab startups at any stage, from idea to post-funding round. Applications run from 4 to 17 December 2026."),
            ("ما هي شبكة الملائكة العرب؟", "What is the Arab Angel Investors Network?",
                "شبكة إقليمية للمستثمرين الملائكة تستهدف استثمار 100 مليون دولار في 20 شركة ناشئة عربية، بمشاركة 40 إلى 50 مستثمراً، وتنطلق رسمياً في المنتدى.",
                "A regional network of angel investors aiming to invest $100 million in 20 Arab startups, with 40 to 50 investors taking part. It is officially launched at the forum."),
            ("كيف أصبح شريكاً أو راعياً؟", "How do I become a partner or sponsor?",
                "اطلب ملف الرعاية من نموذج الشراكات، أو تواصل معنا مباشرة على البريد أو الهاتف أسفل الصفحة.",
                "Request the sponsorship pack through the partnership form, or contact us directly by email or phone at the bottom of the page."),
        ];

        // ── SponsorshipPackages (unit forum): inserted only while the forum has no package at all ──

        public sealed record Package(string TitleAr, string TitleEn, string BadgeAr, string BadgeEn, string Tone, string BenefitsAr, string BenefitsEn);

        public static readonly Package[] Packages =
        [
            new("الشريك الاستراتيجي", "Strategic partner", "شريك واحد فقط", "One partner only", "strategic",
                "اسمه مقترن باسم المنتدى\nكلمة في الافتتاح الرسمي بالجامعة العربية\nرعاية إطلاق شبكة الملائكة العرب\nمائدة مغلقة مع الوزراء",
                "Name paired with the forum's name\nA speech at the official opening at the Arab League\nSponsorship of the Arab Angel Investors Network launch\nA closed-door roundtable with ministers"),
            new("الشريك الذهبي", "Gold partner", "3 شركاء", "3 partners", "gold",
                "رعاية مسار قطاعي كامل\nمتحدث في جلسة رئيسية\nجناح مميز في المعرض\nحضور يوم الجامعة العربية",
                "Sponsorship of a full sector track\nA speaker in a keynote session\nA premium exhibition booth\nAttendance on the Arab League day"),
            new("الشريك الفضي", "Silver partner", "6 شركاء", "6 partners", "silver",
                "جناح في المعرض\nالشعار في كل المواد الإعلامية\nلقاءات محجوزة مع الشركات الناشئة",
                "An exhibition booth\nLogo on all media materials\nPre-booked meetings with startups"),
        ];

        // ── PageSections of /forum ──

        /// <summary>The landing's sections (F13a), inserted where missing; ordered after every legacy row (5…40).</summary>
        public static readonly (string Section, int Order)[] SectionRows =
        [
            ("hero", 100), ("stats", 110), ("overview", 120), ("angel", 130), ("program", 140), ("dates", 150), ("exhibit", 160),
            ("startups", 170), ("tiers", 180), ("venues", 200), ("faq", 210), ("final_cta", 230), ("sticky_cta", 240),
        ];

        /// <summary>The legacy sections Up hides; their content rows are untouched. (Original SortOrder for a missing row.)</summary>
        public static readonly (string Section, int Order)[] HiddenLegacy =
        [
            ("about", 5), ("units", 10), ("figures", 12), ("audiences", 14), ("pillars", 15), ("goals", 16), ("sectors", 18),
            ("components", 20), ("events", 30), ("cta_band", 40),
        ];

        /// <summary>The legacy sections that stay visible (Anas A2), moved between the landing's sections.</summary>
        public static readonly (string Section, int Order)[] MovedLegacy = [("patronage", 185), ("editions", 215), ("contact", 220)];

        // ── Pages row of /forum: the landing's lead paragraph (hero description) and meta (Noor, official names) ──

        public static readonly (string Column, string Value)[] PageTexts =
        [
            ("IntroAr", "المنصة العربية الرسمية التي يلتقي فيها صانع القرار بالمستثمر بالشركة الناشئة، وتشهد هذه النسخة إطلاق شبكة الملائكة العرب للاستثمار."),
            ("IntroEn", "The official Arab platform where decision-makers, investors and startups meet. This edition launches the Arab Angel Investors Network."),
            ("MetaTitleAr", ForumNameAr + " 2027 – النسخة الخامسة"),
            ("MetaTitleEn", ForumNameEn + " 2027 – 5th Edition"),
            ("MetaDescriptionAr", "النسخة الخامسة: 11 يناير 2027 في مقر جامعة الدول العربية و12–13 يناير في مركز القاهرة الدولي للمؤتمرات. سجّل حضورك أو احجز جناحك أو كن شريكاً."),
            ("MetaDescriptionEn", "5th edition, 11–13 January 2027 in Cairo: Arab League HQ and Cairo International Convention Centre. Register to attend, book a booth or partner with us."),
        ];

        // ── SQL builders ──

        /// <summary>N'…' with quotes doubled; NULL for null. Multi-line values are built with NCHAR(10).</summary>
        private static string L(string value)
        {
            if (value is null) return "NULL";
            var lines = value.Split('\n').Select(line => "N'" + line.Replace("'", "''") + "'");
            return value.Contains('\n')
                ? "(CAST(N'' AS nvarchar(max)) + " + string.Join(" + NCHAR(10) + ", lines) + ")"
                : "N'" + value.Replace("'", "''") + "'";
        }

        /// <summary>A typed literal for a VALUES list (an all-NULL column would otherwise be int).</summary>
        private static string T(string value, string type) => value is null ? $"CAST(NULL AS {type})" : $"CAST({L(value)} AS {type})";

        /// <summary>A text equal to <paramref name="value"/> (binary), NULL-safe.</summary>
        private static string Eq(string column, string value) =>
            value is null ? $"{column} IS NULL" : $"{column} {Bin} = {L(value)}";

        /// <summary>A statement that names a column created by this migration runs through EXEC.</summary>
        private static string Exec(string sql) => "EXEC(N'" + sql.Replace("'", "''") + "');";

        private static string RenameGuard(string table, string column)
        {
            var keys = table == "SiteContents"
                ? " AND [SectionKey] NOT IN (" + string.Join(", ", RenameHoldingAndForum.NonTextKeys.Select(L)) + ")"
                : "";
            return $"[{column}] {Bin} LIKE {L("%" + OldForumNameAr + "%")}{keys}";
        }

        private static string Renamed(string column) => $"REPLACE([{column}] {Bin}, {L(OldForumNameAr)}, {L(ForumNameAr)})";

        /// <summary>
        /// A cell the English rename would change: it holds the old name outside <see cref="HistoricalNameEn"/> (a cell whose
        /// only occurrence is the historical phrase is neither logged nor updated, on the first Up or a later one).
        /// </summary>
        private static string MatchEn(string table, string column) =>
            RenameGuard(table, column).Replace(L("%" + OldForumNameAr + "%"), L("%" + OldForumNameEn + "%")) +
            $" AND {RenamedEn(column)} <> [{column}] {Bin}";

        /// <summary>
        /// The English name is 15 characters longer. A cell whose renamed text would not fit its column (only possible for
        /// an admin text packed with the old name up to a bounded column's limit) is skipped and keeps the old name, rather
        /// than failing the whole migration on production; it is logged as 'rename_en_skip' (Down ignores those rows) so the
        /// admin can find and shorten it (F13a-DEPLOY-NOTE). DATALENGTH / 2 counts what the column stores — LEN would drop
        /// trailing spaces (F13a R5-3). COL_LENGTH is -1 for nvarchar(max).
        /// </summary>
        private static string FitsEn(string table, string column) =>
            $"(COL_LENGTH(N'{table}', N'{column}') = -1 OR DATALENGTH({RenamedEn(column)}) / 2 <= COL_LENGTH(N'{table}', N'{column}') / 2)";

        /// <summary>The English pairs in array order (pair 0 innermost), with the historical phrase held aside around them.</summary>
        private static string RenamedEn(string column)
        {
            var protectedText = $"REPLACE([{column}] {Bin}, {L(HistoricalNameEn)}, {L(HistoricalSentinel)})";
            var renamed = EnglishPairs.Aggregate(protectedText, (inner, p) => $"REPLACE({inner}, {L(p.Find)}, {L(p.Replace)})");
            return $"REPLACE({renamed}, {L(HistoricalSentinel)}, {L(HistoricalNameEn)})";
        }

        private static string ItemValues(Item[] rows) => string.Join(",\n", rows.Select((r, i) =>
            $"({L(r.TextAr)}, {L(r.TextEn)}, {T(r.DescriptionAr, "nvarchar(3370)")}, {T(r.DescriptionEn, "nvarchar(3370)")}, " +
            $"{T(r.KickerAr, "nvarchar(200)")}, {T(r.KickerEn, "nvarchar(200)")}, {T(r.TagAr, "nvarchar(100)")}, {T(r.TagEn, "nvarchar(100)")}, " +
            $"{T(r.LinkUrl, "nvarchar(500)")}, {T(r.LinkLabelAr, "nvarchar(100)")}, {T(r.LinkLabelEn, "nvarchar(100)")}, " +
            $"{(r.HideAfterUtc is null ? "CAST(NULL AS datetime2)" : $"CAST('{r.HideAfterUtc}' AS datetime2)")}, " +
            $"{T(r.LocalityAr, "nvarchar(100)")}, {T(r.LocalityEn, "nvarchar(100)")}, {T(r.CountryCode, "nvarchar(2)")}, {i + 1})"));

        private static string SectionSet(string section, string column, string value) =>
            $"FROM PageSections WHERE PageKey = 'forum' AND SectionKey = '{section}' AND [{column}] <> {value}";

        /// <summary>The statements of Up's data part, in order (the tests run them a second time: a re-run is a no-op).</summary>
        public static IReadOnlyList<string> UpSql()
        {
            var sql = new List<string>
            {
                $"IF OBJECT_ID(N'[{LogTable}]') IS NULL CREATE TABLE [{LogTable}] (" +
                "[Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY, [Step] varchar(20) NOT NULL, [TableName] varchar(64) NOT NULL, " +
                "[ColumnName] varchar(64) NOT NULL, [RowId] int NOT NULL, [OldValue] nvarchar(max) NULL, [NewValue] nvarchar(max) NULL);",
            };

            // 1. The forum's Arabic name without hamza (Anas, 2026-12-05) — every cell holding the 2026-10-23 spelling, logged.
            foreach (var (table, columns) in RenameTargets)
                foreach (var column in columns)
                {
                    var where = RenameGuard(table, column);
                    sql.Add($"INSERT INTO [{LogTable}] ([Step], [TableName], [ColumnName], [RowId], [OldValue], [NewValue]) " +
                            $"SELECT 'rename', '{table}', '{column}', [Id], [{column}], {Renamed(column)} FROM [{table}] WHERE {where};");
                    sql.Add($"UPDATE [{table}] SET [{column}] = {Renamed(column)} WHERE {where};");
                }

            // 1b. The English name (Anas, 2026-12-05): "Innovest Arab Forum" → "Arab Innovation & Investment Forum", logged
            //     separately (a cell can hold both names; Down undoes 'rename_en' first, then 'rename').
            foreach (var (table, columns) in RenameTargets)
                foreach (var column in columns)
                {
                    var match = MatchEn(table, column);
                    var where = $"{match} AND {FitsEn(table, column)}";
                    // Skipped (would overflow): logged once, NewValue NULL, for the admin to shorten by hand.
                    sql.Add($"INSERT INTO [{LogTable}] ([Step], [TableName], [ColumnName], [RowId], [OldValue], [NewValue]) " +
                            $"SELECT 'rename_en_skip', '{table}', '{column}', t.[Id], t.[{column}], NULL FROM [{table}] t WHERE {match} " +
                            $"AND NOT {FitsEn(table, column)} AND NOT EXISTS (SELECT 1 FROM [{LogTable}] s WHERE s.[Step] = 'rename_en_skip' " +
                            $"AND s.[TableName] = '{table}' AND s.[ColumnName] = '{column}' AND s.[RowId] = t.[Id]);");
                    sql.Add($"INSERT INTO [{LogTable}] ([Step], [TableName], [ColumnName], [RowId], [OldValue], [NewValue]) " +
                            $"SELECT 'rename_en', '{table}', '{column}', [Id], [{column}], {RenamedEn(column)} FROM [{table}] WHERE {where};");
                    sql.Add($"UPDATE [{table}] SET [{column}] = {RenamedEn(column)} WHERE {where};");
                }

            // 2. Content keys, each only when missing.
            var keys = string.Join(",\n", NewKeys.Select(r => $"({L(r[0])}, {L(r[1])}, {T(r[2], "nvarchar(max)")})"));
            sql.Add("INSERT INTO SiteContents (SectionKey, ContentAr, ContentEn, UpdatedAt)\n" +
                    $"SELECT v.K, v.Ar, v.En, SYSUTCDATETIME() FROM (VALUES\n{keys}\n) v(K, Ar, En) " +
                    "WHERE NOT EXISTS (SELECT 1 FROM SiteContents s WHERE s.SectionKey = v.K);");

            // 3. The landing's lists: a group only while the table holds no row of it.
            foreach (var (group, rows) in ItemGroups)
                sql.Add(Exec($"IF NOT EXISTS (SELECT 1 FROM ContentItems WHERE [Group] = '{group}')\n" +
                    "INSERT INTO ContentItems ([Group], TextAr, TextEn, IconKey, DescriptionAr, DescriptionEn, KickerAr, KickerEn, TagAr, TagEn, " +
                    "LinkUrl, LinkLabelAr, LinkLabelEn, HideAfterUtc, LocalityAr, LocalityEn, CountryCode, SortOrder, IsActive, CreatedAt)\n" +
                    $"SELECT '{group}', v.TA, v.TE, NULL, v.DA, v.DE, v.KA, v.KE, v.GA, v.GE, v.U, v.LA, v.LE, v.H, v.YA, v.YE, v.C, v.S, 1, SYSUTCDATETIME() FROM (VALUES\n" +
                    $"{ItemValues(rows)}\n) v(TA, TE, DA, DE, KA, KE, GA, GE, U, LA, LE, H, YA, YE, C, S);"));

            // 4. The forum FAQ (scope forum), each question only when the forum scope does not have it yet.
            var faqs = string.Join(",\n", ForumFaqs.Select((f, i) => $"({L(f.QuestionAr)}, {L(f.QuestionEn)}, {L(f.AnswerAr)}, {L(f.AnswerEn)}, {i + 1})"));
            sql.Add(Exec("INSERT INTO Faqs (QuestionAr, QuestionEn, AnswerAr, AnswerEn, Scope, SortOrder, IsActive)\n" +
                    $"SELECT v.QA, v.QE, v.AA, v.AE, N'forum', v.S, 1 FROM (VALUES\n{faqs}\n) v(QA, QE, AA, AE, S) " +
                    $"WHERE NOT EXISTS (SELECT 1 FROM Faqs f WHERE f.Scope = N'forum' AND f.QuestionAr {Bin} = v.QA);"));

            // 5. The three partnership tiers, only while the forum has no package (otherwise the admin's packages win).
            var packages = string.Join(",\n", Packages.Select((p, i) =>
                $"({L(p.TitleAr)}, {L(p.TitleEn)}, {L(p.BadgeAr)}, {L(p.BadgeEn)}, N'{p.Tone}', {L(p.BenefitsAr)}, {L(p.BenefitsEn)}, {i + 1})"));
            sql.Add(Exec("IF NOT EXISTS (SELECT 1 FROM SponsorshipPackages WHERE Unit = 'forum')\n" +
                    "INSERT INTO SponsorshipPackages (Unit, TitleAr, TitleEn, PriceTextAr, PriceTextEn, BenefitsAr, BenefitsEn, BadgeAr, BadgeEn, Tone, " +
                    "SortOrder, IsActive, CreatedAt, UpdatedAt)\n" +
                    $"SELECT 'forum', v.TA, v.TE, N'', NULL, v.BA, v.BE, v.GA, v.GE, v.T, v.S, 1, SYSUTCDATETIME(), SYSUTCDATETIME() FROM (VALUES\n" +
                    $"{packages}\n) v(TA, TE, GA, GE, T, BA, BE, S);"));

            // 6. The landing's sections, each only where missing.
            var sections = string.Join(",\n", SectionRows.Select(s => $"('{s.Section}', {s.Order})"));
            sql.Add("INSERT INTO PageSections (PageKey, SectionKey, IsVisible, SortOrder, UpdatedAt)\n" +
                    $"SELECT 'forum', v.S, 1, v.O, SYSUTCDATETIME() FROM (VALUES\n{sections}\n) v(S, O) " +
                    "WHERE NOT EXISTS (SELECT 1 FROM PageSections x WHERE x.PageKey = 'forum' AND x.SectionKey = v.S);");

            // 7. Legacy sections: a missing row is created in its target state (logged as inserted); an existing one is
            //    hidden / moved, its old value logged.
            foreach (var (section, order, visible, target) in HiddenLegacy.Select(h => (h.Section, h.Order, 0, (int?)null))
                         .Concat(MovedLegacy.Select(m => (m.Section, m.Order, 1, (int?)m.Order))))
            {
                sql.Add($"IF NOT EXISTS (SELECT 1 FROM PageSections WHERE PageKey = 'forum' AND SectionKey = '{section}')\nBEGIN\n" +
                        $"INSERT INTO PageSections (PageKey, SectionKey, IsVisible, SortOrder, UpdatedAt) VALUES ('forum', '{section}', {visible}, {order}, SYSUTCDATETIME());\n" +
                        $"INSERT INTO [{LogTable}] ([Step], [TableName], [ColumnName], [RowId]) VALUES ('inserted', 'PageSections', '', SCOPE_IDENTITY());\nEND");
                if (visible == 0)
                {
                    sql.Add($"INSERT INTO [{LogTable}] ([Step], [TableName], [ColumnName], [RowId], [OldValue], [NewValue]) " +
                            $"SELECT 'section', 'PageSections', 'IsVisible', Id, CAST(IsVisible AS nvarchar(10)), N'0' {SectionSet(section, "IsVisible", "0")};");
                    sql.Add($"UPDATE PageSections SET IsVisible = 0 WHERE PageKey = 'forum' AND SectionKey = '{section}' AND IsVisible <> 0;");
                }
                else
                {
                    sql.Add($"INSERT INTO [{LogTable}] ([Step], [TableName], [ColumnName], [RowId], [OldValue], [NewValue]) " +
                            $"SELECT 'section', 'PageSections', 'SortOrder', Id, CAST(SortOrder AS nvarchar(10)), N'{target}' {SectionSet(section, "SortOrder", target.ToString())};");
                    sql.Add($"UPDATE PageSections SET SortOrder = {target} WHERE PageKey = 'forum' AND SectionKey = '{section}' AND SortOrder <> {target};");
                }
            }

            // 8. The forum page's intro (the hero's lead paragraph) and meta (Anas A4), logged; unchanged cells are skipped.
            //    Its UpdatedAt (the sitemap's lastmod) is logged once first, so Down can put it back.
            var anyDiffers = string.Join(" OR ", PageTexts.Select(p => $"ISNULL([{p.Column}], N'') {Bin} <> {L(p.Value)}"));
            sql.Add($"INSERT INTO [{LogTable}] ([Step], [TableName], [ColumnName], [RowId], [OldValue], [NewValue]) " +
                    $"SELECT 'page', 'Pages', 'UpdatedAt', Id, CONVERT(nvarchar(40), UpdatedAt, 126), NULL FROM Pages WHERE [Key] = 'forum' AND ({anyDiffers});");
            foreach (var (column, value) in PageTexts)
            {
                var differs = $"[Key] = 'forum' AND ISNULL([{column}], N'') {Bin} <> {L(value)}";
                sql.Add($"INSERT INTO [{LogTable}] ([Step], [TableName], [ColumnName], [RowId], [OldValue], [NewValue]) " +
                        $"SELECT 'page', 'Pages', '{column}', Id, [{column}], {L(value)} FROM Pages WHERE {differs};");
                sql.Add($"UPDATE Pages SET [{column}] = {L(value)}, UpdatedAt = SYSUTCDATETIME() WHERE {differs};");
            }
            return sql;
        }

        /// <summary>The statements of Down's data part (run before the columns are dropped).</summary>
        public static IReadOnlyList<string> DownSql()
        {
            var sql = new List<string>();

            // 1. FAQ: Up's questions go while unchanged; every other forum question is switched off BEFORE the column goes
            //    (otherwise it would appear on Home and Contact).
            foreach (var f in ForumFaqs)
                sql.Add(Exec($"DELETE FROM Faqs WHERE Scope = N'forum' AND {Eq("QuestionAr", f.QuestionAr)} AND {Eq("QuestionEn", f.QuestionEn)} " +
                             $"AND {Eq("AnswerAr", f.AnswerAr)} AND {Eq("AnswerEn", f.AnswerEn)};"));
            sql.Add(Exec("UPDATE Faqs SET IsActive = 0 WHERE Scope = N'forum';"));

            // 2. Rows Up inserted, while still equal to what Up wrote.
            foreach (var p in Packages)
                sql.Add(Exec($"DELETE FROM SponsorshipPackages WHERE Unit = 'forum' AND {Eq("TitleAr", p.TitleAr)} AND {Eq("TitleEn", p.TitleEn)} " +
                             $"AND {Eq("BadgeAr", p.BadgeAr)} AND {Eq("BadgeEn", p.BadgeEn)} AND Tone = N'{p.Tone}' AND {Eq("BenefitsAr", p.BenefitsAr)} " +
                             $"AND {Eq("BenefitsEn", p.BenefitsEn)} AND PriceTextAr = N'' AND PriceTextEn IS NULL;"));
            foreach (var (group, rows) in ItemGroups)
                foreach (var r in rows)
                    sql.Add(Exec($"DELETE FROM ContentItems WHERE [Group] = '{group}' AND {Eq("TextAr", r.TextAr)} AND {Eq("TextEn", r.TextEn)} " +
                                 $"AND IconKey IS NULL AND {Eq("DescriptionAr", r.DescriptionAr)} AND {Eq("DescriptionEn", r.DescriptionEn)} " +
                                 $"AND {Eq("KickerAr", r.KickerAr)} AND {Eq("KickerEn", r.KickerEn)} AND {Eq("TagAr", r.TagAr)} AND {Eq("TagEn", r.TagEn)} " +
                                 $"AND {Eq("LinkUrl", r.LinkUrl)} AND {Eq("LinkLabelAr", r.LinkLabelAr)} AND {Eq("LinkLabelEn", r.LinkLabelEn)} " +
                                 $"AND {Eq("LocalityAr", r.LocalityAr)} AND {Eq("LocalityEn", r.LocalityEn)} AND {Eq("CountryCode", r.CountryCode)} " +
                                 $"AND {(r.HideAfterUtc is null ? "HideAfterUtc IS NULL" : $"HideAfterUtc = CAST('{r.HideAfterUtc}' AS datetime2)")};"));
            foreach (var r in NewKeys)
                sql.Add($"DELETE FROM SiteContents WHERE SectionKey = {L(r[0])} AND {Eq("ContentAr", r[1])} AND {Eq("ContentEn", r[2])};");

            // 3. Sections: the landing's rows (structure only) and the legacy rows Up created.
            foreach (var (section, _) in SectionRows)
                sql.Add($"DELETE FROM PageSections WHERE PageKey = 'forum' AND SectionKey = '{section}';");
            sql.Add($"DELETE s FROM PageSections s JOIN [{LogTable}] l ON l.[Step] = 'inserted' AND l.[TableName] = 'PageSections' AND l.[RowId] = s.Id;");

            // 4. Logged values back, only where the cell still holds what Up wrote.
            foreach (var column in new[] { "IsVisible", "SortOrder" })
                sql.Add($"UPDATE s SET s.[{column}] = CAST(l.[OldValue] AS int) FROM PageSections s JOIN [{LogTable}] l " +
                        $"ON l.[Step] = 'section' AND l.[ColumnName] = '{column}' AND l.[RowId] = s.Id " +
                        $"WHERE CAST(CAST(s.[{column}] AS int) AS nvarchar(10)) = l.[NewValue];");
            foreach (var (column, _) in PageTexts)
                sql.Add($"UPDATE p SET p.[{column}] = l.[OldValue] FROM Pages p JOIN [{LogTable}] l " +
                        $"ON l.[Step] = 'page' AND l.[ColumnName] = '{column}' AND l.[RowId] = p.Id " +
                        $"WHERE p.[{column}] {Bin} = l.[NewValue] {Bin};");
            // The page's UpdatedAt back only when every logged text is back to its old value (else the page did change).
            var allBack = string.Join(" AND ", PageTexts.Select(p =>
                $"NOT EXISTS (SELECT 1 FROM [{LogTable}] c WHERE c.[Step] = 'page' AND c.[ColumnName] = '{p.Column}' AND c.[RowId] = x.Id " +
                $"AND NOT (x.[{p.Column}] {Bin} = c.[OldValue] {Bin} OR (x.[{p.Column}] IS NULL AND c.[OldValue] IS NULL)))"));
            sql.Add($"UPDATE x SET x.UpdatedAt = CAST(l.[OldValue] AS datetime2) FROM Pages x JOIN [{LogTable}] l " +
                    $"ON l.[Step] = 'page' AND l.[ColumnName] = 'UpdatedAt' AND l.[RowId] = x.Id WHERE {allBack};");

            // 5. The renames back, only where the cell still holds Up's result: the English one first (it ran second), then
            //    the Arabic one (the hamza spelling). 'rename_en_skip' rows changed nothing and are not read.
            foreach (var step in new[] { "rename_en", "rename" })
            foreach (var (table, columns) in RenameTargets)
                foreach (var column in columns)
                    sql.Add($"UPDATE t SET t.[{column}] = l.[OldValue] FROM [{table}] t " +
                            $"JOIN [{LogTable}] l ON l.[Step] = '{step}' AND l.[TableName] = '{table}' AND l.[ColumnName] = '{column}' AND l.[RowId] = t.[Id] " +
                            $"WHERE t.[{column}] {Bin} = l.[NewValue] {Bin};");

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
