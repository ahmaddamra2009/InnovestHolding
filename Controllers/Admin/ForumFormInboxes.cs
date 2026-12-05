using System.Linq.Expressions;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Controllers.Admin;

// F13b — the four forum register forms' own admin screens (/Admin/ForumAttend, /Admin/ForumExhibit, /Admin/ForumPartner,
// /Admin/ForumStartup). Each reads ONLY its own table (FormInboxController.Set). Titles: Infrastructure/Leads/ForumInboxes.

/// <summary>«تسجيل حضور المنتدى» — ForumAttendRegistrations.</summary>
public sealed class ForumAttendController(AppDbContext db) : FormInboxController<ForumAttendRegistration>(db)
{
    protected override DbSet<ForumAttendRegistration> Set => Db.ForumAttendRegistrations;
    protected override string CsvPrefix => "forum-attend";
    protected override Expression<Func<ForumAttendRegistration, string>> Summary => r =>
        r.Role == "" ? r.Days : r.Days == "" ? r.Role : r.Role + " · " + r.Days;
    protected override string NameLabel => "الاسم بالكامل";

    protected override IReadOnlyList<LeadField> OwnFields(ForumAttendRegistration r) =>
    [
        new("الجهة / الشركة", r.Organization, false), new("المسمى الوظيفي", r.JobTitle, false), new("الصفة", r.Role, false),
        new("الدولة", r.Country, false), new("الأيام", r.Days, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumAttendRegistration, string?> Value)> OwnCsv =>
    [
        (MessageKeys.Admin.CsvOrganization, r => r.Organization), (MessageKeys.Admin.CsvJobTitle, r => r.JobTitle), (MessageKeys.Admin.CsvRole, r => r.Role),
        (MessageKeys.Admin.CsvDays, r => r.Days), (MessageKeys.Admin.CsvCountry, r => r.Country),
    ];
}

/// <summary>«حجز أجنحة المعرض» — ForumExhibitBookings.</summary>
public sealed class ForumExhibitController(AppDbContext db) : FormInboxController<ForumExhibitBooking>(db)
{
    protected override DbSet<ForumExhibitBooking> Set => Db.ForumExhibitBookings;
    protected override string CsvPrefix => "forum-exhibit";
    protected override Expression<Func<ForumExhibitBooking, string>> Summary => r =>
        r.BoothType == "" ? r.Organization : r.Organization + " · " + r.BoothType;
    protected override string NameLabel => "اسم مسؤول التواصل";

    protected override IReadOnlyList<LeadField> OwnFields(ForumExhibitBooking r) =>
    [
        new("اسم الشركة / الجهة", r.Organization, false), new("القطاع", r.Sector, false), new("نوع الجناح", r.BoothType, false),
        new("ملاحظات", r.Notes, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumExhibitBooking, string?> Value)> OwnCsv =>
    [
        (MessageKeys.Admin.CsvOrganization, r => r.Organization), (MessageKeys.Admin.CsvSector, r => r.Sector), (MessageKeys.Admin.CsvBoothType, r => r.BoothType),
        (MessageKeys.Admin.CsvNotes, r => r.Notes),
    ];
}

/// <summary>«طلبات الشراكة والرعاية (المنتدى)» — ForumPartnerRequests.</summary>
public sealed class ForumPartnerController(AppDbContext db) : FormInboxController<ForumPartnerRequest>(db)
{
    protected override DbSet<ForumPartnerRequest> Set => Db.ForumPartnerRequests;
    protected override string CsvPrefix => "forum-partner";
    protected override Expression<Func<ForumPartnerRequest, string>> Summary => r =>
        r.PartnershipType == "" ? r.Organization : r.Organization + " · " + r.PartnershipType;

    protected override IReadOnlyList<LeadField> OwnFields(ForumPartnerRequest r) =>
    [
        new("اسم الجهة", r.Organization, false), new("نوع الشراكة", r.PartnershipType, false), new("المسمى الوظيفي", r.JobTitle, false),
        new("ما الذي يودون تحقيقه من الشراكة", r.Goals, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumPartnerRequest, string?> Value)> OwnCsv =>
    [
        (MessageKeys.Admin.CsvOrganization, r => r.Organization), (MessageKeys.Admin.CsvPartnershipType, r => r.PartnershipType), (MessageKeys.Admin.CsvJobTitle, r => r.JobTitle),
        (MessageKeys.Admin.CsvGoals, r => r.Goals),
    ];
}

/// <summary>«طلبات مسابقة الشركات الناشئة» — ForumStartupApplications.</summary>
public sealed class ForumStartupController(AppDbContext db) : FormInboxController<ForumStartupApplication>(db)
{
    protected override DbSet<ForumStartupApplication> Set => Db.ForumStartupApplications;
    protected override string CsvPrefix => "forum-startup";
    protected override Expression<Func<ForumStartupApplication, string>> Summary => r =>
        r.Stage == "" ? r.StartupName : r.StartupName + " · " + r.Stage;
    protected override string NameLabel => "اسم المؤسس";

    protected override IReadOnlyList<LeadField> OwnFields(ForumStartupApplication r) =>
    [
        new("اسم الشركة الناشئة", r.StartupName, false), new("القطاع", r.Sector, false), new("المرحلة", r.Stage, false),
        new("الموقع أو رابط العرض التقديمي", r.WebsiteUrl, true), new("الدولة", r.Country, false), new("نبذة عن المشروع", r.Pitch, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumStartupApplication, string?> Value)> OwnCsv =>
    [
        (MessageKeys.Admin.CsvStartupName, r => r.StartupName), (MessageKeys.Admin.CsvSector, r => r.Sector), (MessageKeys.Admin.CsvStage, r => r.Stage),
        (MessageKeys.Admin.CsvWebsite, r => r.WebsiteUrl), (MessageKeys.Admin.CsvCountry, r => r.Country), (MessageKeys.Admin.CsvPitch, r => r.Pitch),
    ];
}
