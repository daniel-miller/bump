using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Net.Http.Headers;

namespace Bump.Api.Operators;

/// <summary>
/// Refuses a change made with an operator's session that does not carry the header the web app
/// sends with every one.
/// </summary>
/// <remarks>
/// An operator's session is a cookie, and a browser attaches a cookie to a request that some
/// other page started. SameSite stops that from another site, but not from another site
/// under the same registrable domain. A page cannot add a header of its own to a cross-origin
/// request without the browser asking this API first, and this API allows only the origins at
/// <c>Bump:Api:AllowedOrigins</c>, so the header is proof the request came from the web app.
/// <para>
/// Registered for every action, so a new endpoint is covered without being told to be. A
/// request with no session, or one that presents a bearer key, has nothing to borrow and
/// passes through.
/// </para>
/// </remarks>
public sealed class FromTheWebAppFilter : IAuthorizationFilter
{
    public const string Header = "X-Bump-Request";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;

        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
            return;

        if (!request.Cookies.ContainsKey(OperatorSession.CookieName)
            || request.Headers.ContainsKey(HeaderNames.Authorization)
            || request.Headers.ContainsKey(Header))
            return;

        context.Result = JsonResults.BadRequest(
            "That request did not come from the web app",
            $"A change made as an operator carries the {Header} header.").AsAction();
    }
}
