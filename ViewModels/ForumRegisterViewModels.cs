using InnovestHolding.Infrastructure.Localization;

namespace InnovestHolding.ViewModels;

// ════════════════════════════════════════════════════════════════════════════════════════════════════════════════════
// STUB (Dev B, worktree f13b-ui) — a copy of F13b-CONTRACT.md §3, so the register partials compile and render before the
// backend exists. AT MERGE: take Dev A's ViewModels/ForumRegisterViewModels.cs and delete this file's content.
// ════════════════════════════════════════════════════════════════════════════════════════════════════════════════════

/// <summary>F13b — the landing's register section: head, tablist label, the tabs switched on, the forum contact email.</summary>
public sealed record ForumRegisterBlock(LandingHeadVm Head, LText TablistLabel, IReadOnlyList<ForumTabVm> Tabs, string? ContactEmail)
    : BlockVm, ILandingSection
{
    public string Anchor => "register";
    public LText NavLabel => LText.Empty;
}

/// <summary>Key: "attend" | "exhibit" | "partner" | "startup". Ids: tab-{Key}, panel-{Key}, anchor register-{Key}.</summary>
public sealed record ForumTabVm(string Key, LText Label, LText Title, LText Intro, LText Foot, ForumFormVm Form);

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
