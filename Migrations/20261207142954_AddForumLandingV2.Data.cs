using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// The data steps of AddForumLandingV2 (F19: /forum as the second reference landing, `INNOVEST-Landing-Page-2027`, and
    /// its CHANGES-GUIDE). Every literal is FROZEN here: the Arabic verbatim from the reference's index.html and forms.js,
    /// the English from the guide's section 6 or written for it. Images are the bundled files under /assets/forum/landing/
    /// (ContentItems.ImagePath; ForumLandingAssets whitelists them); the admin replaces any of them with an upload.
    /// Up: (1) the log table; (2) the new keys, each INSERTed only where missing; (3) the rows of the five new lists, each
    /// list only while it has no row; (4) the five new /forum sections, each only where missing; (5) the text edits — a cell
    /// is changed only while it still holds the earlier reference's text (an admin's edit is never overwritten), and logged.
    /// (6) the hero's chips and buttons and the header's links COPIED from their old SiteContents keys into three new lists
    /// (CopySql; each list only while it has no row; the old keys stay, unread: RetiredKeys).
    /// A re-run changes nothing. Down: the edits undone in reverse order (only cells that still hold Up's value); every row
    /// of the eight lists (the five new ones and the three copied ones, the admin's own added rows included) and the five
    /// sections deleted; the keys deleted while byte-equal to what Up wrote; the log table dropped. The old hero and header
    /// keys still hold their values, so the earlier code reads them again.
    /// An image an admin uploaded to a new list stays in MediaFiles (its row leaves with Down).
    /// </summary>
    public partial class AddForumLandingV2
    {
        private const string Bin = "COLLATE Latin1_General_100_BIN2";

        /// <summary>The migration-owned log (not an EF entity): the cells Up edited (edit number, row Id, earlier value).</summary>
        public const string LogTable = "__AddForumLandingV2Log";

        /// <summary>SiteContents: key, Arabic, English (null = the English column stays NULL: neutral or empty keys).</summary>
        public static readonly string[][] NewKeys =
        [
            ["section_forum_logos_title", "جهات شاركت معنا في مسيرة المنتدى", "Organisations that have joined us on the forum’s journey"],
            ["section_forum_gallery_kicker", "النسخ السابقة", "Past editions"],
            ["section_forum_gallery_title", "شاهد بنفسك {حجم الحدث والحضور}", "See {the scale and the audience} for yourself"],
            ["section_forum_gallery_intro", "لقطات من النسخ السابقة، وفيديو لكل نسخة.", "Moments from past editions, and a video of each one."],
            ["section_forum_videos_title", "فيديوهات {النسخ الخمسة}", "Videos of {the five editions}"],
            ["section_forum_tiktok_kicker", "من TikTok", "On TikTok"],
            ["section_forum_tiktok_title", "التلفزيون المصري {من داخل جامعة الدول العربية}", "Egyptian TV {reports from inside the League of Arab States}"],
            ["section_forum_tiktok_intro", "تغطية وتقرير خاص من التلفزيون المصري أثناء فعالية تدشين منتدى الابتكار والاستثمار العربي.", "Special coverage and a report by Egyptian TV during the launch event of the Arab Innovation & Investment Forum."],
            ["forum_tiktok_cta_label", "تابعنا على TikTok", "Follow us on TikTok"],
            ["forum_tiktok_cta_link", "https://www.tiktok.com/@innovest1", null],
            ["section_forum_packages_kicker", "باقات المشاركة والحضور", "Participation and attendance packages"],
            ["section_forum_packages_title", "اختر {الباقة المناسبة لك}", "Choose {the right package for you}"],
            ["section_forum_packages_intro", "اختر الباقة واطلب سعرها، وسيتواصل معك فريق المنتدى بالتفاصيل.", "Choose a package and request its price; the forum team will contact you with the details."],
            ["forum_packages_cta_label", "اطلب سعر الباقة", "Request package price"],
            ["forum_startups_deadline_label", "آخر موعد للتسجيل", "Registration deadline"],
            ["forum_startups_deadline", "15 ديسمبر 2026", "15 December 2026"],
            ["forum_startups_closed_label", "انتهى التسجيل", "Registration closed"],
            ["forum_volunteer_title", "فريق المتطوعين", "Volunteer team"],
            ["forum_volunteer_text", "شكراً لكل من تقدّم للانضمام إلى فريق متطوعي النسخة الخامسة.", "Thank you to everyone who applied to join the 5th edition volunteer team."],
            ["forum_volunteer_on", "0", null],
            ["forum_volunteer_link", "https://bit.ly/Vol-05-Volunteer", null],
            ["forum_volunteer_label", "تطوّع معنا", "Volunteer with us"],
            ["forum_volunteer_closed_label", "تم غلق باب التطوع", "Volunteer applications are closed"],
            ["forum_footer_link_volunteer", "التطوع", "Volunteering"],
            ["forum_footer_link_videos", "فيديوهات النسخ السابقة", "Videos of past editions"],
            ["forum_reg_package_on", "1", null],
            ["forum_reg_package_until", "", null],
            ["forum_reg_package_closed", "تم إغلاق حجز الباقات. تواصل معنا على 01515204475.", "Package bookings are closed. Contact us on 01515204475."],
            ["forum_reg_package_tab", "طلب سعر باقة", "Package price"],
            ["forum_reg_package_title", "اطلب سعر الباقة", "Request a package price"],
            ["forum_reg_package_intro", "اختر الباقة واترك بياناتك، وسيرسل لك فريق المنتدى السعر وتفاصيل الحجز.", "Choose a package and leave your details; the forum team will send you the price and booking details."],
            ["forum_reg_package_submit", "اطلب السعر", "Request the price"],
            ["forum_reg_package_consent", "أوافق على تواصل فريق المنتدى معي بخصوص طلبي.", "I agree to the forum team contacting me about my request."],
            ["forum_reg_package_foot", "", null],
            ["forum_reg_package_success", "تم استلام طلبك بنجاح. سيتواصل معك فريق المنتدى قريباً.", "Your request has been received. The forum team will be in touch shortly."],
            ["forum_reg_attend_until", "", null],
            ["forum_reg_attend_closed", "تم إغلاق تسجيل الحضور. تواصل معنا على 01515204475.", "Attendance registration is closed. Contact us on 01515204475."],
            ["forum_reg_exhibit_until", "2026-12-31T21:59:00Z", null],
            ["forum_reg_exhibit_closed", "انتهى موعد حجز أجنحة المعرض. تواصل معنا على 01515204475.", "Booth booking has closed. Contact us on 01515204475."],
            ["forum_reg_partner_until", "", null],
            ["forum_reg_partner_closed", "تم إغلاق طلبات الشراكة. تواصل معنا على 01515204475.", "Partnership requests are closed. Contact us on 01515204475."],
            ["forum_reg_startup_until", "2026-12-15T21:59:00Z", null],
            ["forum_reg_startup_closed", "انتهى التسجيل في مسابقة INNOVEST يوم 15 ديسمبر. شكراً لكل من تقدّم.", "Registration for the INNOVEST Competition closed on 15 December. Thank you to everyone who applied."],
            ["forum_footer_link_package", "", null],
            ["forum_register_phone_placeholder", "", null],
            ["forum_register_url_placeholder", "", null],
            ["forum_reg_attend_label_fullname", "", null],
            ["forum_reg_attend_label_organization", "", null],
            ["forum_reg_attend_label_jobtitle", "", null],
            ["forum_reg_attend_label_roleid", "", null],
            ["forum_reg_attend_label_email", "", null],
            ["forum_reg_attend_label_phone", "", null],
            ["forum_reg_attend_label_country", "", null],
            ["forum_reg_attend_label_daysid", "", null],
            ["forum_reg_package_label_packageid", "", null],
            ["forum_reg_package_label_fullname", "", null],
            ["forum_reg_package_label_organization", "", null],
            ["forum_reg_package_label_country", "", null],
            ["forum_reg_package_label_email", "", null],
            ["forum_reg_package_label_phone", "", null],
            ["forum_reg_package_label_notes", "", null],
            ["forum_reg_exhibit_label_organization", "", null],
            ["forum_reg_exhibit_label_sectorid", "", null],
            ["forum_reg_exhibit_label_fullname", "", null],
            ["forum_reg_exhibit_label_boothtypeid", "", null],
            ["forum_reg_exhibit_label_email", "", null],
            ["forum_reg_exhibit_label_phone", "", null],
            ["forum_reg_exhibit_label_notes", "", null],
            ["forum_reg_partner_label_organization", "", null],
            ["forum_reg_partner_label_partnershiptypeid", "", null],
            ["forum_reg_partner_label_fullname", "", null],
            ["forum_reg_partner_label_jobtitle", "", null],
            ["forum_reg_partner_label_email", "", null],
            ["forum_reg_partner_label_phone", "", null],
            ["forum_reg_partner_label_goals", "", null],
            ["forum_reg_startup_label_startupname", "", null],
            ["forum_reg_startup_label_fullname", "", null],
            ["forum_reg_startup_label_sectorid", "", null],
            ["forum_reg_startup_label_stageid", "", null],
            ["forum_reg_startup_label_email", "", null],
            ["forum_reg_startup_label_phone", "", null],
            ["forum_reg_startup_label_websiteurl", "", null],
            ["forum_reg_startup_label_country", "", null],
            ["forum_reg_startup_label_pitch", "", null],
        ];

        /// <summary>A text edit: the table, the rows it may touch, the column, the earlier reference's text and the new one.
        /// Whole: the cell must equal Old; otherwise Old is a part of the cell, replaced while New is not already in it.</summary>
        public sealed record Edit(string Table, string Filter, string Column, string Old, string New, bool Whole = true);

        public static readonly Edit[] Edits =
        [
            new("SiteContents", "SectionKey = N'forum_hero_chip2_place'", "ContentAr", "مركز القاهرة الدولي للمؤتمرات · قاعة نفرتيتي", "مركز القاهرة الدولي للمعارض والمؤتمرات"),
            new("SiteContents", "SectionKey = N'forum_hero_chip2_place'", "ContentEn", "Cairo International Convention Centre · Nefertiti Hall", "Cairo International Exhibition & Convention Centre"),
            new("SiteContents", "SectionKey = N'forum_reg_attend_intro'", "ContentAr", "التسجيل المسبق ليومي 12 و13 يناير في قاعة نفرتيتي. حضور يوم 11 يناير في الجامعة العربية بالدعوة، ويمكنك طلب دعوة من هنا.", "سجّل بياناتك لحضور يومي 12 و13 يناير في مركز القاهرة الدولي للمعارض والمؤتمرات، وسيتواصل معك الفريق لتأكيد التذكرة."),
            new("SiteContents", "SectionKey = N'forum_reg_attend_intro'", "ContentEn", "Advance registration for 12 and 13 January in Nefertiti Hall. Attendance on 11 January at the Arab League is by invitation; you can request an invitation here.", "Register your details to attend on 12 and 13 January at the Cairo International Exhibition & Convention Centre, and the team will contact you to confirm your ticket."),
            new("SiteContents", "SectionKey = N'forum_reg_exhibit_intro'", "ContentAr", "في قاعة نفرتيتي", "في مركز القاهرة الدولي للمعارض والمؤتمرات", Whole: false),
            new("SiteContents", "SectionKey = N'forum_reg_exhibit_intro'", "ContentEn", "in Nefertiti Hall", "at the Cairo International Exhibition & Convention Centre", Whole: false),
            new("SiteContents", "SectionKey = N'forum_reg_startup_intro'", "ContentAr", "التقديم في المسابقة من 4 إلى 17 ديسمبر 2026. تتأهل 50 شركة للمعرض، والنهائي أمام شبكة الملائكة العرب يوم 13 يناير.", "آخر موعد للتسجيل 15 ديسمبر 2026. تتأهل 50 شركة للمعرض، والنهائي أمام شبكة الملائكة العرب يوم 13 يناير."),
            new("SiteContents", "SectionKey = N'forum_reg_startup_intro'", "ContentEn", "Competition applications run from 4 to 17 December 2026. Fifty companies qualify for the exhibition, and the final is before the Arab Angel Investors Network on 13 January.", "Registration deadline: 15 December 2026. Fifty companies qualify for the exhibition, and the final is before the Arab Angel Investors Network on 13 January."),
            new("SiteContents", "SectionKey = N'forum_reg_startup_tab'", "ContentAr", "الشركات الناشئة", "مسابقة INNOVEST"),
            new("SiteContents", "SectionKey = N'forum_reg_startup_tab'", "ContentEn", "Startups", "INNOVEST Competition"),
            new("SiteContents", "SectionKey = N'forum_reg_startup_title'", "ContentAr", "قدّم شركتك الناشئة", "سجّل في مسابقة INNOVEST"),
            new("SiteContents", "SectionKey = N'forum_reg_startup_title'", "ContentEn", "Apply with your startup", "Register for the INNOVEST Competition"),
            new("SiteContents", "SectionKey = N'forum_reg_startup_submit'", "ContentAr", "أرسل طلب التقديم", "سجّل في المسابقة"),
            new("SiteContents", "SectionKey = N'forum_reg_startup_submit'", "ContentEn", "Submit application", "Register for the competition"),
            new("SiteContents", "SectionKey = N'section_forum_exhibit_cards_intro'", "ContentAr", "يومان في قاعة نفرتيتي بمركز القاهرة الدولي للمؤتمرات", "يومان في مركز القاهرة الدولي للمعارض والمؤتمرات", Whole: false),
            new("SiteContents", "SectionKey = N'section_forum_exhibit_cards_intro'", "ContentEn", "Two days in Nefertiti Hall at the Cairo International Convention Centre", "Two days at the Cairo International Exhibition & Convention Centre", Whole: false),
            new("SiteContents", "SectionKey = N'section_forum_startup_steps_intro'", "ContentAr", "باب التقديم مفتوح من 4 حتى 17 ديسمبر 2026. تتأهل 50 شركة للعرض في المعرض، ويُقام النهائي يوم 13 يناير أمام المستثمرين.", "تتأهل 50 شركة للعرض في المعرض، ويُقام النهائي يوم 13 يناير أمام المستثمرين."),
            new("SiteContents", "SectionKey = N'section_forum_startup_steps_intro'", "ContentEn", "Applications are open from 4 to 17 December 2026. Fifty companies qualify to exhibit, and the final takes place on 13 January in front of investors.", "Fifty companies qualify to exhibit, and the final takes place on 13 January in front of investors."),
            new("SiteContents", "SectionKey = N'section_forum_startup_steps_kicker'", "ContentAr", "مسابقة الشركات الناشئة", "مسابقة INNOVEST"),
            new("SiteContents", "SectionKey = N'section_forum_startup_steps_kicker'", "ContentEn", "Startup competition", "INNOVEST Competition"),
            new("SiteContents", "SectionKey = N'forum_startups_cta_label'", "ContentAr", "قدّم الآن", "سجّل في المسابقة"),
            new("SiteContents", "SectionKey = N'forum_startups_cta_label'", "ContentEn", "Apply now", "Register for the competition"),
            new("SiteContents", "SectionKey = N'forum_nav_label_startups'", "ContentAr", "الشركات الناشئة", "المسابقة"),
            new("SiteContents", "SectionKey = N'forum_nav_label_startups'", "ContentEn", "Startups", "Competition"),
            new("SiteContents", "SectionKey = N'forum_footer_link_startup'", "ContentAr", "مسابقة الشركات الناشئة", "مسابقة INNOVEST"),
            new("SiteContents", "SectionKey = N'forum_footer_link_startup'", "ContentEn", "Startup competition", "INNOVEST Competition"),
            new("SiteContents", "SectionKey = N'forum_reg_attend_consent'", "ContentAr", "أوافق على تواصل فريق المنتدى معي بخصوص التسجيل والتحديثات.", "أوافق على تواصل فريق المنتدى معي بخصوص طلبي."),
            new("SiteContents", "SectionKey = N'forum_reg_attend_consent'", "ContentEn", "I agree to the forum team contacting me about my registration and updates.", "I agree to the forum team contacting me about my request."),
            new("SiteContents", "SectionKey = N'forum_reg_exhibit_consent'", "ContentAr", "أوافق على تواصل فريق المنتدى معي لإرسال عرض الأجنحة.", "أوافق على تواصل فريق المنتدى معي بخصوص طلبي."),
            new("SiteContents", "SectionKey = N'forum_reg_exhibit_consent'", "ContentEn", "I agree to the forum team contacting me to send the booth offer.", "I agree to the forum team contacting me about my request."),
            new("SiteContents", "SectionKey = N'forum_reg_partner_consent'", "ContentAr", "أوافق على تواصل فريق المنتدى معي.", "أوافق على تواصل فريق المنتدى معي بخصوص طلبي."),
            new("SiteContents", "SectionKey = N'forum_reg_partner_consent'", "ContentEn", "I agree to the forum team contacting me.", "I agree to the forum team contacting me about my request."),
            new("SiteContents", "SectionKey = N'forum_reg_startup_consent'", "ContentAr", "أوافق على شروط المسابقة وتواصل فريق المنتدى معي.", "أوافق على تواصل فريق المنتدى معي بخصوص طلبي."),
            new("SiteContents", "SectionKey = N'forum_reg_startup_consent'", "ContentEn", "I accept the competition terms and agree to the forum team contacting me.", "I agree to the forum team contacting me about my request."),
            new("ContentItems", "[Group] = 'forum_program_days'", "TagAr", "الحضور بالدعوة", "بالدعوة أو الباقة الماسية والذهبية"),
            new("ContentItems", "[Group] = 'forum_program_days'", "TagEn", "By invitation", "By invitation, or with the Premium and Gold packages"),
            new("ContentItems", "[Group] = 'forum_program_days'", "TextAr", "قاعة نفرتيتي · مركز القاهرة الدولي للمؤتمرات", "مركز القاهرة الدولي للمعارض والمؤتمرات"),
            new("ContentItems", "[Group] = 'forum_program_days'", "TextEn", "Nefertiti Hall · Cairo International Convention Centre", "Cairo International Exhibition & Convention Centre"),
            new("ContentItems", "[Group] = 'forum_venues'", "TextAr", "قاعة نفرتيتي · مركز القاهرة الدولي للمؤتمرات", "مركز القاهرة الدولي للمعارض والمؤتمرات"),
            new("ContentItems", "[Group] = 'forum_venues'", "TextEn", "Nefertiti Hall · Cairo International Convention Centre", "Cairo International Exhibition & Convention Centre"),
            new("ContentItems", "[Group] = 'forum_venues'", "DescriptionAr", "الحضور بالدعوة", "الحضور بالدعوة أو بالباقة الماسية والذهبية", Whole: false),
            new("ContentItems", "[Group] = 'forum_venues'", "DescriptionEn", "By invitation", "By invitation, or with the Premium and Gold packages", Whole: false),
            new("ContentItems", "[Group] = 'forum_exhibit_cards'", "DescriptionAr", "في قاعة نفرتيتي", "في مركز القاهرة الدولي للمعارض والمؤتمرات", Whole: false),
            new("ContentItems", "[Group] = 'forum_exhibit_cards'", "DescriptionEn", "in Nefertiti Hall", "at the Cairo International Exhibition & Convention Centre", Whole: false),
            new("ContentItems", "[Group] = 'forum_key_dates'", "TextAr", "4 – 17 ديسمبر", "15 ديسمبر"),
            new("ContentItems", "[Group] = 'forum_key_dates'", "TextEn", "4–17 December", "15 December"),
            new("ContentItems", "[Group] = 'forum_key_dates'", "DescriptionAr", "التقديم في مسابقة الشركات الناشئة", "آخر موعد للتسجيل في مسابقة INNOVEST"),
            new("ContentItems", "[Group] = 'forum_key_dates'", "DescriptionEn", "Startup competition applications", "INNOVEST Competition registration deadline"),
            new("ContentItems", "[Group] = 'forum_startup_steps'", "DescriptionAr", "من 4 إلى 17 ديسمبر عبر نموذج التسجيل.", "حتى 15 ديسمبر عبر نموذج المسابقة."),
            new("ContentItems", "[Group] = 'forum_startup_steps'", "DescriptionEn", "4 to 17 December through the registration form.", "Until 15 December through the competition form."),
            new("ContentItems", "[Group] = 'forum_startup_steps'", "TextAr", "التقديم", "التسجيل"),
            new("ContentItems", "[Group] = 'forum_startup_steps'", "TextEn", "Apply", "Registration"),
            new("ContentItems", "[Group] = 'forum_attend_days'", "TextAr", "12 و13 يناير (قاعة نفرتيتي)", "12 و13 يناير"),
            new("ContentItems", "[Group] = 'forum_attend_days'", "TextEn", "12 and 13 January (Nefertiti Hall)", "12 and 13 January"),
            new("ContentItems", "[Group] = 'forum_attend_days'", "TextAr", "طلب دعوة ليوم 11 يناير (الجامعة العربية)", "طلب دعوة ليوم 11 يناير (جامعة الدول العربية)"),
            new("ContentItems", "[Group] = 'forum_attend_days'", "TextEn", "Request an invitation for 11 January (Arab League)", "Request an invitation for 11 January (League of Arab States)"),
            new("Faqs", "Scope = 'forum'", "AnswerAr", "حضور يوم 11 يناير بالدعوة. اختر «طلب دعوة ليوم 11 يناير» في نموذج الحضور، وسيتواصل معك الفريق.", "حضور يوم 11 يناير بالدعوة، أو من خلال الباقة الماسية أو الذهبية. لطلب دعوة اختر «طلب دعوة ليوم 11 يناير» في نموذج الحضور، وسيتواصل معك الفريق."),
            new("Faqs", "Scope = 'forum'", "AnswerEn", "Attendance on 11 January is by invitation. Choose \"Request an invitation for 11 January\" in the attendance form and the team will contact you.", "Attendance on 11 January is by invitation, or with the Premium or Gold package. To request an invitation, choose \"Request an invitation for 11 January\" in the attendance form and the team will contact you."),
            new("Faqs", "Scope = 'forum'", "QuestionAr", "هل الحضور في قاعة نفرتيتي يتطلب تسجيلاً؟", "هل حضور يومي 12 و13 يناير يتطلب تسجيلاً؟"),
            new("Faqs", "Scope = 'forum'", "QuestionEn", "Do I need to register to attend in Nefertiti Hall?", "Do I need to register to attend on 12 and 13 January?"),
            new("Faqs", "Scope = 'forum'", "AnswerAr", "نعم، الحضور يومي 12 و13 يناير بالتسجيل المسبق عبر نموذج الحضور في هذه الصفحة.", "نعم، سجّل من نموذج الحضور في هذه الصفحة، وسيتواصل معك الفريق لتأكيد التذكرة."),
            new("Faqs", "Scope = 'forum'", "AnswerEn", "Yes. Attendance on 12 and 13 January is by advance registration through the attendance form on this page.", "Yes. Register through the attendance form on this page and the team will contact you to confirm your ticket."),
            new("Faqs", "Scope = 'forum'", "QuestionAr", "من يمكنه التقديم في مسابقة الشركات الناشئة؟", "من يمكنه التسجيل في مسابقة INNOVEST؟"),
            new("Faqs", "Scope = 'forum'", "QuestionEn", "Who can apply to the startup competition?", "Who can register for the INNOVEST Competition?"),
            new("Faqs", "Scope = 'forum'", "AnswerAr", "التقديم من 4 إلى 17 ديسمبر 2026.", "آخر موعد للتسجيل 15 ديسمبر 2026.", Whole: false),
            new("Faqs", "Scope = 'forum'", "AnswerEn", "Applications run from 4 to 17 December 2026.", "The registration deadline is 15 December 2026.", Whole: false),
            new("Pages", "[Key] = 'forum'", "MetaDescriptionAr", "مركز القاهرة الدولي للمؤتمرات", "مركز القاهرة الدولي للمعارض والمؤتمرات", Whole: false),
            new("Pages", "[Key] = 'forum'", "MetaDescriptionEn", "Cairo International Convention Centre", "Cairo International Exhibition & Convention Centre", Whole: false),
            new("Pages", "[Key] = 'forum'", "MetaDescriptionEn", "or partner with us.", "or partner.", Whole: false),
            new("SponsorshipPackages", "1 = 1", "BenefitsAr", "مائدة مغلقة مع الوزراء", "مائدة مغلقة مع أصحاب القرار", Whole: false),
            new("SponsorshipPackages", "1 = 1", "BenefitsEn", "A closed-door roundtable with ministers", "A closed-door roundtable with decision-makers", Whole: false),
        ];

        /// <summary>A new list row.</summary>
        public sealed record Row(string TextAr, string TextEn, string DescriptionAr = null, string DescriptionEn = null,
            string KickerAr = null, string KickerEn = null, string TagAr = null, string TagEn = null, string LinkUrl = null,
            string ImagePath = null, string Variant = null);

        private const string Dir = "/assets/forum/landing/";

        /// <summary>The logo strip in the reference's order (government bodies first), named as the reference's alt texts.
        /// No English names were given: the English column stays NULL (the page falls back to Arabic, marked lang="ar").</summary>
        public static readonly Row[] Logos =
        [
            new("جامعة الدول العربية", null, ImagePath: Dir + "logos/las.jpg"),
            new("وزارة الشباب والرياضة", null, ImagePath: Dir + "logos/youth.jpg"),
            new("وزارة التخطيط والتنمية الاقتصادية والتعاون الدولي", null, ImagePath: Dir + "logos/plan.jpg"),
            new("وزارة الاستثمار والتجارة الخارجية", null, ImagePath: Dir + "logos/invest.jpg"),
            new("وزارة الاتصالات وتكنولوجيا المعلومات", null, ImagePath: Dir + "logos/ict.jpg"),
            new("وزارة التعليم العالي والبحث العلمي", null, ImagePath: Dir + "logos/edu.jpg"),
            new("وزارة الصناعة", null, ImagePath: Dir + "logos/industry.jpg"),
            new("وزارة البيئة", null, ImagePath: Dir + "logos/env.jpg"),
            new("وزارة التضامن الاجتماعي", null, ImagePath: Dir + "logos/social.jpg"),
            new("مصلحة الضرائب المصرية", null, ImagePath: Dir + "logos/tax.jpg"),
            new("الهيئة العامة للاستثمار والمناطق الحرة", null, ImagePath: Dir + "logos/gafi.jpg"),
            new("UNIDO", null, ImagePath: Dir + "logos/unido.jpg"),
            new("ITPO البحرين", null, ImagePath: Dir + "logos/itpo.jpg"),
            new("الهيئة العامة للتنمية الصناعية", null, ImagePath: Dir + "logos/ida.jpg"),
            new("الهيئة العامة للرقابة على الصادرات والواردات", null, ImagePath: Dir + "logos/goeic.jpg"),
            new("البنك المصري لتنمية الصادرات", null, ImagePath: Dir + "logos/ebank.jpg"),
            new("المجلس الأعلى للتعليم التكنولوجي", null, ImagePath: Dir + "logos/scte.jpg"),
            new("ITIDA", null, ImagePath: Dir + "logos/a1.jpg"),
            new("جهاز تنمية المشروعات", null, ImagePath: Dir + "logos/c13.jpg"),
            new("مركز تحديث الصناعة", null, ImagePath: Dir + "logos/a8.jpg"),
            new("TIEC", null, ImagePath: Dir + "logos/b1.jpg"),
            new("مراكز إبداع مصر الرقمية", null, ImagePath: Dir + "logos/a4.jpg"),
            new("تحالف شركاء جامعة الدول العربية للاستدامة", null, ImagePath: Dir + "logos/a3.jpg"),
            new("مؤسسة شباب قادرون", null, ImagePath: Dir + "logos/qaderoon.jpg"),
            new("Innovest Holding", null, ImagePath: Dir + "logos/holding.jpg"),
            new("اتحاد المستثمرات العرب", null, ImagePath: Dir + "logos/b12.jpg"),
            new("الاتحاد العام للجمعيات والمؤسسات الأهلية", null, ImagePath: Dir + "logos/d12.jpg"),
            new("Rotary District 2451", null, ImagePath: Dir + "logos/c1.jpg"),
            new("مجتمع عمال مصر", null, ImagePath: Dir + "logos/b13.jpg"),
            new("جامعة حلوان التكنولوجية الدولية", null, ImagePath: Dir + "logos/a2.jpg"),
            new("جامعة برج العرب التكنولوجية", null, ImagePath: Dir + "logos/b2.jpg"),
            new("مركز الريادة والابتكار", null, ImagePath: Dir + "logos/b3.jpg"),
            new("الجامعة المصرية الصينية", null, ImagePath: Dir + "logos/b4.jpg"),
            new("جامعة الدلتا", null, ImagePath: Dir + "logos/b5.jpg"),
            new("جامعة 6 أكتوبر التكنولوجية", null, ImagePath: Dir + "logos/b8.jpg"),
            new("جامعة أسيوط التكنولوجية الدولية", null, ImagePath: Dir + "logos/b9.jpg"),
            new("جامعة طيبة التكنولوجية", null, ImagePath: Dir + "logos/b10.jpg"),
            new("جامعة مدينة السادات", null, ImagePath: Dir + "logos/b11.jpg"),
            new("جامعة القاهرة الجديدة التكنولوجية", null, ImagePath: Dir + "logos/c5.jpg"),
            new("جامعة الدلتا التكنولوجية", null, ImagePath: Dir + "logos/d2.jpg"),
            new("جامعة أسيوط الجديدة التكنولوجية", null, ImagePath: Dir + "logos/d3.jpg"),
            new("جامعة سمنود التكنولوجية", null, ImagePath: Dir + "logos/d4.jpg"),
            new("جامعة شرق بورسعيد التكنولوجية", null, ImagePath: Dir + "logos/d6.jpg"),
            new("جامعة الفيوم التكنولوجية الدولية", null, ImagePath: Dir + "logos/d7.jpg"),
            new("الجامعة العمالية", null, ImagePath: Dir + "logos/d10.jpg"),
            new("جامعة بني سويف التكنولوجية", null, ImagePath: Dir + "logos/d11.jpg"),
            new("Capital Hub", null, ImagePath: Dir + "logos/a12.jpg"),
            new("PTS Holdings", null, ImagePath: Dir + "logos/b6.jpg"),
            new("Logic Group", null, ImagePath: Dir + "logos/a13.jpg"),
            new("FinTech Gate", null, ImagePath: Dir + "logos/a9.jpg"),
            new("مصر مباشر", null, ImagePath: Dir + "logos/a7.jpg"),
            new("El Gamal", null, ImagePath: Dir + "logos/b7.jpg"),
            new("Secret Mark", null, ImagePath: Dir + "logos/a5.jpg"),
            new("Sanadk", null, ImagePath: Dir + "logos/a6.jpg"),
            new("Conex Medical Centre", null, ImagePath: Dir + "logos/a10.jpg"),
            new("بيزنس يا شباب", null, ImagePath: Dir + "logos/a11.jpg"),
            new("Coderz Group", null, ImagePath: Dir + "logos/c2.jpg"),
            new("OKO E-Ventures", null, ImagePath: Dir + "logos/c3.jpg"),
            new("فرسان التغيير", null, ImagePath: Dir + "logos/c4.jpg"),
            new("Eventocity", null, ImagePath: Dir + "logos/c6.jpg"),
            new("Meta Mall Startup", null, ImagePath: Dir + "logos/c7.jpg"),
            new("ريلزاوي", null, ImagePath: Dir + "logos/c8.jpg"),
            new("Gazels Group", null, ImagePath: Dir + "logos/c9.jpg"),
            new("RIIHED", null, ImagePath: Dir + "logos/c10.jpg"),
            new("Distance School", null, ImagePath: Dir + "logos/c11.jpg"),
            new("Point Zero", null, ImagePath: Dir + "logos/c12.jpg"),
            new("Alondra Academy", null, ImagePath: Dir + "logos/d5.jpg"),
            new("Made in Egypt", null, ImagePath: Dir + "logos/d8.jpg"),
            new("SAY PR & Media", null, ImagePath: Dir + "logos/d9.jpg"),
            new("Tesla Developments", null, ImagePath: Dir + "logos/d13.jpg"),
        ];

        public static readonly Row[] Gallery =
        [
            new("المشاركون في النسخة الرابعة 2026 أمام مقر جامعة الدول العربية", "4th edition participants (2026) outside the League of Arab States headquarters", ImagePath: Dir + "photos/10b.jpg"),
            new("جلسات النسخة الرابعة 2026 بجامعة الدول العربية", "4th edition sessions (2026) at the League of Arab States", ImagePath: Dir + "photos/11b.jpg", Variant: "wide"),
            new("المعرض المصاحب 2026", "The accompanying exhibition, 2026", ImagePath: Dir + "photos/9-2.jpg"),
            new("جوائز النسخة الرابعة 2026", "4th edition awards, 2026", ImagePath: Dir + "photos/9-3.jpg"),
            new("تغطية إعلامية 2024", "Media coverage, 2024", ImagePath: Dir + "photos/18-2.jpg"),
            new("مؤتمر ريادة الأعمال والاستثمار العربي 2024", "Arab Entrepreneurship & Investment Conference, 2024", ImagePath: Dir + "photos/17-1.jpg"),
            new("الفائزون في مسابقة 2025", "The 2025 competition winners", ImagePath: Dir + "photos/16-3.jpg"),
            new("ضيوف قمة الأردن 2025", "Guests of the Jordan summit, 2025", ImagePath: Dir + "photos/14-2.jpg"),
        ];

        /// <summary>The video cards in the page's order; the links from the reference's forms.js (the first is a Drive folder:
        /// it opens in a new tab).</summary>
        public static readonly Row[] Videos =
        [
            new("مؤتمر ريادة الأعمال والتحول الرقمي", "Entrepreneurship & Digital Transformation Conference", KickerAr: "النسخة الأولى · 2023", KickerEn: "1st Edition · 2023", LinkUrl: "https://drive.google.com/drive/folders/1ycvSjmj2WyHTujpX6npiiGxpxrWOHlaD?usp=sharing", ImagePath: Dir + "photos/19-1.jpg"),
            new("مؤتمر ريادة الأعمال والاستثمار العربي", "Arab Entrepreneurship & Investment Conference", KickerAr: "النسخة الثانية · 2024", KickerEn: "2nd Edition · 2024", LinkUrl: "https://drive.google.com/file/d/1aXo459g2DEoJOh73ydzLPpaGRm5bXpTI/view?usp=sharing", ImagePath: Dir + "photos/17b.jpg"),
            new("منتدى الابتكار والاستثمار العربي", "Arab Innovation & Investment Forum", KickerAr: "النسخة الثالثة · 2025", KickerEn: "3rd Edition · 2025", LinkUrl: "https://drive.google.com/file/d/18Ge8U-woSrFTVwyfwN7pATWkAuaPVtjn/view?usp=sharing", ImagePath: Dir + "photos/16b.jpg"),
            new("منتدى الابتكار والاستثمار العربي", "Arab Innovation & Investment Forum", KickerAr: "النسخة الرابعة · 2026", KickerEn: "4th Edition · 2026", LinkUrl: "https://drive.google.com/file/d/1qIID79deWfhZuK3jx0G3TJlko9sSWeWt/view?usp=sharing", ImagePath: Dir + "photos/9b.jpg", Variant: "tall"),
            new("برومو منتدى الابتكار والاستثمار العربي 2027", "Arab Innovation & Investment Forum 2027 promo", KickerAr: "النسخة الخامسة", KickerEn: "5th Edition", LinkUrl: "https://drive.google.com/file/d/1YZ9LaDTT4-MIR3a60ZFUBB9gAjiaKk4P/view?usp=sharing", ImagePath: Dir + "photos/7b.jpg"),
            new("قمة الابتكار والتكنولوجيا للشباب العربي", "Arab Youth Innovation & Technology Summit", KickerAr: "نسخة الأردن · 2025", KickerEn: "Jordan Edition · 2025", LinkUrl: "https://drive.google.com/file/d/1gGHK2cm5vzkeSMHKhnn1J_zuhMVskbRU/view?usp=sharing", ImagePath: Dir + "photos/14b.jpg"),
        ];

        public static readonly Row[] Tiktok =
        [
            new("تقرير التلفزيون المصري عن المنتدى", "Egyptian TV report on the forum",
                LinkUrl: "https://www.tiktok.com/@innovest1/video/7705013699781823752", ImagePath: Dir + "photos/tiktok.jpg"),
        ];

        /// <summary>The five packages (no prices): badge in Tag, the price form's name in Kicker, the tone in Variant; a
        /// part of a benefit between { } is shown small.</summary>
        public static readonly Row[] Packages =
        [
            new("المشاركة الماسية", "Premium participation", "حضور الافتتاح بجامعة الدول العربية\nحلقة بودكاست خاصة وظهور تلفزيوني\nلقاءات B2B طوال أيام المنتدى\nالعشاء الختامي وجلسة تصوير\n5 دعوات إضافية {(حضور عادي)}\nخصم 50% على فعاليات INNOVEST في 2027",
                "The opening at the League of Arab States\nA dedicated podcast episode and a TV appearance\nB2B meetings on all forum days\nThe closing dinner and a photo session\n5 extra invitations {(general admission)}\n50% off INNOVEST events in 2027",
                KickerAr: "الماسية PREMIUM", KickerEn: "Premium · PREMIUM", TagAr: "PREMIUM", TagEn: "PREMIUM", Variant: "strategic"),
            new("المشاركة الذهبية", "Gold participation", "حضور الافتتاح بجامعة الدول العربية\nالمشاركة في حلقة بودكاست\nلقاءات B2B وتغطية إعلامية\nالعشاء الختامي وجلسة تصوير\n3 دعوات إضافية {(حضور عادي)}\nخصم 25% على فعاليات INNOVEST في 2027",
                "The opening at the League of Arab States\nParticipation in a podcast episode\nB2B meetings and media coverage\nThe closing dinner and a photo session\n3 extra invitations {(general admission)}\n25% off INNOVEST events in 2027",
                KickerAr: "الذهبية VIP+", KickerEn: "Gold · VIP+", TagAr: "VIP+", TagEn: "VIP+", Variant: "gold"),
            new("المشاركة الفضية", "Silver participation", "لقاءات أعمال ثنائية B2B\nحضور المعرض\nتغطية إعلامية وجلسة تصوير\nدرع المشاركة\nدعوة إضافية {(حضور عادي)}\nخصم 10% على فعاليات INNOVEST في 2027",
                "B2B business meetings\nExhibition access\nMedia coverage and a photo session\nA participation shield\n1 extra invitation {(general admission)}\n10% off INNOVEST events in 2027",
                KickerAr: "الفضية VIP", KickerEn: "Silver · VIP", TagAr: "VIP", TagEn: "VIP"),
            new("الحضور العادي", "General admission", "حضور فعاليات المنتدى يومي 12 و13 يناير فقط\nمركز القاهرة الدولي للمعارض والمؤتمرات",
                "Forum events on 12 and 13 January only\nCairo International Exhibition & Convention Centre",
                KickerAr: "الحضور العادي STANDARD", KickerEn: "General admission · STANDARD", TagAr: "STANDARD", TagEn: "STANDARD"),
            new("جناح المعرض", "Exhibition booth", "مساحة مستقلة 3 × 2 متر يومي 12 و13 يناير\nلقاءات B2B وتغطية إعلامية ودعوة لعشاء العمل",
                "A private 3 × 2 m space on 12 and 13 January\nB2B meetings, media coverage and a business dinner invitation",
                KickerAr: "جناح المعرض BOOTH", KickerEn: "Exhibition booth · BOOTH", TagAr: "BOOTH", TagEn: "BOOTH", Variant: "gold"),
        ];

        /// <summary>The five lists (ContentItemGroups keys at the time of writing) and their rows.</summary>
        public static readonly (string Group, Row[] Rows)[] Lists =
        [
            ("forum_logos", Logos), ("forum_gallery", Gallery), ("forum_videos", Videos), ("forum_tiktok", Tiktok), ("forum_packages", Packages),
        ];

        /// <summary>The new /forum sections and their places among the existing ones (hero 100, stats 110, overview 120,
        /// angel 130, dates 150, exhibit 160, venues 200, faq 210).</summary>
        public static readonly (string Key, int SortOrder)[] Sections =
            [("logos", 105), ("past_editions", 125), ("tiktok", 127), ("packages", 155), ("volunteer", 205)];

        /// <summary>
        /// F19 (Anas): the hero's chips and buttons and the header's links become lists the admin edits, adds to and removes
        /// from (ContentItemGroups.ForumHeroChips, ForumHeroButtons, ForumNavLinks). Up COPIES (INSERT…SELECT) what the old
        /// SiteContents keys hold at migration time — after the text edits, so an admin's own edit is what is copied — each
        /// list only while it has no row. A slot that shows nothing today is not copied: a chip whose Arabic date and place
        /// are both empty, a button whose target is empty, a link whose Arabic label is empty.
        /// </summary>
        public static readonly string[] CopiedLists = ["forum_hero_chips", "forum_hero_buttons", "forum_nav_links"];

        /// <summary>The keys the three lists replace: no longer read nor in the registry (ContentKeys); left in SiteContents
        /// (neither deleted nor copied back: only the text edits above touch two of them, as before).</summary>
        public static readonly string[] RetiredKeys =
        [
            "forum_hero_chip1_date", "forum_hero_chip1_place", "forum_hero_chip2_date", "forum_hero_chip2_place",
            "forum_hero_cta1_label", "forum_hero_cta1_link", "forum_hero_cta2_label", "forum_hero_cta2_link",
            "forum_hero_cta3_label", "forum_hero_cta3_link",
            "forum_nav_label_about", "forum_nav_label_program", "forum_nav_label_exhibit", "forum_nav_label_startups",
            "forum_nav_label_partners", "forum_nav_label_faq",
        ];

        /// <summary>The header's links: anchor, its /forum section (PageSections key), and either the old key whose value is
        /// copied or the texts of a section added by this migration (no key existed for it). Copied in the sections' page
        /// order (PageSections.SortOrder, as the header listed them), sections without a row last in this order.</summary>
        public static readonly (string Anchor, string Section, string Key, string Ar, string En)[] NavLinks =
        [
            ("about", "overview", "forum_nav_label_about", null, null),
            ("editions", "past_editions", null, "النسخ السابقة", "Past editions"),
            ("program", "program", "forum_nav_label_program", null, null),
            ("packages", "packages", null, "الباقات", "Packages"),
            ("exhibit", "exhibit", "forum_nav_label_exhibit", null, null),
            ("startups", "startups", "forum_nav_label_startups", null, null),
            ("partners", "tiers", "forum_nav_label_partners", null, null),
            ("faq", "faq", "forum_nav_label_faq", null, null),
        ];

        /// <summary>A non-empty cell (NULL and '' are empty; SQL Server's = ignores trailing spaces, so blanks are empty too).</summary>
        private static string Set(string cell) => $"ISNULL({cell}, N'') <> N''";

        private static string IfEmpty(string group) => $"IF NOT EXISTS (SELECT 1 FROM ContentItems WHERE [Group] = '{group}')\n";

        /// <summary>The copy statements of Up (run after the text edits). Lengths are cut to the ContentItems columns (the
        /// admin's own limits are shorter, so nothing valid is cut).</summary>
        public static IReadOnlyList<string> CopySql()
        {
            // Chip: the date is the bold line (Text), the place the second line (Kicker); a chip with a place but no
            // Arabic date keeps its place as its text.
            var dated = Set("d.ContentAr");
            var chips = IfEmpty("forum_hero_chips") +
                "INSERT INTO ContentItems ([Group], SortOrder, TextAr, TextEn, KickerAr, KickerEn, IsActive, CreatedAt)\n" +
                $"SELECT 'forum_hero_chips', v.N, LEFT(CASE WHEN {dated} THEN d.ContentAr ELSE p.ContentAr END, 500), " +
                $"LEFT(NULLIF(CASE WHEN {dated} THEN d.ContentEn ELSE p.ContentEn END, N''), 500), " +
                $"LEFT(CASE WHEN {dated} THEN NULLIF(p.ContentAr, N'') END, 200), LEFT(CASE WHEN {dated} THEN NULLIF(p.ContentEn, N'') END, 200), " +
                "1, SYSUTCDATETIME()\nFROM (VALUES (1), (2)) v(N)\n" +
                "LEFT JOIN SiteContents d ON d.SectionKey = CONCAT(N'forum_hero_chip', v.N, N'_date')\n" +
                "LEFT JOIN SiteContents p ON p.SectionKey = CONCAT(N'forum_hero_chip', v.N, N'_place')\n" +
                $"WHERE {dated} OR {Set("p.ContentAr")};";
            // Button: label → Text (may be empty: a site page then shows its title), target → LinkUrl (neutral, in ContentAr).
            var buttons = IfEmpty("forum_hero_buttons") +
                "INSERT INTO ContentItems ([Group], SortOrder, TextAr, TextEn, LinkUrl, IsActive, CreatedAt)\n" +
                "SELECT 'forum_hero_buttons', v.N, LEFT(ISNULL(l.ContentAr, N''), 500), LEFT(NULLIF(l.ContentEn, N''), 500), " +
                "LEFT(LTRIM(RTRIM(u.ContentAr)), 500), 1, SYSUTCDATETIME()\nFROM (VALUES (1), (2), (3)) v(N)\n" +
                "JOIN SiteContents u ON u.SectionKey = CONCAT(N'forum_hero_cta', v.N, N'_link')\n" +
                "LEFT JOIN SiteContents l ON l.SectionKey = CONCAT(N'forum_hero_cta', v.N, N'_label')\n" +
                $"WHERE {Set("u.ContentAr")};";
            var sources = string.Join("\nUNION ALL ", NavLinks.Select((n, i) => n.Key is null
                ? $"SELECT {i + 1}, N'#{n.Anchor}', '{n.Section}', {L(n.Ar)}, {L(n.En)}"
                : $"SELECT {i + 1}, N'#{n.Anchor}', '{n.Section}', c.ContentAr, c.ContentEn FROM SiteContents c WHERE c.SectionKey = {L(n.Key)}"));
            var links = IfEmpty("forum_nav_links") +
                "INSERT INTO ContentItems ([Group], SortOrder, TextAr, TextEn, LinkUrl, IsActive, CreatedAt)\n" +
                "SELECT 'forum_nav_links', ROW_NUMBER() OVER (ORDER BY CASE WHEN s.Id IS NULL THEN 1 ELSE 0 END, s.SortOrder, s.Id, v.O), " +
                "LEFT(v.TA, 500), LEFT(NULLIF(v.TE, N''), 500), v.U, 1, SYSUTCDATETIME()\n" +
                $"FROM (\n{sources}\n) v(O, U, S, TA, TE)\n" +
                "LEFT JOIN PageSections s ON s.PageKey = 'forum' AND s.SectionKey = v.S\n" +
                $"WHERE {Set("v.TA")};";
            return [chips, buttons, links];
        }

        private static string L(string value) => value is null ? "NULL" : "N'" + value.Replace("'", "''") + "'";

        private static string A(string value) => value is null ? "NULL" : "'" + value.Replace("'", "''") + "'";

        private static string Eq(string column, string value) =>
            value is null ? $"{column} IS NULL" : $"{column} {Bin} = {L(value)}";

        /// <summary>The cell still holds what the edit expects (BIN2; a NULL cell counts as empty).</summary>
        private static string Holds(Edit e) => e.Whole
            ? $"ISNULL([{e.Column}], N'') {Bin} = {L(e.Old)}"
            : $"CHARINDEX({L(e.Old)} {Bin}, ISNULL([{e.Column}], N'') {Bin}) > 0 AND CHARINDEX({L(e.New)} {Bin}, ISNULL([{e.Column}], N'') {Bin}) = 0";

        /// <summary>The value the edit gives a cell that held <paramref name="cell"/>.</summary>
        private static string Applied(Edit e, string cell) => e.Whole ? L(e.New) : $"REPLACE({cell} {Bin}, {L(e.Old)}, {L(e.New)})";

        /// <summary>The statements of Up, in order (a re-run is a no-op).</summary>
        public static IReadOnlyList<string> UpSql()
        {
            var sql = new List<string>
            {
                $"IF OBJECT_ID(N'[{LogTable}]') IS NULL CREATE TABLE [{LogTable}] (" +
                "[Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY, [Edit] int NOT NULL, [RowId] int NOT NULL, [OldValue] nvarchar(max) NULL);",
            };
            var keys = string.Join(",\n", NewKeys.Select(r => $"({L(r[0])}, {L(r[1])}, CAST({L(r[2])} AS nvarchar(max)))"));
            sql.Add("INSERT INTO SiteContents (SectionKey, ContentAr, ContentEn, UpdatedAt)\n" +
                    $"SELECT v.K, v.Ar, v.En, SYSUTCDATETIME() FROM (VALUES\n{keys}\n) v(K, Ar, En) " +
                    "WHERE NOT EXISTS (SELECT 1 FROM SiteContents s WHERE s.SectionKey = v.K);");
            foreach (var (group, rows) in Lists)
            {
                var values = string.Join(",\n", rows.Select((r, i) =>
                    $"({i + 1}, {L(r.TextAr)}, CAST({L(r.TextEn)} AS nvarchar(1000)), CAST({L(r.DescriptionAr)} AS nvarchar(max)), " +
                    $"CAST({L(r.DescriptionEn)} AS nvarchar(max)), CAST({L(r.KickerAr)} AS nvarchar(200)), CAST({L(r.KickerEn)} AS nvarchar(200)), " +
                    $"CAST({L(r.TagAr)} AS nvarchar(100)), CAST({L(r.TagEn)} AS nvarchar(100)), CAST({L(r.LinkUrl)} AS nvarchar(500)), " +
                    $"CAST({A(r.ImagePath)} AS varchar(200)), CAST({A(r.Variant)} AS varchar(10)))"));
                sql.Add($"IF NOT EXISTS (SELECT 1 FROM ContentItems WHERE [Group] = '{group}')\n" +
                        "INSERT INTO ContentItems ([Group], SortOrder, TextAr, TextEn, DescriptionAr, DescriptionEn, KickerAr, KickerEn, TagAr, TagEn, " +
                        "LinkUrl, ImagePath, Variant, IsActive, CreatedAt)\n" +
                        $"SELECT '{group}', v.S, v.TA, v.TE, v.DA, v.DE, v.KA, v.KE, v.GA, v.GE, v.U, v.P, v.V, 1, SYSUTCDATETIME() FROM (VALUES\n{values}\n) " +
                        "v(S, TA, TE, DA, DE, KA, KE, GA, GE, U, P, V);");
            }
            foreach (var (key, order) in Sections)
                sql.Add("INSERT INTO PageSections (PageKey, SectionKey, IsVisible, SortOrder, UpdatedAt) " +
                        $"SELECT 'forum', '{key}', 1, {order}, SYSUTCDATETIME() " +
                        $"WHERE NOT EXISTS (SELECT 1 FROM PageSections WHERE PageKey = 'forum' AND SectionKey = '{key}');");
            for (var i = 0; i < Edits.Length; i++)
            {
                var e = Edits[i];
                var where = $"{e.Filter} AND {Holds(e)}";
                sql.Add($"INSERT INTO [{LogTable}] ([Edit], [RowId], [OldValue]) SELECT {i}, Id, [{e.Column}] FROM {e.Table} WHERE {where};");
                sql.Add($"UPDATE {e.Table} SET [{e.Column}] = {Applied(e, $"[{e.Column}]")} WHERE {where};");
            }
            sql.AddRange(CopySql());
            return sql;
        }

        /// <summary>The statements of Down, in order.</summary>
        public static IReadOnlyList<string> DownSql()
        {
            var sql = new List<string>();
            for (var i = Edits.Length - 1; i >= 0; i--)
            {
                var e = Edits[i];
                sql.Add($"UPDATE t SET t.[{e.Column}] = l.[OldValue] FROM {e.Table} t JOIN [{LogTable}] l ON l.[Edit] = {i} AND l.[RowId] = t.Id " +
                        $"WHERE t.[{e.Column}] {Bin} = {Applied(e, "l.[OldValue]")};");
            }
            var groups = string.Join(", ", Lists.Select(x => x.Group).Concat(CopiedLists).Select(g => $"'{g}'"));
            sql.Add($"DELETE FROM ContentItems WHERE [Group] IN ({groups});");
            var sections = string.Join(", ", Sections.Select(x => $"'{x.Key}'"));
            sql.Add($"DELETE FROM PageSections WHERE PageKey = 'forum' AND SectionKey IN ({sections});");
            foreach (var r in NewKeys)
                sql.Add($"DELETE FROM SiteContents WHERE SectionKey = {L(r[0])} AND {Eq("ContentAr", r[1])} AND {Eq("ContentEn", r[2])};");
            sql.Add($"DROP TABLE [{LogTable}];");
            return sql;
        }
    }
}
