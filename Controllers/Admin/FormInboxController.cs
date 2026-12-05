using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Leads;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Models;
using InnovestHolding.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Controllers.Admin;

/// <summary>
/// F13b/F14 — the admin screen of ONE public form (Anas, 2026-12-05: every form has its own table and its own screen, nothing
/// shared; ARCHITECTURE-F13b R2/R3). Shared CODE only: each concrete controller has its own URL (/Admin/{Name}), reads
/// exactly one table (<see cref="Set"/>: never a UNION, never another form's rows), and exports only that table's rows
/// with that form's own columns. List (filter read/status, newest first, paged), detail (fields, UTM block, consent
/// time, language), status + internal note, mark read/unread, hard delete, CSV. F14: every public form uses it (the
/// older forms have no UTM values; the quick registration has no consent time). Leads are personal data: admin-only
/// (inherited [Authorize(Roles="Admin")]), every POST behind the global antiforgery filter, nothing logged. Abstract:
/// the admin route constraint lists only the concrete controllers.
/// </summary>
public abstract class FormInboxController<T>(AppDbContext db) : AdminControllerBase where T : class, IInboxEntry
{
    /// <summary>The request's context (the concrete controllers name their table through it).</summary>
    protected AppDbContext Db => db;

    /// <summary>This form's own table.</summary>
    protected abstract DbSet<T> Set { get; }

    /// <summary>The CSV file name prefix ("forum-attend").</summary>
    protected abstract string CsvPrefix { get; }

    /// <summary>The list's «التفاصيل» column (translated to SQL).</summary>
    protected abstract Expression<Func<T, string>> Summary { get; }

    /// <summary>The detail screen's own fields (after name, email and phone), labelled with the form's resx labels.</summary>
    protected abstract IReadOnlyList<LeadField> OwnFields(T entry);

    /// <summary>The form's own CSV columns (after Id, date, name, email, phone): resx header key + value.</summary>
    protected abstract IReadOnlyList<(string HeaderKey, Func<T, string?> Value)> OwnCsv { get; }

    /// <summary>The detail label of the name column on this form.</summary>
    protected abstract string NameLabel { get; }

    /// <summary>The entity property that holds the person's name (the sponsorship enquiries: ContactName).</summary>
    protected virtual string NameProperty => "FullName";

    // The name column, built once per entity type (one screen per table: NameProperty is fixed for a given T).
    private static Expression<Func<T, string>>? nameColumn;
    private static Func<T, string>? nameOf;

    /// <summary>The name column as an expression on THIS entity's own property (translated to SQL).</summary>
    private Expression<Func<T, string>> NameColumn
    {
        get
        {
            if (nameColumn is { } cached) return cached;
            var p = Expression.Parameter(typeof(T), "r");
            var prop = typeof(T).GetProperty(NameProperty) ?? throw new InvalidOperationException($"{typeof(T).Name} has no {NameProperty}.");
            return nameColumn = Expression.Lambda<Func<T, string>>(Expression.Property(p, prop), p);
        }
    }

    /// <summary>The compiled <see cref="NameColumn"/> (detail screen, CSV).</summary>
    private Func<T, string> NameOf => nameOf ??= NameColumn.Compile();

    private static readonly bool HasUtm = typeof(ForumFormEntry).IsAssignableFrom(typeof(T));
    private static readonly bool HasConsent = typeof(IConsentedEntry).IsAssignableFrom(typeof(T));

    /// <summary>The controller name (= the URL segment and the sidebar/badge key).</summary>
    protected string Name => ControllerContext.ActionDescriptor.ControllerName;

    protected string Title => FormInboxes.Title(Name);

    private static IQueryable<T> Apply(IQueryable<T> query, InboxFilter f)
    {
        if (f.Read == InboxFilter.UnreadKey) query = query.Where(r => !r.IsRead);
        else if (f.Read == InboxFilter.ReadKey) query = query.Where(r => r.IsRead);
        if (f.Status is { } s) query = query.Where(r => r.Status == s);
        return query;
    }

