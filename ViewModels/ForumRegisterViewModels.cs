using InnovestHolding.Infrastructure.Localization;

namespace InnovestHolding.ViewModels;

// F13b — the forum landing's register section (F13b-CONTRACT.md §3): built by SiteViews.ForumRegister from the snapshot,
// already resolved for the page language. Rendered by Views/Shared/Blocks/_LandingRegister.cshtml.

/// <summary>
/// <c>section#register</c>: the heading, the tablist's accessible name, the tabs switched ON (attend, package, exhibit,
/// partner, startup order; never empty — with no tab on the block is null) and the address for the network-error message.
/// </summary>
/// <param name="ContactEmail">forum_contact_email when valid, else the site's contact_email, else null.</param>
public sealed record ForumRegisterBlock(LandingHeadVm Head, LText TablistLabel, IReadOnlyList<ForumTabVm> Tabs, string? ContactEmail)
    : BlockVm, ILandingSection
{
    public string Anchor => "register";
}

/// <param name="Key">attend | package | exhibit | partner | startup (ids tab-{Key}, panel-{Key}, anchor register-{Key}).</param>
/// <param name="Foot">The line beside the submit button; empty = none.</param>
/// <param name="Closed">F19: the tab's form has closed (its closing moment has passed): this sentence is shown instead of the
/// heading, intro and form; null while it is open.</param>
public sealed record ForumTabVm(string Key, LText Label, LText Title, LText Intro, LText Foot, ForumFormVm Form, LText? Closed = null);

/// <summary>A forum register form: where it posts (page language), its id prefix, consent and submit texts (+ the inherited
/// privacy link of <see cref="LeadFormVm"/>).</summary>
public abstract record ForumFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel)
    : LeadFormVm(Action, IdPrefix, Consent, SubmitLabel, null)
{
    /// <summary>F19: the admin's field labels in the page language by input name (Forms.ForumFieldLabels.Custom); a field
    /// not listed shows its resx label.</summary>
    public IReadOnlyDictionary<string, string> Labels { get; init; } = new Dictionary<string, string>();

    /// <summary>F19: the examples inside the phone and website fields (the register card's keys; empty there = "+20", "https://").</summary>
    public string PhonePlaceholder { get; init; } = "+20";

    public string UrlPlaceholder { get; init; } = "https://";
}

public sealed record ForumAttendFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> Roles, IReadOnlyList<ChoiceVm> Days) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);

public sealed record ForumExhibitFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> Sectors, IReadOnlyList<ChoiceVm> BoothTypes) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);

public sealed record ForumPartnerFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> PartnershipTypes) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);

/// <summary>F19 «اطلب سعر الباقة»: the packages of the packages section (their form name), the first select.</summary>
public sealed record ForumPackageFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> Packages) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);

public sealed record ForumStartupFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> Sectors, IReadOnlyList<ChoiceVm> Stages) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);
