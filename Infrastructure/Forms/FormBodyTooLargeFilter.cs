using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace InnovestHolding.Infrastructure.Forms;

/// <summary>
/// F13b QA B2: a public form body over its [RequestSizeLimit] answers 413 (contract §5), not 400. The server throws
/// BadHttpRequestException (413) at the read that crosses the limit; the antiforgery filter is the first to read the form
/// and turns every read failure (an IOException) into an antiforgery failure, i.e. an empty 400. This filter runs before it
/// (lower Order), on [JsonFormEndpoint] actions only: it reads the form first, so a too-large body ends here as 413 and a
/// normal body is buffered for the antiforgery filter and model binding (ReadFormAsync caches the form).
/// </summary>
public sealed class FormBodyTooLargeFilter : IAsyncAuthorizationFilter, IOrderedFilter
{
    // AutoValidateAntiforgeryTokenAttribute has Order 1000; authorization filters run in ascending Order.
    public int Order => -1000;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;
        if (!request.HasFormContentType) return;
        if (context.ActionDescriptor.EndpointMetadata.OfType<JsonFormEndpointAttribute>().FirstOrDefault() is null) return;
        try
        {
            await request.ReadFormAsync(context.HttpContext.RequestAborted);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
        }
        // Any other read failure is left to the antiforgery filter, which answers it as before (400).
        catch (Exception ex) when (ex is IOException or InvalidDataException) { }
    }
}