    public async Task<IActionResult> Index(string? read, string? status, int? page)
    {
        var filter = InboxFilter.Parse(read, status);
        var query = Apply(Set.AsNoTracking(), filter);
        var total = await query.CountAsync();
        var current = PagedListViewModel<InboxRow>.Clamp(page, total, PageSize);
        var rows = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((current - 1) * PageSize).Take(PageSize)
            .Select(Row(NameColumn, Summary))
            .ToListAsync();
        var unread = await LeadInbox.UnreadForRequestAsync(HttpContext, db);   // the layout's badges reuse it
        return View("~/Views/Admin/Inbox/Index.cshtml", new InboxIndexVm(Name, Title,
            new PagedListViewModel<InboxRow> { Items = rows, Page = current, PageSize = PageSize, TotalCount = total, UnreadCount = unread.Of(Name) },
            filter));
    }

    public async Task<IActionResult> Details(int id, string? read, string? status, int? page)
    {
        var entry = await Set.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        if (entry is null) return NotFound();
        static LeadField F(string label, string? value, bool ltr = false) => new(label, value, ltr);
        var name = NameOf(entry);
        LeadField[] common = [F(NameLabel, name), F(L(MessageKeys.ForumForms.Email), entry.Email, true), F(L(MessageKeys.ForumForms.Phone), entry.Phone, true)];
        LeadField[] utm = entry is ForumFormEntry u
            ?
            [
                F("utm_source", u.UtmSource, true), F("utm_medium", u.UtmMedium, true), F("utm_campaign", u.UtmCampaign, true),
                F("utm_term", u.UtmTerm, true), F("utm_content", u.UtmContent, true),
            ]
            : [];
        return View("~/Views/Admin/Inbox/Details.cshtml", new InboxDetailVm(Name, Title, entry.Id, name, entry.IsRead,
            entry.Status, entry.AdminNote, entry.CreatedAt, (entry as IConsentedEntry)?.ConsentAt, HasConsent, entry.Culture,
            [.. common, .. OwnFields(entry)], utm.Where(x => !string.IsNullOrWhiteSpace(x.Value)).ToList(), InboxFilter.Parse(read, status),
            page > 1 ? page : null));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleRead(int id, string? read, string? status, int? page, bool fromDetails = false)
    {
        // Looked up in THIS form's table only: an id of another form's table finds nothing here (or another row of this one).
        var entry = await Set.FirstOrDefaultAsync(r => r.Id == id);
        if (entry is null) return NotFound();
        entry.IsRead = !entry.IsRead;
        await db.SaveChangesAsync();
        var back = InboxFilter.Parse(read, status);
        return fromDetails ? DetailsRedirect(id, back, page) : RedirectToAction(nameof(Index), back.Route(page));
    }

    /// <summary>The workflow status and the internal note (the detail screen's form).</summary>
    [HttpPost]
    public async Task<IActionResult> Update(InboxUpdateInput input)
    {
        var entry = await Set.FirstOrDefaultAsync(r => r.Id == input.Id);
        if (entry is null) return NotFound();
        var back = InboxFilter.Parse(input.ListRead, input.ListStatus);
        var status = LeadStatuses.Parse(input.Status);
        if (!ModelState.IsValid || status is null)
        {
            TempData["Error"] = ModelState.IsValid ? L(MessageKeys.InvalidValueNoField) : JoinErrors();
            return DetailsRedirect(input.Id, back, input.ListPage);
        }
        entry.Status = status.Value;
        entry.AdminNote = Optional(input.AdminNote);
        await db.SaveChangesAsync();
        TempData["Success"] = L(MessageKeys.Admin.LeadUpdated);
        return DetailsRedirect(input.Id, back, input.ListPage);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, string? read, string? status, int? page)
    {
        var entry = await Set.FirstOrDefaultAsync(r => r.Id == id);
        if (entry is null) return NotFound();
        Set.Remove(entry);
        await db.SaveChangesAsync();
        TempData["Success"] = L(MessageKeys.Admin.LeadDeleted);
        return RedirectToAction(nameof(Index), InboxFilter.Parse(read, status).Route(page));
    }

    /// <summary>
    /// This form's rows of the current filter as CSV for Excel (UTF-8 BOM; cells through <see cref="LeadCsv.Cell"/>), newest
    /// first, streamed. Columns: Id, date, name, email, phone, the form's own columns, status, read, language, consent
    /// time (forms with consent), note, the five UTM values (the forum landing's forms). A GET that changes nothing; never
    /// cached.
    /// </summary>
    [HttpGet]
    public async Task Export(string? read, string? status)
    {
        var filter = InboxFilter.Parse(read, status);
        var rows = Apply(Set.AsNoTracking(), filter).OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).AsAsyncEnumerable();
        var own = OwnCsv;
        var name = NameOf;
        string? Utc(DateTime t) => t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        var columns = new List<(string Header, Func<T, string?> Value)>
        {
            (MessageKeys.Admin.CsvId, r => r.Id.ToString(CultureInfo.InvariantCulture)),
            (MessageKeys.Admin.CsvDate, r => Utc(r.CreatedAt)),
            (MessageKeys.Admin.CsvName, r => name(r)),
            (MessageKeys.Admin.CsvEmail, r => r.Email),
            (MessageKeys.Admin.CsvPhone, r => r.Phone),
        };
        columns.AddRange(own);
        columns.AddRange(
        [
            (MessageKeys.Admin.CsvStatus, r => L(LeadStatuses.LabelKey(r.Status))),
            (MessageKeys.Admin.CsvRead, r => L(r.IsRead ? MessageKeys.Admin.CsvYes : MessageKeys.Admin.CsvNo)),
            (MessageKeys.Admin.CsvCulture, r => L(r.Culture == "en" ? MessageKeys.Admin.CsvEnglish : MessageKeys.Admin.CsvArabic)),
        ]);
        if (HasConsent) columns.Add((MessageKeys.Admin.CsvConsentAt, r => Utc(((IConsentedEntry)r).ConsentAt)));
        columns.Add((MessageKeys.Admin.CsvNote, r => r.AdminNote));
        if (HasUtm)
        {
            static ForumFormEntry U(T r) => (ForumFormEntry)(object)r;
            columns.AddRange(
            [
                (MessageKeys.Admin.CsvUtmSource, r => U(r).UtmSource),
                (MessageKeys.Admin.CsvUtmMedium, r => U(r).UtmMedium),
                (MessageKeys.Admin.CsvUtmCampaign, r => U(r).UtmCampaign),
                (MessageKeys.Admin.CsvUtmTerm, r => U(r).UtmTerm),
                (MessageKeys.Admin.CsvUtmContent, r => U(r).UtmContent),
            ]);
        }
        LeadCsv.Attach(Response, CsvPrefix);
        await LeadCsv.WriteAsync(Response.Body, columns.Select(c => (string?)L(c.Header)), rows,
            r => LeadCsv.Row(columns.Select(c => c.Value(r))), HttpContext.RequestAborted);
    }

