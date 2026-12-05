using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Forms;
using InnovestHolding.Infrastructure.Localization;

namespace InnovestHolding.Infrastructure;

/// <summary>
/// A single email address (<see cref="ContactFormats.IsEmail"/>: no whitespace inside, no display name, round-trips through
/// <c>MailAddress</c>) without control or format characters (<see cref="ForumText.Strip"/>), checked on the trimmed
/// value the server stores; empty is left to [Required]. Stricter than [EmailAddress], which accepts almost anything with one @.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class ContactEmailAttribute() : LocalizedValidationAttribute(MessageKeys.Email)
{
    protected override bool IsValueValid(object? value) =>
        value is not string s || string.IsNullOrWhiteSpace(s) || (s.Trim() is var t && ContactFormats.IsEmail(t) && ForumText.Strip(t) == t);
}
