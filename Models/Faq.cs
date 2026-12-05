using System.ComponentModel.DataAnnotations;

namespace InnovestHolding.Models;

public class Faq
{
    public int Id { get; set; }

    [Required]
    public string QuestionAr { get; set; } = string.Empty;

    public string? QuestionEn { get; set; }

    [Required]
    public string AnswerAr { get; set; } = string.Empty;

    public string? AnswerEn { get; set; }

    /// <summary><see cref="FaqScopes"/>: general questions (Home, Contact) or the forum landing's.</summary>
    [Required, MaxLength(20)]
    public string Scope { get; set; } = FaqScopes.General;

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Where a question is shown. Values are pinned by the check constraint CK_Faqs_Scope.</summary>
public static class FaqScopes
{
    public const string General = "general";
    public const string Forum = "forum";

    public static readonly IReadOnlyList<string> All = [General, Forum];

    public static bool IsValid(string? scope) => scope is General or Forum;
}