    /// <summary>The list row: common columns + this form's name and summary columns (one SELECT on this table).</summary>
    private static Expression<Func<T, InboxRow>> Row(Expression<Func<T, string>> name, Expression<Func<T, string>> summary)
    {
        var r = summary.Parameters[0];
        Expression<Func<T, string, string, InboxRow>> make = (x, n, s) => new InboxRow
        {
            Id = x.Id, Name = n, Email = x.Email, Phone = x.Phone, Summary = s, Culture = x.Culture,
            IsRead = x.IsRead, Status = x.Status, HasNote = x.AdminNote != null, CreatedAt = x.CreatedAt,
        };
        var body = new ParameterReplacer(make.Parameters[0], r).Visit(make.Body);
        body = new ParameterReplacer(make.Parameters[1], new ParameterReplacer(name.Parameters[0], r).Visit(name.Body)).Visit(body);
        body = new ParameterReplacer(make.Parameters[2], summary.Body).Visit(body);
        return Expression.Lambda<Func<T, InboxRow>>(body, r);
    }

    /// <summary>
    /// The referenced record's id; «حُذفت» when a title snapshot exists but the record was deleted since (the FK set the id
    /// to null); nothing when no record was chosen.
    /// </summary>
    protected static string? ReferenceText(int? id, string? snapshot) =>
        id is { } v ? "#" + v.ToString(CultureInfo.InvariantCulture) : snapshot is null ? null : "حُذفت";

