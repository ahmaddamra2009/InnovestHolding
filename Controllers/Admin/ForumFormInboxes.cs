using System.Linq.Expressions;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;
using FF = InnovestHolding.Infrastructure.Localization.MessageKeys.ForumForms;

namespace InnovestHolding.Controllers.Admin;

// F13b — the five forum register forms' own admin screens (/Admin/ForumAttend, F19 /Admin/ForumPackage, /Admin/ForumExhibit,
// /Admin/ForumPartner, /Admin/ForumStartup). Each reads ONLY its own table (FormInboxController.Set). Titles: Infrastructure/Leads/FormInboxes.
// Field labels are the public form's own resx labels (the admin runs in Arabic), so the two never drift; the detail
// fields and the CSV columns follow the form's field order.

/// <summary>«تسجيل حضور المنتدى» — ForumAttendRegistrations.</summary>
public sealed class ForumAttendController(AppDbContext db) : FormInboxController<ForumAttendRegistration>(db)
{
    protected override DbSet<ForumAttendRegistration> Set => Db.ForumAttendRegistrations;
    protected override string CsvPrefix => "forum-attend";
    protected override Expression<Func<ForumAttendRegistration, string>> Summary => r =>
        r.Role == "" ? r.Days : r.Days == "" ? r.Role : r.Role + " · " + r.Days;
    protected override string NameLabel => L(FF.AttendName);

    protected override IReadOnlyList<LeadField> OwnFields(ForumAttendRegistration r) =>
    [
        new(L(FF.AttendOrganization), r.Organization, false), new(L(FF.JobTitle), r.JobTitle, false), new(L(FF.Role), r.Role, false),
        new(L(FF.Country), r.Country, false), new(L(FF.Days), r.Days, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumAttendRegistration, string?> Value)> OwnCsv =>
    [
        (MessageKeys.Admin.CsvOrganization, r => r.Organization), (MessageKeys.Admin.CsvJobTitle, r => r.JobTitle), (MessageKeys.Admin.CsvRole, r => r.Role),
        (MessageKeys.Admin.CsvCountry, r => r.Country), (MessageKeys.Admin.CsvDays, r => r.Days),
    ];
}

/// <summary>«طلبات أسعار الباقات (المنتدى)» — ForumPackageRequests (F19).</summary>
public sealed class ForumPackageController(AppDbContext db) : FormInboxController<ForumPackageRequest>(db)
{
    protected override DbSet<ForumPackageRequest> Set => Db.ForumPackageRequests;
    protected override string CsvPrefix => "forum-package";
    protected override Expression<Func<ForumPackageRequest, string>> Summary => r =>
        // Only the non-empty parts (Package is "" when every package was switched off; Organization is optional).
        r.Organization == null || r.Organization == "" ? r.Package
            : r.Package == "" ? r.Organization : r.Package + " · " + r.Organization;
    protected override string NameLabel => L(FF.AttendName);

    protected override IReadOnlyList<LeadField> OwnFields(ForumPackageRequest r) =>
    [
        new(L(FF.Package), r.Package, false), new(L(FF.AttendOrganization), r.Organization, false), new(L(FF.Country), r.Country, false),
        new(L(FF.PackageNotes), r.Notes, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumPackageRequest, string?> Value)> OwnCsv =>
    [
        (MessageKeys.Admin.CsvPackage, r => r.Package), (MessageKeys.Admin.CsvOrganization, r => r.Organization),
        (MessageKeys.Admin.CsvCountry, r => r.Country), (MessageKeys.Admin.CsvNotes, r => r.Notes),
    ];
}

/// <summary>«حجز أجنحة المعرض» — ForumExhibitBookings.</summary>
public sealed class ForumExhibitController(AppDbContext db) : FormInboxController<ForumExhibitBooking>(db)
{
    protected override DbSet<ForumExhibitBooking> Set => Db.ForumExhibitBookings;
    protected override string CsvPrefix => "forum-exhibit";
    protected override Expression<Func<ForumExhibitBooking, string>> Summary => r =>
        r.BoothType == "" ? r.Organization : r.Organization + " · " + r.BoothType;
    protected override string NameLabel => L(FF.ContactName);

    protected override IReadOnlyList<LeadField> OwnFields(ForumExhibitBooking r) =>
    [
        new(L(FF.ExhibitOrganization), r.Organization, false), new(L(FF.Sector), r.Sector, false), new(L(FF.BoothType), r.BoothType, false),
        new(L(FF.Notes), r.Notes, false),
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
    protected override string NameLabel => L(FF.PartnerName);

    protected override IReadOnlyList<LeadField> OwnFields(ForumPartnerRequest r) =>
    [
        new(L(FF.PartnerOrganization), r.Organization, false), new(L(FF.PartnershipType), r.PartnershipType, false), new(L(FF.JobTitle), r.JobTitle, false),
        new(L(FF.Goals), r.Goals, false),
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
    protected override string NameLabel => L(FF.FounderName);

    protected override IReadOnlyList<LeadField> OwnFields(ForumStartupApplication r) =>
    [
        new(L(FF.StartupName), r.StartupName, false), new(L(FF.Sector), r.Sector, false), new(L(FF.Stage), r.Stage, false),
        new(L(FF.Website), r.WebsiteUrl, true), new(L(FF.Country), r.Country, false), new(L(FF.Pitch), r.Pitch, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumStartupApplication, string?> Value)> OwnCsv =>
    [
        (MessageKeys.Admin.CsvStartupName, r => r.StartupName), (MessageKeys.Admin.CsvSector, r => r.Sector), (MessageKeys.Admin.CsvStage, r => r.Stage),
        (MessageKeys.Admin.CsvWebsite, r => r.WebsiteUrl), (MessageKeys.Admin.CsvCountry, r => r.Country), (MessageKeys.Admin.CsvPitch, r => r.Pitch),
    ];
}
