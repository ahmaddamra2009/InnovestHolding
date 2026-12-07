using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<SiteContent> SiteContents => Set<SiteContent>();
    public DbSet<NavItem> NavItems => Set<NavItem>();
    public DbSet<NavSubItem> NavSubItems => Set<NavSubItem>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<News> News => Set<News>();
    public DbSet<Platform> Platforms => Set<Platform>();
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<Faq> Faqs => Set<Faq>();
    public DbSet<Stat> Stats => Set<Stat>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<InterestOption> InterestOptions => Set<InterestOption>();
    public DbSet<RegisterBenefit> RegisterBenefits => Set<RegisterBenefit>();
    public DbSet<SocialLink> SocialLinks => Set<SocialLink>();
    public DbSet<Page> Pages => Set<Page>();
    public DbSet<ContentItem> ContentItems => Set<ContentItem>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();
    public DbSet<PartnerGroup> PartnerGroups => Set<PartnerGroup>();
    public DbSet<SlugRedirect> SlugRedirects => Set<SlugRedirect>();
    public DbSet<Speaker> Speakers => Set<Speaker>();
    public DbSet<EventSpeaker> EventSpeakers => Set<EventSpeaker>();
    public DbSet<TvGuest> TvGuests => Set<TvGuest>();
    public DbSet<TvEpisode> TvEpisodes => Set<TvEpisode>();
    public DbSet<TvEpisodeGuest> TvEpisodeGuests => Set<TvEpisodeGuest>();
    public DbSet<InvestmentOpportunity> InvestmentOpportunities => Set<InvestmentOpportunity>();
    public DbSet<SponsorshipPackage> SponsorshipPackages => Set<SponsorshipPackage>();
    public DbSet<NetworkApplication> NetworkApplications => Set<NetworkApplication>();
    public DbSet<SponsorshipEnquiry> SponsorshipEnquiries => Set<SponsorshipEnquiry>();
    // F14: the forms that used to share a table with another form.
    public DbSet<ForumRegistration> ForumRegistrations => Set<ForumRegistration>();
    public DbSet<StartupApplication> StartupApplications => Set<StartupApplication>();
    public DbSet<ForumSponsorshipEnquiry> ForumSponsorshipEnquiries => Set<ForumSponsorshipEnquiry>();
    public DbSet<OpportunityInterest> OpportunityInterests => Set<OpportunityInterest>();
    // F13b — the forum landing's four register forms: four tables (ForumFormEntry is shared code, not an entity).
    public DbSet<ForumAttendRegistration> ForumAttendRegistrations => Set<ForumAttendRegistration>();
    public DbSet<ForumExhibitBooking> ForumExhibitBookings => Set<ForumExhibitBooking>();
    public DbSet<ForumPartnerRequest> ForumPartnerRequests => Set<ForumPartnerRequest>();
    public DbSet<ForumStartupApplication> ForumStartupApplications => Set<ForumStartupApplication>();
    public DbSet<ForumPackageRequest> ForumPackageRequests => Set<ForumPackageRequest>();
    public DbSet<PageSection> PageSections => Set<PageSection>();
    public DbSet<FooterColumn> FooterColumns => Set<FooterColumn>();
    public DbSet<FooterLink> FooterLinks => Set<FooterLink>();
    public DbSet<ForumEdition> ForumEditions => Set<ForumEdition>();
    public DbSet<ForumEditionPhoto> ForumEditionPhotos => Set<ForumEditionPhoto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<SiteContent>()
            .HasIndex(s => s.SectionKey)
            .IsUnique();

        modelBuilder.Entity<NavItem>()
            .HasMany(n => n.SubItems)
            .WithOne(s => s.NavItem)
            .HasForeignKey(s => s.NavItemId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<NavItem>()
            .HasIndex(n => n.SortOrder);

        // Public lists filter on IsActive and order by SortOrder.
        modelBuilder.Entity<Event>()
            .HasIndex(e => new { e.IsActive, e.SortOrder });

        modelBuilder.Entity<News>()
            .HasIndex(n => new { n.IsActive, n.SortOrder });

        // ── Media and detail pages ──
        modelBuilder.Entity<MediaFile>(e =>
        {
            e.HasIndex(m => m.FileKey).IsUnique();
            e.Property(m => m.FileKey).IsUnicode(false).IsFixedLength();
            e.Property(m => m.Format).IsUnicode(false);
            e.Property(m => m.AltAr).HasDefaultValue("");
            e.Property(m => m.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        // Several FKs from one table to MediaFiles must be NO ACTION on SQL Server; the app deletes a media row (and
        // its file) itself when the owner replaces or loses it (Infrastructure/Media/MediaStore).
        modelBuilder.Entity<News>(e =>
        {
            e.HasIndex(n => n.Slug).IsUnique();
            e.Property(n => n.Slug).IsUnicode(false);
            e.Property(n => n.BodyAr).HasDefaultValue("");
            e.Property(n => n.MetaTitleAr).HasDefaultValue("");
            e.Property(n => n.MetaDescriptionAr).HasDefaultValue("");
            e.Property(n => n.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.HasOne(n => n.Image).WithMany().HasForeignKey(n => n.ImageId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Event>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.StartsAt });
            e.Property(x => x.Slug).IsUnicode(false);
            e.Property(x => x.StartsAt).HasColumnType("datetimeoffset(0)");
            e.Property(x => x.EndsAt).HasColumnType("datetimeoffset(0)");
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.AttendanceMode).HasConversion<byte>();
            e.Property(x => x.SummaryAr).HasDefaultValue("");
            e.Property(x => x.CityAr).HasDefaultValue("");
            e.Property(x => x.AddressAr).HasDefaultValue("");
            e.Property(x => x.MetaTitleAr).HasDefaultValue("");
            e.Property(x => x.MetaDescriptionAr).HasDefaultValue("");
            // Bool with a model default is skipped on insert when false; RegistrationOpen=false must be written, so
            // no model default here — the migration gives existing rows 1 through the column default.
            e.Property(x => x.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.HasOne(x => x.Image).WithMany().HasForeignKey(x => x.ImageId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Partner>(e =>
        {
            e.HasOne(p => p.Logo).WithMany().HasForeignKey(p => p.LogoId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(p => p.PartnerGroup).WithMany().HasForeignKey(p => p.PartnerGroupId).OnDelete(DeleteBehavior.SetNull);
            e.Property(p => p.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        modelBuilder.Entity<PartnerGroup>(e =>
        {
            e.HasIndex(g => new { g.IsActive, g.SortOrder });
            e.Property(g => g.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        modelBuilder.Entity<Page>().HasOne(p => p.Image).WithMany().HasForeignKey(p => p.ImageId).OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<SlugRedirect>(e =>
        {
            e.HasIndex(r => new { r.EntityType, r.OldSlug }).IsUnique();
            e.HasIndex(r => new { r.EntityType, r.EntityId });
            e.Property(r => r.EntityType).IsUnicode(false);
            e.Property(r => r.OldSlug).IsUnicode(false);
            e.Property(r => r.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        // Bool flags have no model default (EF would skip an explicit false on insert); the migration gives existing
        // rows 1 through the column default.
        modelBuilder.Entity<Platform>().HasIndex(p => new { p.IsActive, p.SortOrder });
        modelBuilder.Entity<Partner>().HasIndex(p => new { p.IsActive, p.SortOrder });

        // Deleting an option keeps the registrations (their Interest text is a snapshot).
        modelBuilder.Entity<Registration>()
            .HasOne(r => r.InterestOption)
            .WithMany()
            .HasForeignKey(r => r.InterestOptionId)
            .OnDelete(DeleteBehavior.SetNull);

        // Culture is written by the server; existing rows came from the Arabic-only page.
        modelBuilder.Entity<Registration>().Property(r => r.Culture).HasDefaultValue("ar");
        modelBuilder.Entity<ContactMessage>().Property(m => m.Culture).HasDefaultValue("ar");

        // Admin lists are paged newest first.
        modelBuilder.Entity<Registration>().HasIndex(r => r.CreatedAt);
        modelBuilder.Entity<ContactMessage>().HasIndex(m => m.CreatedAt);

        modelBuilder.Entity<InterestOption>().HasIndex(o => new { o.IsActive, o.SortOrder });
        modelBuilder.Entity<RegisterBenefit>().HasIndex(b => new { b.IsActive, b.SortOrder });
        // The known networks are unique; "custom" rows may repeat (C5). The filtered index keeps the existing name.
        modelBuilder.Entity<SocialLink>(e =>
        {
            e.HasIndex(s => s.Network).IsUnique().HasFilter("[Network] <> N'" + SocialLink.Custom + "'");
            e.Property(s => s.IconKey).IsUnicode(false);
        });

        modelBuilder.Entity<Page>(e =>
        {
            e.HasIndex(p => p.Key).IsUnique();
            e.Property(p => p.Key).IsUnicode(false);
            e.Property(p => p.EmptyActionPage).IsUnicode(false);
            e.Property(p => p.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        modelBuilder.Entity<ContentItem>(e =>
        {
            e.HasIndex(i => new { i.Group, i.IsActive, i.SortOrder });
            e.Property(i => i.Group).IsUnicode(false);
            e.Property(i => i.IconKey).IsUnicode(false);
            e.Property(i => i.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            // F19: an uploaded image has ONE owner (this row; unique when set). The controller removes the MediaFile and its
            // file itself when the row loses it (the SaveWithImageAsync pattern); the database refuses a dangling delete.
            e.HasIndex(i => i.ImageId).IsUnique().HasFilter("[ImageId] IS NOT NULL");
            e.HasOne(i => i.Image).WithMany().HasForeignKey(i => i.ImageId).OnDelete(DeleteBehavior.Restrict);
            e.Property(i => i.ImagePath).IsUnicode(false);
            e.Property(i => i.Variant).IsUnicode(false);
        });

        // FAQ scope (F13a): existing rows get "general" from the default, so Home/Contact are unchanged.
        modelBuilder.Entity<Faq>(e =>
        {
            e.Property(f => f.Scope).HasDefaultValue(FaqScopes.General);
            e.HasIndex(f => new { f.Scope, f.IsActive, f.SortOrder });
            e.ToTable(t => t.HasCheckConstraint("CK_Faqs_Scope", "[Scope] IN (N'general', N'forum')"));
        });

        // ── Ecosystem entities (speakers, TV, opportunities, packages) ──
        Person<Speaker>(modelBuilder);
        Person<TvGuest>(modelBuilder);

        modelBuilder.Entity<EventSpeaker>(e =>
        {
            e.HasKey(x => new { x.EventId, x.SpeakerId });
            e.HasIndex(x => x.SpeakerId);
            e.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Speaker).WithMany().HasForeignKey(x => x.SpeakerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TvEpisode>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.AiredOn });
            e.Property(x => x.Slug).IsUnicode(false);
            e.Property(x => x.VideoUrl).IsUnicode(false);
            Timestamps(e);
            e.HasOne(x => x.Thumbnail).WithMany().HasForeignKey(x => x.ThumbnailId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<TvEpisodeGuest>(e =>
        {
            e.HasKey(x => new { x.TvEpisodeId, x.TvGuestId });
            e.HasIndex(x => x.TvGuestId);
            e.HasOne(x => x.TvEpisode).WithMany().HasForeignKey(x => x.TvEpisodeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TvGuest).WithMany().HasForeignKey(x => x.TvGuestId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InvestmentOpportunity>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.SortOrder });
            e.Property(x => x.Slug).IsUnicode(false);
            Timestamps(e);
            e.HasOne(x => x.Image).WithMany().HasForeignKey(x => x.ImageId).OnDelete(DeleteBehavior.NoAction);
            // A sector in use cannot be deleted (the admin is told to deactivate it instead).
            e.HasOne(x => x.SectorItem).WithMany().HasForeignKey(x => x.SectorItemId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<SponsorshipPackage>(e =>
        {
            e.HasIndex(x => new { x.Unit, x.IsActive, x.SortOrder });
            e.Property(x => x.Unit).IsUnicode(false);
            Timestamps(e);
            e.ToTable(t => t.HasCheckConstraint("CK_SponsorshipPackages_Tone",
                "[Tone] IS NULL OR [Tone] IN (N'strategic', N'gold', N'silver')"));
        });

        // ── Lead forms ──
        // The read-state indexes hold only UNREAD rows (filtered): the badge counts on every admin page read just those,
        // so their cost follows the unread backlog, not the table size (C4 review F2).
        // F14: one form, one table — no discriminator column (Kind / Unit) anywhere.
        modelBuilder.Entity<Registration>().HasIndex(r => r.IsRead).HasFilter(UnreadOnly);
        modelBuilder.Entity<ContactMessage>().HasIndex(m => m.IsRead).HasFilter(UnreadOnly);

        modelBuilder.Entity<NetworkApplication>(e =>
        {
            e.HasIndex(a => a.CreatedAt);
            e.HasIndex(a => a.IsRead).HasFilter(UnreadOnly);
        });
        modelBuilder.Entity<SponsorshipEnquiry>(e =>
        {
            e.HasIndex(s => s.CreatedAt);
            e.HasIndex(s => s.IsRead).HasFilter(UnreadOnly);
            // Deleting a package keeps the enquiry (PackageTitle is a snapshot).
            e.HasOne(s => s.Package).WithMany().HasForeignKey(s => s.PackageId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<ForumRegistration>(e =>
        {
            e.HasIndex(r => r.CreatedAt);
            e.HasIndex(r => r.IsRead).HasFilter(UnreadOnly);
            // Deleting an option or an event keeps the registration (Interest / EventTitle are snapshots).
            e.HasOne(r => r.InterestOption).WithMany().HasForeignKey(r => r.InterestOptionId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(r => r.Event).WithMany().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<StartupApplication>(e =>
        {
            e.HasIndex(a => a.CreatedAt);
            e.HasIndex(a => a.IsRead).HasFilter(UnreadOnly);
        });
        modelBuilder.Entity<ForumSponsorshipEnquiry>(e =>
        {
            e.HasIndex(s => s.CreatedAt);
            e.HasIndex(s => s.IsRead).HasFilter(UnreadOnly);
            e.HasOne(s => s.Package).WithMany().HasForeignKey(s => s.PackageId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<OpportunityInterest>(e =>
        {
            e.HasIndex(i => i.CreatedAt);
            e.HasIndex(i => i.IsRead).HasFilter(UnreadOnly);
            // Deleting an opportunity keeps the interest (OpportunityTitle is a snapshot).
            e.HasOne(i => i.Opportunity).WithMany().HasForeignKey(i => i.OpportunityId).OnDelete(DeleteBehavior.SetNull);
        });
        // F13b: one helper, one table per form (F19: five) (no hierarchy is registered: no shared table, no discriminator).
        modelBuilder.Entity<ForumAttendRegistration>(ForumForm);
        modelBuilder.Entity<ForumExhibitBooking>(ForumForm);
        modelBuilder.Entity<ForumPartnerRequest>(ForumForm);
        modelBuilder.Entity<ForumStartupApplication>(ForumForm);
        modelBuilder.Entity<ForumPackageRequest>(ForumForm);

        // ── Admin control (C5) ──
        // New bool flags have no model default (EF would skip an explicit false on insert); AddAdminControl gives the
        // existing rows 1 through the column default.
        modelBuilder.Entity<Platform>().Property(p => p.IconKey).IsUnicode(false);
        modelBuilder.Entity<Stat>().HasIndex(s => new { s.IsActive, s.SortOrder });

        modelBuilder.Entity<PageSection>(e =>
        {
            e.HasIndex(x => new { x.PageKey, x.SectionKey }).IsUnique();
            e.Property(x => x.PageKey).IsUnicode(false);
            e.Property(x => x.SectionKey).IsUnicode(false);
            e.Property(x => x.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        modelBuilder.Entity<FooterColumn>(e =>
        {
            Timestamps(e);
            e.HasMany(c => c.Links).WithOne(l => l.FooterColumn).HasForeignKey(l => l.FooterColumnId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FooterLink>(e =>
        {
            e.HasIndex(l => new { l.FooterColumnId, l.SortOrder });
            e.Property(l => l.PageKey).IsUnicode(false);
            // Deleting an extra menu link removes it from the customised columns.
            e.HasOne(l => l.NavItem).WithMany().HasForeignKey(l => l.NavItemId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_FooterLinks_Target",
                "([PageKey] IS NULL AND [NavItemId] IS NOT NULL) OR ([PageKey] IS NOT NULL AND [NavItemId] IS NULL)"));
        });

        // ── Forum content (F10) ──
        // Events.DateIsMonth and PartnerGroups.ShowOnForumHub are plain bools (no model default): the migration adds them
        // as bit NOT NULL DEFAULT 0, so existing rows render exactly as before.
        modelBuilder.Entity<ForumEdition>(e =>
        {
            e.HasIndex(x => new { x.IsActive, x.SortOrder });
            e.Property(x => x.EditionLabelAr).HasDefaultValue("");
            e.Property(x => x.PlaceAr).HasDefaultValue("");
            e.Property(x => x.TextAr).HasDefaultValue("");
            Timestamps(e);
            e.HasMany(x => x.Photos).WithOne(p => p.ForumEdition).HasForeignKey(p => p.ForumEditionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ForumEditionPhoto>(e =>
        {
            e.HasIndex(x => new { x.ForumEditionId, x.SortOrder });
            // One owner per file (the MediaFile rule); the app deletes the media row and its file itself.
            e.HasIndex(x => x.ImageId).IsUnique();
            e.HasOne(x => x.Image).WithMany().HasForeignKey(x => x.ImageId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });
    }

    private static void Timestamps<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> e) where T : class
    {
        e.Property<DateTime>("CreatedAt").HasDefaultValueSql("SYSUTCDATETIME()");
        e.Property<DateTime>("UpdatedAt").HasDefaultValueSql("SYSUTCDATETIME()");
    }

    private static void Person<T>(ModelBuilder modelBuilder) where T : PersonProfile =>
        modelBuilder.Entity<T>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.SortOrder });
            e.Property(x => x.Slug).IsUnicode(false);
            e.Property(x => x.LinkedInUrl).IsUnicode(false);
            e.Property(x => x.XUrl).IsUnicode(false);
            Timestamps(e);
            e.HasOne(x => x.Photo).WithMany().HasForeignKey(x => x.PhotoId).OnDelete(DeleteBehavior.NoAction);
        });
    private const string UnreadOnly = "[IsRead] = 0";

    /// <summary>The indexes of a forum register form's own table: newest-first paging and the unread badge.</summary>
    private static void ForumForm<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> e) where T : ForumFormEntry
    {
        e.HasIndex(x => x.CreatedAt);
        e.HasIndex(x => x.IsRead).HasFilter(UnreadOnly);
    }
}
