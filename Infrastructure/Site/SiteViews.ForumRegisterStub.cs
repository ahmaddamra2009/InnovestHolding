using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.ViewModels;

namespace InnovestHolding.Infrastructure.Site;

// ════════════════════════════════════════════════════════════════════════════════════════════════════════════════════
// STUB (Dev B, worktree f13b-ui) — builds a ForumRegisterBlock with the UX-SPEC §7 seed texts so the register section can
// be rendered and browsed before Dev A's content keys, option groups, migration and endpoints exist. The option ids are
// fake (1…n); posting reaches no endpoint here (404 → the form's send-error message).
// AT MERGE: delete this file, the ("register", …) STUB line in SiteViews.Landing.cs and the "register" STUB line in
// PageSectionRegistry.cs — Dev A's SiteViews.ForumRegister(...) and registry row replace them.
// ════════════════════════════════════════════════════════════════════════════════════════════════════════════════════
public sealed partial class SiteViews
{
    private LText Stub(string ar, string en) => P(ar, en);

    private static IReadOnlyList<ChoiceVm> StubChoices(SiteViews v, params (string Ar, string En)[] items) =>
        items.Select((x, i) => new ChoiceVm(i + 1, v.P(x.Ar, x.En))).ToList();

    public ForumRegisterBlock ForumRegisterStub()
    {
        T Priv<T>(T f) where T : LeadFormVm => f with { Privacy = PrivacyLink(), PrivacyTitle = Title(PageKeys.Privacy) };
        var forumEmail = Stored(ContentKeys.Landing.ContactEmail);
        var email = ContactFormats.IsEmail(forumEmail) ? forumEmail
            : ContactFormats.IsEmail(Stored("contact_email")) ? Stored("contact_email") : null;

        var attend = Priv(new ForumAttendFormVm(CultureUrls.Form("forum-attend", English), "fa",
            Stub("أوافق على تواصل فريق المنتدى معي بخصوص التسجيل والتحديثات. {privacy}", "I agree to the forum team contacting me about my registration and updates. {privacy}"),
            Stub("أرسل التسجيل", "Submit registration"),
            StubChoices(this, ("رائد أعمال", "Entrepreneur"), ("مستثمر", "Investor"), ("جهة حكومية", "Government entity"),
                ("شركة / مؤسسة", "Company / organisation"), ("أكاديمي / طالب", "Academic / student"), ("إعلام", "Media"), ("أخرى", "Other")),
            StubChoices(this, ("12 و13 يناير (قاعة نفرتيتي)", "12 and 13 January (Nefertiti Hall)"), ("12 يناير فقط", "12 January only"),
                ("13 يناير فقط", "13 January only"), ("طلب دعوة ليوم 11 يناير (الجامعة العربية)", "Request an invitation for 11 January (Arab League)"))));
        var exhibit = Priv(new ForumExhibitFormVm(CultureUrls.Form("forum-exhibit", English), "fe",
            Stub("أوافق على تواصل فريق المنتدى معي لإرسال عرض الأجنحة.", "I agree to the forum team contacting me to send the booth offer."),
            Stub("اطلب عرض الأجنحة", "Request the booth offer"),
            StubChoices(this, ("تكنولوجيا مالية وبنوك", "Fintech and banking"), ("اتصالات وتكنولوجيا", "Telecom and technology"),
                ("طاقة واقتصاد أخضر", "Energy and green economy"), ("صحة", "Health"), ("تعليم وحاضنات أعمال", "Education and incubators"),
                ("عقارات ومقاولات", "Real estate and construction"), ("استشارات وخدمات", "Consulting and services"), ("أخرى", "Other")),
            StubChoices(this, ("جناح عارض (شركة / مؤسسة)", "Exhibitor booth (company / organisation)"), ("جناح شركة ناشئة", "Startup booth"),
                ("أحتاج استشارة لاختيار الجناح", "I need advice choosing a booth"))));
        var partner = Priv(new ForumPartnerFormVm(CultureUrls.Form("forum-partner", English), "fp",
            Stub("أوافق على تواصل فريق المنتدى معي.", "I agree to the forum team contacting me."),
            Stub("اطلب ملف الرعاية", "Request the sponsorship pack"),
            StubChoices(this, ("شريك استراتيجي", "Strategic partner"), ("شريك ذهبي", "Gold partner"), ("شريك فضي", "Silver partner"),
                ("شريك إعلامي", "Media partner"), ("شراكة عينية (ضيافة / خدمات)", "In-kind partner (hospitality / services)"), ("لم نحدد بعد", "Not decided yet"))));
        var startup = Priv(new ForumStartupFormVm(CultureUrls.Form("forum-startup", English), "fs",
            Stub("أوافق على شروط المسابقة وتواصل فريق المنتدى معي.", "I accept the competition terms and agree to the forum team contacting me."),
            Stub("أرسل طلب التقديم", "Submit application"),
            StubChoices(this, ("تكنولوجيا مالية", "Fintech"), ("ذكاء اصطناعي", "Artificial intelligence"), ("صحة", "Health"), ("تعليم", "Education"),
                ("اقتصاد أخضر وطاقة", "Green economy and energy"), ("تجارة إلكترونية", "E-commerce"), ("زراعة وغذاء", "Agriculture and food"), ("أخرى", "Other")),
            StubChoices(this, ("فكرة / نموذج أولي", "Idea / prototype"), ("منتج في السوق", "Product on the market"),
                ("إيرادات منتظمة", "Regular revenue"), ("جولة تمويل سابقة", "Previous funding round"))));

        return new ForumRegisterBlock(
            new LandingHeadVm(Stub("التسجيل", "Registration"), Stub("اختر طريقة {مشاركتك}", "Choose how you'll {take part}"),
                Stub("سجّل بياناتك وسيتواصل معك فريق المنتدى لتأكيد التسجيل.", "Submit your details and the forum team will contact you to confirm your registration.")),
            Stub("نوع التسجيل", "Registration type"),
            [
                new("attend", Stub("الحضور", "Attend"), Stub("سجّل حضورك", "Register to attend"),
                    Stub("التسجيل المسبق ليومي 12 و13 يناير في قاعة نفرتيتي. حضور يوم 11 يناير في الجامعة العربية بالدعوة، ويمكنك طلب دعوة من هنا.",
                        "Advance registration for 12 and 13 January in Nefertiti Hall. Attendance on 11 January at the Arab League is by invitation; you can request an invitation here."),
                    LText.Empty, attend),
                new("exhibit", Stub("المعرض", "Exhibit"), Stub("احجز جناحك في المعرض", "Book your exhibition booth"),
                    Stub("المعرض يومي 12 و13 يناير في قاعة نفرتيتي. خصم 20% للحجز حتى 14 ديسمبر، وآخر موعد للحجز 31 ديسمبر.",
                        "The exhibition runs on 12 and 13 January in Nefertiti Hall. Book by 14 December for a 20% discount; the final booking deadline is 31 December."),
                    Stub("سنرسل لك المخطط والأسعار خلال يومي عمل", "We'll send you the floor plan and prices within two working days"), exhibit),
                new("partner", Stub("الشراكات", "Partner"), Stub("كن شريكاً أو راعياً", "Become a partner or sponsor"),
                    Stub("اطلب ملف الرعاية، وسيرتب فريقنا اجتماعاً لعرض الباقات القطاعية المناسبة لأهدافكم.",
                        "Request the sponsorship pack and our team will arrange a meeting to present the sector packages that fit your goals."),
                    LText.Empty, partner),
                new("startup", Stub("الشركات الناشئة", "Startups"), Stub("قدّم شركتك الناشئة", "Apply with your startup"),
                    Stub("التقديم في المسابقة من 4 إلى 17 ديسمبر 2026. تتأهل 50 شركة للمعرض، والنهائي أمام شبكة الملائكة العرب يوم 13 يناير.",
                        "Competition applications run from 4 to 17 December 2026. Fifty companies qualify for the exhibition, and the final is before the Arab Angel Investors Network on 13 January."),
                    LText.Empty, startup),
            ],
            email);
    }
}
