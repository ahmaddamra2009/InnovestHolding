namespace InnovestHolding.Infrastructure.Content;

/// <summary>
/// F19 — the images bundled with the second forum landing (wwwroot/assets/forum/landing, from INNOVEST-Landing-Page-2027): the
/// hero backgrounds, the 70 logos of the strip, the 14 photos of the previous editions and the TikTok poster. A list row
/// (ContentItems.ImagePath) or a forum identity slot shows one of them only while its path is listed here (an exact,
/// case-sensitive match, checked on read), with the pixel size given here; an upload from the admin always wins.
/// </summary>
public static class ForumLandingAssets
{
    public const string HeroBackground = "/assets/forum/landing/hero-bg.jpg";
    public const string HeroBackgroundMobile = "/assets/forum/landing/hero-bg-m.jpg";

    /// <summary>Path → natural size in pixels (the logos fit within 300×150 and the strip shows them within 150×75, so at most
    /// 2× their display size; the editions' photos are 1000 or 1600 pixels wide, the TikTok poster 486).</summary>
    public static readonly IReadOnlyDictionary<string, (int Width, int Height)> Files = new Dictionary<string, (int, int)>(StringComparer.Ordinal)
    {
        ["/assets/forum/landing/logos/a1.jpg"] = (235, 115),
        ["/assets/forum/landing/logos/a10.jpg"] = (288, 94),
        ["/assets/forum/landing/logos/a11.jpg"] = (238, 114),
        ["/assets/forum/landing/logos/a12.jpg"] = (119, 150),
        ["/assets/forum/landing/logos/a13.jpg"] = (282, 96),
        ["/assets/forum/landing/logos/a2.jpg"] = (143, 150),
        ["/assets/forum/landing/logos/a3.jpg"] = (151, 150),
        ["/assets/forum/landing/logos/a4.jpg"] = (143, 150),
        ["/assets/forum/landing/logos/a5.jpg"] = (202, 134),
        ["/assets/forum/landing/logos/a6.jpg"] = (215, 126),
        ["/assets/forum/landing/logos/a7.jpg"] = (257, 105),
        ["/assets/forum/landing/logos/a8.jpg"] = (276, 98),
        ["/assets/forum/landing/logos/a9.jpg"] = (300, 68),
        ["/assets/forum/landing/logos/b1.jpg"] = (247, 109),
        ["/assets/forum/landing/logos/b10.jpg"] = (248, 109),
        ["/assets/forum/landing/logos/b11.jpg"] = (151, 150),
        ["/assets/forum/landing/logos/b12.jpg"] = (162, 150),
        ["/assets/forum/landing/logos/b13.jpg"] = (185, 146),
        ["/assets/forum/landing/logos/b2.jpg"] = (169, 150),
        ["/assets/forum/landing/logos/b3.jpg"] = (154, 150),
        ["/assets/forum/landing/logos/b4.jpg"] = (290, 93),
        ["/assets/forum/landing/logos/b5.jpg"] = (154, 150),
        ["/assets/forum/landing/logos/b6.jpg"] = (277, 97),
        ["/assets/forum/landing/logos/b7.jpg"] = (165, 150),
        ["/assets/forum/landing/logos/b8.jpg"] = (231, 117),
        ["/assets/forum/landing/logos/b9.jpg"] = (237, 114),
        ["/assets/forum/landing/logos/c1.jpg"] = (273, 99),
        ["/assets/forum/landing/logos/c10.jpg"] = (285, 95),
        ["/assets/forum/landing/logos/c11.jpg"] = (131, 150),
        ["/assets/forum/landing/logos/c12.jpg"] = (188, 144),
        ["/assets/forum/landing/logos/c13.jpg"] = (289, 93),
        ["/assets/forum/landing/logos/c2.jpg"] = (300, 82),
        ["/assets/forum/landing/logos/c3.jpg"] = (247, 109),
        ["/assets/forum/landing/logos/c4.jpg"] = (187, 144),
        ["/assets/forum/landing/logos/c5.jpg"] = (300, 54),
        ["/assets/forum/landing/logos/c6.jpg"] = (127, 150),
        ["/assets/forum/landing/logos/c7.jpg"] = (300, 84),
        ["/assets/forum/landing/logos/c8.jpg"] = (260, 104),
        ["/assets/forum/landing/logos/c9.jpg"] = (204, 133),
        ["/assets/forum/landing/logos/d10.jpg"] = (156, 150),
        ["/assets/forum/landing/logos/d11.jpg"] = (300, 72),
        ["/assets/forum/landing/logos/d12.jpg"] = (184, 147),
        ["/assets/forum/landing/logos/d13.jpg"] = (148, 150),
        ["/assets/forum/landing/logos/d2.jpg"] = (300, 63),
        ["/assets/forum/landing/logos/d3.jpg"] = (149, 150),
        ["/assets/forum/landing/logos/d4.jpg"] = (184, 147),
        ["/assets/forum/landing/logos/d5.jpg"] = (149, 150),
        ["/assets/forum/landing/logos/d6.jpg"] = (242, 112),
        ["/assets/forum/landing/logos/d7.jpg"] = (239, 113),
        ["/assets/forum/landing/logos/d8.jpg"] = (214, 126),
        ["/assets/forum/landing/logos/d9.jpg"] = (219, 123),
        ["/assets/forum/landing/logos/ebank.jpg"] = (274, 99),
        ["/assets/forum/landing/logos/edu.jpg"] = (150, 150),
        ["/assets/forum/landing/logos/env.jpg"] = (149, 150),
        ["/assets/forum/landing/logos/gafi.jpg"] = (150, 150),
        ["/assets/forum/landing/logos/goeic.jpg"] = (161, 150),
        ["/assets/forum/landing/logos/holding.jpg"] = (300, 72),
        ["/assets/forum/landing/logos/ict.jpg"] = (232, 116),
        ["/assets/forum/landing/logos/ida.jpg"] = (215, 126),
        ["/assets/forum/landing/logos/industry.jpg"] = (147, 150),
        ["/assets/forum/landing/logos/invest.jpg"] = (149, 150),
        ["/assets/forum/landing/logos/itpo.jpg"] = (181, 149),
        ["/assets/forum/landing/logos/las.jpg"] = (139, 150),
        ["/assets/forum/landing/logos/plan.jpg"] = (185, 146),
        ["/assets/forum/landing/logos/qaderoon.jpg"] = (146, 150),
        ["/assets/forum/landing/logos/scte.jpg"] = (150, 150),
        ["/assets/forum/landing/logos/social.jpg"] = (150, 150),
        ["/assets/forum/landing/logos/tax.jpg"] = (151, 150),
        ["/assets/forum/landing/logos/unido.jpg"] = (171, 150),
        ["/assets/forum/landing/logos/youth.jpg"] = (162, 150),
        ["/assets/forum/landing/photos/10b.jpg"] = (1600, 766),
        ["/assets/forum/landing/photos/11b.jpg"] = (1600, 766),
        ["/assets/forum/landing/photos/14-2.jpg"] = (1000, 643),
        ["/assets/forum/landing/photos/14b.jpg"] = (1000, 479),
        ["/assets/forum/landing/photos/16-3.jpg"] = (1000, 592),
        ["/assets/forum/landing/photos/16b.jpg"] = (1000, 479),
        ["/assets/forum/landing/photos/17-1.jpg"] = (1000, 646),
        ["/assets/forum/landing/photos/17b.jpg"] = (1000, 479),
        ["/assets/forum/landing/photos/18-2.jpg"] = (1000, 643),
        ["/assets/forum/landing/photos/19-1.jpg"] = (1000, 646),
        ["/assets/forum/landing/photos/7b.jpg"] = (1000, 479),
        ["/assets/forum/landing/photos/9-2.jpg"] = (1000, 643),
        ["/assets/forum/landing/photos/9-3.jpg"] = (1000, 592),
        ["/assets/forum/landing/photos/9b.jpg"] = (1000, 479),
        ["/assets/forum/landing/photos/tiktok.jpg"] = (486, 648),
        ["/assets/forum/landing/hero-bg-m.jpg"] = (900, 900),
        ["/assets/forum/landing/hero-bg.jpg"] = (2000, 1000),
    };

    /// <summary>The size of a bundled file, or null when <paramref name="path"/> is not one of them.</summary>
    public static (int Width, int Height)? Size(string? path) => path is not null && Files.TryGetValue(path, out var s) ? s : null;
}
