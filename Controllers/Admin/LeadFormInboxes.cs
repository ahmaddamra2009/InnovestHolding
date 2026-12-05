using System.Globalization;
using System.Linq.Expressions;
using InnovestHolding.Data;
using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;
using A = InnovestHolding.Infrastructure.Localization.MessageKeys.Admin;
using F = InnovestHolding.Infrastructure.Localization.MessageKeys.Fields;
using FF = InnovestHolding.Infrastructure.Localization.MessageKeys.ForumForms;
using U = InnovestHolding.Infrastructure.Localization.MessageKeys.Ui;

namespace InnovestHolding.Controllers.Admin;

// F14 — the older public forms' own admin screens (Anas, 2026-12-05: every form has its own table and its own screen,
// nothing shared). Each reads ONLY its own table (FormInboxController.Set) and exports only that table with its own
// columns. Titles and the pre-F14 /Admin/Leads?type=… keys that redirect here: Infrastructure/Leads/FormInboxes. Labels
// are the public forms' own resx labels (as ForumFormInboxes.cs does), so the screen and the form never drift; the id rows
// use the CSV headers' resx keys.

/// <summary>«تسجيل سريع (الرئيسية)» — Registrations (the home page's register section; no consent box).</summary>
public sealed class QuickRegistrationsController(AppDbContext db) : FormInboxController<Registration>(db)
{
    protected override DbSet<Registration> Set => Db.Registrations;
    protected override string CsvPrefix => "quick-registrations";
    protected override Expression<Func<Registration, string>> Summary => r => r.Interest;
    protected override string NameLabel => L(F.FullName);

    protected override IReadOnlyList<LeadField> OwnFields(Registration r) => [new(L(F.Interest), r.Interest, false)];

    protected override IReadOnlyList<(string HeaderKey, Func<Registration, string?> Value)> OwnCsv => [(A.CsvInterest, r => r.Interest)];
}

/// <summary>«تسجيل في المنتدى» — ForumRegistrations (/forum/registration).</summary>
public sealed class ForumRegistrationsController(AppDbContext db) : FormInboxController<ForumRegistration>(db)
{
    protected override DbSet<ForumRegistration> Set => Db.ForumRegistrations;
    protected override string CsvPrefix => "forum-registrations";
    protected override Expression<Func<ForumRegistration, string>> Summary => r => r.EventTitle ?? r.Organization ?? r.Interest;
    protected override string NameLabel => L(F.FullName);

    protected override IReadOnlyList<LeadField> OwnFields(ForumRegistration r) =>
    [
        new(L(F.Organization), r.Organization, false), new(L(F.JobTitle), r.JobTitle, false), new(L(F.Country), r.Country, false),
        new(L(F.Interest), r.Interest, false), new(L(F.Event), r.EventTitle ?? L(U.FormEventAny), false),
        new(L(A.CsvEventId), ReferenceText(r.EventId, r.EventTitle), true),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumRegistration, string?> Value)> OwnCsv =>
    [
        (A.CsvOrganization, r => r.Organization), (A.CsvJobTitle, r => r.JobTitle), (A.CsvCountry, r => r.Country),
        (A.CsvInterest, r => r.Interest), (A.CsvEvent, r => r.EventTitle), (A.CsvEventId, r => Id(r.EventId)),
    ];

    private static string? Id(int? id) => id?.ToString(CultureInfo.InvariantCulture);
}

/// <summary>«انضمام — مستثمر» — NetworkApplications (the investor side of «Join the Network»).</summary>
public sealed class InvestorApplicationsController(AppDbContext db) : FormInboxController<NetworkApplication>(db)
{
    protected override DbSet<NetworkApplication> Set => Db.NetworkApplications;
    protected override string CsvPrefix => "investor-applications";
    protected override Expression<Func<NetworkApplication, string>> Summary => a => a.Organization ?? a.InvestorType ?? "";
    protected override string NameLabel => L(F.FullName);

    protected override IReadOnlyList<LeadField> OwnFields(NetworkApplication a) =>
    [
        new(L(F.Country), a.Country, false), new(L(F.Organization), a.Organization, false), new(L(F.InvestorType), a.InvestorType, false),
        new(L(F.TicketSize), a.TicketSize, false), new(L(F.Sectors), a.Sectors, false),
        new(L(F.LinkedInUrl), a.LinkedInUrl, true), new(L(F.Message), a.Message, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<NetworkApplication, string?> Value)> OwnCsv =>
    [
        (A.CsvCountry, a => a.Country), (A.CsvOrganization, a => a.Organization), (A.CsvInvestorType, a => a.InvestorType),
        (A.CsvTicketSize, a => a.TicketSize), (A.CsvSectors, a => a.Sectors), (A.CsvLinkedIn, a => a.LinkedInUrl),
        (A.CsvMessage, a => a.Message),
    ];
}

/// <summary>«انضمام — شركة ناشئة» — StartupApplications (the startup side of «Join the Network»).</summary>
public sealed class StartupApplicationsController(AppDbContext db) : FormInboxController<StartupApplication>(db)
{
    protected override DbSet<StartupApplication> Set => Db.StartupApplications;
    protected override string CsvPrefix => "startup-applications";
    protected override Expression<Func<StartupApplication, string>> Summary => a => a.StartupName ?? "";
    protected override string NameLabel => L(FF.FounderName);

