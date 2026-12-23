using System.Security.Claims;
using System.Text.Encodings.Web;
using Bump.Api.Operators;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Bump.Api.Tests;

/// <summary>
/// What a session opens. The identity provider vouches for everyone at the company, so being
/// signed in must open nothing by itself. Ana is an operator; the stranger is on no list.
/// </summary>
public sealed class OperatorAccessTests
{
    private readonly OperatorSettings _settings = OperatorSessionTests.OneCompany();

    [Fact]
    public async Task An_operator_reads_and_changes_problems()
    {
        Assert.Null(await Problems("GET", "acme", "ana@example.org"));
        Assert.Null(await Problems("DELETE", "acme", "ana@example.org"));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Someone_not_on_the_list_neither_reads_nor_changes_problems(string method) =>
        Assert.Equal(403, await Problems(method, "acme", "stranger@example.org"));

    [Fact]
    public async Task A_session_another_company_vouched_for_opens_nothing() =>
        Assert.Equal(403, await Problems("GET", "globex", "ana@example.org"));

    [Fact]
    public async Task Nobody_signed_in_is_asked_to_sign_in() =>
        Assert.Equal(401, await Problems("GET", null, null));

    [Fact]
    public async Task Someone_taken_off_the_list_loses_access_while_their_session_lasts()
    {
        Assert.Null(await Problems("GET", "acme", "ana@example.org"));

        _settings.Allowed.Remove("ana@example.org");

        Assert.Equal(403, await Problems("GET", "acme", "ana@example.org"));
    }

    [Fact]
    public async Task An_operator_reads_apps_and_changes_them_only_with_a_key()
    {
        Assert.Null(await Apps("GET", "acme", "ana@example.org"));
        Assert.Equal(401, await Apps("POST", "acme", "ana@example.org"));
        Assert.Equal(403, await Apps("GET", "acme", "stranger@example.org"));
    }

    // ── The web app's header ─────────────────────────────────────────────────

    [Fact]
    public void A_change_with_a_session_needs_the_web_apps_header()
    {
        Assert.Equal(400, FromTheWebApp("DELETE", session: true));
        Assert.Null(FromTheWebApp("DELETE", session: true, FromTheWebAppFilter.Header));
    }

    [Fact]
    public void Reading_a_bearer_key_and_no_session_at_all_need_no_header()
    {
        Assert.Null(FromTheWebApp("GET", session: true));
        Assert.Null(FromTheWebApp("POST", session: true, "Authorization"));
        Assert.Null(FromTheWebApp("POST", session: false));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private async Task<int?> Problems(string method, string? company, string? email)
    {
        var context = await Request(method, company, email);
        new ProblemsAuthFilter(Keys(), NullLogger<ProblemsAuthFilter>.Instance).OnAuthorization(context);
        return await Status(context);
    }

    private async Task<int?> Apps(string method, string? company, string? email)
    {
        var context = await Request(method, company, email);
        new ApiKeyAuthFilter(Keys(), NullLogger<ApiKeyAuthFilter>.Instance).OnAuthorization(context);
        return await Status(context);
    }

    private static int? FromTheWebApp(string method, bool session, string? header = null)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = method;
        if (session) http.Request.Headers.Cookie = $"{OperatorSession.CookieName}=anything";
        if (header is not null) http.Request.Headers[header] = "1";

        var context = Context(http);
        new FromTheWebAppFilter().OnAuthorization(context);
        return Status(context).GetAwaiter().GetResult();
    }

    /// <summary>A request that has been through the real handler, as the pipeline puts it.</summary>
    private async Task<AuthorizationFilterContext> Request(string method, string? company, string? email)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = method;

        if (company is not null && email is not null)
        {
            var token = OperatorSession.Create(
                company, email, DateTimeOffset.UtcNow.AddHours(1), _settings.SessionSecret);
            http.Request.Headers.Cookie = $"{OperatorSession.CookieName}={token}";
        }

        var handler = new OperatorAuthenticationHandler(
            new Monitor(), NullLoggerFactory.Instance, UrlEncoder.Default, _settings, TimeProvider.System);
        await handler.InitializeAsync(
            new AuthenticationScheme(OperatorAuthenticationHandler.SchemeName, null, typeof(OperatorAuthenticationHandler)), http);

        var result = await handler.AuthenticateAsync();
        http.User = result.Principal ?? new ClaimsPrincipal(new ClaimsIdentity());
        return Context(http);
    }

    private static AuthorizationFilterContext Context(HttpContext http) =>
        new(new ActionContext(http, new RouteData(), new ActionDescriptor()), []);

    /// <summary>The status a refused request is answered with, or null for one let through.</summary>
    private static async Task<int?> Status(AuthorizationFilterContext context)
    {
        if (context.Result is null) return null;
        await context.Result.ExecuteResultAsync(context);
        return context.HttpContext.Response.StatusCode;
    }

    private static IConfiguration Keys() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Bump:Api:Hosting:ClientSecret"] = "reporter-key",
            ["Bump:Api:Security:Apps:ClientSecrets:0"] = "apps-key",
        })
        .Build();

    private sealed class Monitor : IOptionsMonitor<AuthenticationSchemeOptions>
    {
        public AuthenticationSchemeOptions CurrentValue { get; } = new();

        public AuthenticationSchemeOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<AuthenticationSchemeOptions, string?> listener) => null;
    }
}
