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
        public const string TabPackage = "ForumUi_TabPackage";

        // F19 — the second landing's interface texts.
        /// <summary>A closed tab whose admin sentence is empty.</summary>
        public const string FormClosed = "ForumUi_FormClosed";
        /// <summary>The logo strip's arrow buttons.</summary>
        public const string LogosPrev = "ForumUi_LogosPrev";
        public const string LogosNext = "ForumUi_LogosNext";
        /// <summary>The logo strip's pause / play toggle (WCAG 2.2.2): its label while moving / while paused.</summary>
        public const string LogosPause = "ForumUi_LogosPause";
        public const string LogosPlay = "ForumUi_LogosPlay";
        /// <summary>The photo / video dialog.</summary>
        public const string DialogClose = "ForumUi_DialogClose";
        public const string OpenVideo = "ForumUi_OpenVideo";
        /// <summary>A video card's hidden action word (before its title) and a photo button's.</summary>
        public const string PlayVideo = "ForumUi_PlayVideo";
        public const string ViewPhoto = "ForumUi_ViewPhoto";
    }
}