    private sealed class ParameterReplacer(ParameterExpression from, Expression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }

    private RedirectToActionResult DetailsRedirect(int id, InboxFilter back, int? page) =>
        RedirectToAction(nameof(Details), new
        {
            id, read = back.Read, status = back.Status is { } s ? LeadStatuses.Key(s) : null, page = page > 1 ? page : null,
        });
}

/// <summary>The list filter of a form's screen (read state, workflow status).</summary>
public sealed record InboxFilter(string? Read, LeadStatus? Status)
{
    public const string UnreadKey = "unread";
    public const string ReadKey = "read";

    /// <summary>The filter from the query; unknown values are dropped (never echoed).</summary>
    public static InboxFilter Parse(string? read, string? status) =>
        new(read is UnreadKey or ReadKey ? read : null, LeadStatuses.Parse(status));

    public object Route(int? page = null) => new
    {
        read = Read,
        status = Status is { } s ? LeadStatuses.Key(s) : null,
        page = page > 1 ? page : null,
    };

    public string? StatusKey => Status is { } s ? LeadStatuses.Key(s) : null;
}

/// <summary>One row of a form's list.</summary>
public sealed class InboxRow
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Email { get; init; } = "";
    public string? Phone { get; init; }
    public string Summary { get; init; } = "";
    public string Culture { get; init; } = "";
    public bool IsRead { get; init; }
    public LeadStatus Status { get; init; }
    public bool HasNote { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <param name="Controller">The screen's controller name: every URL of the views is /Admin/{Controller}/….</param>
public sealed record InboxIndexVm(string Controller, string Title, PagedListViewModel<InboxRow> List, InboxFilter Filter);

/// <param name="HasConsent">The form has a consent checkbox (all but the quick registration): the consent row is shown.</param>
/// <param name="Utm">The UTM values that are set (the block is hidden when empty).</param>
public sealed record InboxDetailVm(string Controller, string Title, int Id, string Name, bool IsRead, LeadStatus Status,
    string? AdminNote, DateTime CreatedAt, DateTime? ConsentAt, bool HasConsent, string Culture, IReadOnlyList<LeadField> Fields,
    IReadOnlyList<LeadField> Utm, InboxFilter Back, int? Page);

/// <summary>One labelled value of a detail screen (<paramref name="Ltr"/>: an email, phone, URL or id).</summary>
public sealed record LeadField(string Label, string? Value, bool Ltr);

/// <summary>POST /Admin/{Form}/Update: the row id, its new status and its internal note (+ the list filter to return to).</summary>
public sealed class InboxUpdateInput
{
    public int Id { get; set; }

    [Required(ErrorMessage = MessageKeys.ValueRequiredNoField)]
    public string? Status { get; set; }

    [Display(Name = MessageKeys.Fields.AdminNote)]
    [StringLength(LeadLimits.NoteMax, ErrorMessage = MessageKeys.MaxLength)]
    public string? AdminNote { get; set; }

    public string? ListRead { get; set; }
    public string? ListStatus { get; set; }
    public int? ListPage { get; set; }
}
