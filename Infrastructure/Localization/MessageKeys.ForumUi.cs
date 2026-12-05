namespace InnovestHolding.Infrastructure.Localization;

public static partial class MessageKeys
{
    /// <summary>
    /// F13b — the register section's own texts: the client messages that the server never sends (owned by the public UI,
    /// F13b-CONTRACT §0: a reply that is not JSON, read from its status code), and the fallbacks of the section title and
    /// the tab names. Both resx files carry them in the two «F13b register …» blocks.
    /// </summary>
    public static class ForumUi
    {
        /// <summary>413: the body is over the public form limit.</summary>
        public const string TooLarge = "ForumUi_TooLarge";
        /// <summary>400 without JSON: the antiforgery token was refused (the page was open too long, or cookies are off).</summary>
        public const string Expired = "ForumUi_Expired";

        // The register section's fallbacks (the page never shows an empty heading or an empty tab button).
        /// <summary>The section's h2 when forum_register_title is empty on the page (neither its language nor the Arabic fallback).</summary>
        public const string RegisterTitle = "ForumUi_RegisterTitle";
        /// <summary>A tab's name when its title and its label are both empty (button text and panel h3).</summary>
        public const string TabAttend = "ForumUi_TabAttend";
        public const string TabExhibit = "ForumUi_TabExhibit";
        public const string TabPartner = "ForumUi_TabPartner";
        public const string TabStartup = "ForumUi_TabStartup";
    }
}
