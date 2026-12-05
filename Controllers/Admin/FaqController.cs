using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Models;
using InnovestHolding.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Controllers.Admin;

public class FaqController : AdminControllerBase
{
    private const string CreateView = "~/Views/Admin/Faq/Create.cshtml";
    private const string EditView = "~/Views/Admin/Faq/Edit.cshtml";
    private readonly AppDbContext _db;

    public FaqController(AppDbContext db) => _db = db;

    public const string ScopeFilterKey = "FaqScopeFilter";

    /// <summary>The list; <paramref name="scope"/> (a <see cref="FaqScopes"/> value) filters it, anything else = all.</summary>
    public async Task<IActionResult> Index(string? scope)
    {
        var filter = FaqScopes.IsValid(scope) ? scope : null;
        ViewData[ScopeFilterKey] = filter;
        var query = _db.Faqs.AsNoTracking();
        if (filter is not null) query = query.Where(f => f.Scope == filter);
        return View("~/Views/Admin/Faq/Index.cshtml", await query.OrderBy(f => f.SortOrder).ToListAsync());
    }

    public IActionResult Create(string? scope) =>
        View(CreateView, new FaqInput { Scope = FaqScopes.IsValid(scope) ? scope : FaqScopes.General });

    [HttpPost]
    public async Task<IActionResult> Create(FaqInput input)
    {
        CheckScope(input);
        if (!ModelState.IsValid)
            return View(CreateView, input);

        var item = new Faq { SortOrder = (await _db.Faqs.MaxAsync(f => (int?)f.SortOrder) ?? 0) + 1 };
        Map(input, item);
        _db.Faqs.Add(item);
        if (item.Scope == FaqScopes.Forum) await PageStamps.TouchAsync(_db, PageKeys.Forum);
        await _db.SaveChangesAsync();
        TempData["Success"] = L(MessageKeys.Admin.FaqAdded);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var item = await _db.Faqs.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        if (item == null) return NotFound();
        return View(EditView, new FaqEditInput
        {
            Id = item.Id,
            QuestionAr = item.QuestionAr,
            QuestionEn = item.QuestionEn,
            AnswerAr = item.AnswerAr,
            AnswerEn = item.AnswerEn,
            IsActive = item.IsActive,
            SortOrder = item.SortOrder,
            Scope = item.Scope,
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(FaqEditInput input)
    {
        CheckScope(input);
        if (!ModelState.IsValid)
            return View(EditView, input);

        var item = await _db.Faqs.FindAsync(input.Id);
        if (item == null) return NotFound();

        var wasForum = item.Scope == FaqScopes.Forum;
        Map(input, item);
        item.SortOrder = input.SortOrder;
        if (wasForum || item.Scope == FaqScopes.Forum) await PageStamps.TouchAsync(_db, PageKeys.Forum);

        await _db.SaveChangesAsync();
        TempData["Success"] = L(MessageKeys.Admin.FaqUpdated);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.Faqs.FindAsync(id);
        if (item != null)
        {
            _db.Faqs.Remove(item);
            if (item.Scope == FaqScopes.Forum) await PageStamps.TouchAsync(_db, PageKeys.Forum);
            await _db.SaveChangesAsync();
            TempData["Success"] = L(MessageKeys.Admin.FaqDeleted);
        }
        return RedirectToAction(nameof(Index));
    }

    private static void Map(FaqInput input, Faq item)
    {
        item.QuestionAr = input.QuestionAr!.Trim();
        item.QuestionEn = Optional(input.QuestionEn);
        item.AnswerAr = input.AnswerAr!.Trim();
        item.AnswerEn = Optional(input.AnswerEn);
        item.IsActive = input.IsActive;
        item.Scope = string.IsNullOrWhiteSpace(input.Scope) ? FaqScopes.General : input.Scope.Trim();
    }

    /// <summary>A posted scope must be one of <see cref="FaqScopes.All"/> (a whitelist; empty = general).</summary>
    private void CheckScope(FaqInput input)
    {
        if (!string.IsNullOrWhiteSpace(input.Scope) && !FaqScopes.IsValid(input.Scope.Trim()))
            ModelState.AddModelError(nameof(input.Scope), L(MessageKeys.AdminLanding.FaqScopeInvalid));
    }
}