    protected override IReadOnlyList<LeadField> OwnFields(StartupApplication a) =>
    [
        new(L(F.Country), a.Country, false), new(L(F.StartupName), a.StartupName, false), new(L(F.Sector), a.Sector, false),
        new(L(F.Stage), a.Stage, false), new(L(F.FundingSought), a.FundingSought, false),
        new(L(F.WebsiteUrl), a.WebsiteUrl, true), new(L(F.Pitch), a.Pitch, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<StartupApplication, string?> Value)> OwnCsv =>
    [
        (A.CsvCountry, a => a.Country), (A.CsvStartupName, a => a.StartupName), (A.CsvSector, a => a.Sector),
        (A.CsvStage, a => a.Stage), (A.CsvFundingSought, a => a.FundingSought), (A.CsvWebsite, a => a.WebsiteUrl),
        (A.CsvPitch, a => a.Pitch),
    ];
}

/// <summary>«استفسار رعاية — البرنامج التلفزيوني» — SponsorshipEnquiries (the TV unit).</summary>
public sealed class TvSponsorshipController(AppDbContext db) : FormInboxController<SponsorshipEnquiry>(db)
{
    protected override DbSet<SponsorshipEnquiry> Set => Db.SponsorshipEnquiries;
    protected override string CsvPrefix => "tv-sponsorship";
    protected override Expression<Func<SponsorshipEnquiry, string>> Summary => s => s.CompanyName;
    protected override string NameLabel => L(U.FormContactName);
    protected override string NameProperty => nameof(SponsorshipEnquiry.ContactName);

    protected override IReadOnlyList<LeadField> OwnFields(SponsorshipEnquiry s) =>
    [
        new(L(F.CompanyName), s.CompanyName, false), new(L(F.Package), s.PackageTitle, false),
        new(L(A.CsvPackageId), ReferenceText(s.PackageId, s.PackageTitle), true), new(L(F.Message), s.Message, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<SponsorshipEnquiry, string?> Value)> OwnCsv =>
    [
        (A.CsvCompany, s => s.CompanyName), (A.CsvPackage, s => s.PackageTitle),
        (A.CsvPackageId, s => s.PackageId?.ToString(CultureInfo.InvariantCulture)), (A.CsvMessage, s => s.Message),
    ];
}

/// <summary>«استفسار رعاية — المنتدى» — ForumSponsorshipEnquiries (the Forum unit).</summary>
public sealed class ForumSponsorshipController(AppDbContext db) : FormInboxController<ForumSponsorshipEnquiry>(db)
{
    protected override DbSet<ForumSponsorshipEnquiry> Set => Db.ForumSponsorshipEnquiries;
    protected override string CsvPrefix => "forum-sponsorship";
    protected override Expression<Func<ForumSponsorshipEnquiry, string>> Summary => s => s.CompanyName;
    protected override string NameLabel => L(U.FormContactName);
    protected override string NameProperty => nameof(ForumSponsorshipEnquiry.ContactName);

    protected override IReadOnlyList<LeadField> OwnFields(ForumSponsorshipEnquiry s) =>
    [
        new(L(F.CompanyName), s.CompanyName, false), new(L(F.Package), s.PackageTitle, false),
        new(L(A.CsvPackageId), ReferenceText(s.PackageId, s.PackageTitle), true), new(L(F.Message), s.Message, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<ForumSponsorshipEnquiry, string?> Value)> OwnCsv =>
    [
        (A.CsvCompany, s => s.CompanyName), (A.CsvPackage, s => s.PackageTitle),
        (A.CsvPackageId, s => s.PackageId?.ToString(CultureInfo.InvariantCulture)), (A.CsvMessage, s => s.Message),
    ];
}

/// <summary>«اهتمام بالفرص» — OpportunityInterests.</summary>
public sealed class OpportunityInterestsController(AppDbContext db) : FormInboxController<OpportunityInterest>(db)
{
    protected override DbSet<OpportunityInterest> Set => Db.OpportunityInterests;
    protected override string CsvPrefix => "opportunity-interests";
    protected override Expression<Func<OpportunityInterest, string>> Summary => i => i.OpportunityTitle ?? "";
    protected override string NameLabel => L(F.FullName);

    protected override IReadOnlyList<LeadField> OwnFields(OpportunityInterest i) =>
    [
        new(L(F.Opportunity), i.OpportunityTitle ?? L(U.FormOpportunityAny), false),
        new(L(A.CsvOpportunityId), ReferenceText(i.OpportunityId, i.OpportunityTitle), true), new(L(F.Message), i.Message, false),
    ];

    protected override IReadOnlyList<(string HeaderKey, Func<OpportunityInterest, string?> Value)> OwnCsv =>
    [
        (A.CsvOpportunity, i => i.OpportunityTitle),
        (A.CsvOpportunityId, i => i.OpportunityId?.ToString(CultureInfo.InvariantCulture)), (A.CsvMessage, i => i.Message),
    ];
}
