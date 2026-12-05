namespace InnovestHolding.Infrastructure.Content;

/// <summary>
/// The forum's official names — the single place to change them. Arabic: Anas's decision of 2026-12-05 (the landing's
/// spelling, no hamza), which replaced the hamza form fixed on 2026-10-23 (<c>RenameHoldingAndForum.ForumNameAr</c>,
/// now historical). English: "Arab Innovation &amp; Investment Forum", Anas's decision of 2026-12-05 (replacing "Innovest Arab
/// Forum"; AddForumLanding renames the stored text, logged).
/// Migrations freeze their own copies of these literals; changing a value here changes new code paths only.
/// </summary>
public static class ForumNames
{
    public const string Ar = "منتدى الابتكار والاستثمار العربي";

    public const string En = "Arab Innovation & Investment Forum";
}
