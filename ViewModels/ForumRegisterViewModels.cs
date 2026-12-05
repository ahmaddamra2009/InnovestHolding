using InnovestHolding.Infrastructure.Localization;

namespace InnovestHolding.ViewModels;

// F13b — the forum landing's register section (F13b-CONTRACT.md §3): built by SiteViews.ForumRegister from the snapshot,
// already resolved for the page language. Rendered by Views/Shared/Blocks/_LandingRegister.cshtml (Dev B).

/// <summary>
/// <c>section#register</c>: the heading, the tablist's accessible name, the tabs switched ON (attend, exhibit, partner,
/// startup order; never empty — with no tab on the block is null) and the address for the network-error message.
/// </summary>
/// <param name="ContactEmail">forum_contact_email when valid, else the site's contact_email, else null.</param>
public sealed record ForumRegisterBlock(LandingHeadVm Head, LText TablistLabel, IReadOnlyList<ForumTabVm> Tabs, string? ContactEmail)
    : BlockVm, ILandingSection
{
    public string Anchor => "register";
    public LText NavLabel => LText.Empty;
}

/// <param name="Key">attend | exhibit | partner | startup (ids tab-{Key}, panel-{Key}, anchor register-{Key}).</param>
/// <param name="Foot">The line beside the submit button; empty = none.</param>
public sealed record ForumTabVm(string Key, LText Label, LText Title, LText Intro, LText Foot, ForumFormVm Form);

/// <summary>A forum register form: where it posts (page language), its id prefix, consent and submit texts (+ the inherited
/// privacy link of <see cref="LeadFormVm"/>).</summary>
public abstract record ForumFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel)
    : LeadFormVm(Action, IdPrefix, Consent, SubmitLabel, null);

public sealed record ForumAttendFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> Roles, IReadOnlyList<ChoiceVm> Days) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);

public sealed record ForumExhibitFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> Sectors, IReadOnlyList<ChoiceVm> BoothTypes) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);

public sealed record ForumPartnerFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> PartnershipTypes) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);

public sealed record ForumStartupFormVm(string Action, string IdPrefix, LText Consent, LText SubmitLabel,
    IReadOnlyList<ChoiceVm> Sectors, IReadOnlyList<ChoiceVm> Stages) : ForumFormVm(Action, IdPrefix, Consent, SubmitLabel);
