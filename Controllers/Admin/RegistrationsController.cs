using Microsoft.AspNetCore.Mvc;

namespace InnovestHolding.Controllers.Admin;

/// <summary>
/// The old «التسجيلات» screen listed quick and Forum registrations together. Every form has its own inbox under «الوارد»
/// and there is no all-forms list any more (F13b, Anas: nothing shared), so an old bookmark lands on the dashboard, which
/// links every form's own screen. Admin-only like every admin screen.
/// </summary>
public class RegistrationsController : AdminControllerBase
{
    public IActionResult Index() => Redirect(LeadsController.DashboardUrl);
}
