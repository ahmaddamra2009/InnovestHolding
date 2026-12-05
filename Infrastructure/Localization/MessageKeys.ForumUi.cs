namespace InnovestHolding.Infrastructure.Localization;

public static partial class MessageKeys
{
    /// <summary>
    /// F13b — the register forms' client messages that the server never sends (owned by the public UI, F13b-CONTRACT §0):
    /// a reply that is not JSON, read from its status code. Both resx files carry them in the «F13b UI (Dev B)» block.
    /// </summary>
    public static class ForumUi
    {
        /// <summary>413: the body is over the public form limit.</summary>
        public const string TooLarge = "ForumUi_TooLarge";
        /// <summary>400 without JSON: the antiforgery token was refused (the page was open too long, or cookies are off).</summary>
        public const string Expired = "ForumUi_Expired";
    }
}
