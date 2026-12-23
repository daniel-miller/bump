using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Bump.Api.Operators;

/// <summary>
/// Authenticates a person from the session cookie.
/// </summary>
/// <remarks>
/// The bearer keys that machines present are checked elsewhere, by <see cref="ApiKeyAuthFilter"/>
/// and <see cref="ProblemsAuthFilter"/>. A signed-in person who is not on the list is
/// authenticated and then forbidden, which is the difference between 401 and 403.
/// </remarks>
public sealed class OperatorAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Operator";

    /// <summary>The policy for everything a person sees: signed in, and on the list.</summary>
    public const string Policy = "Operator";

    public const string EmailClaim = "bump:operator_email";
    public const string CompanyClaim = "bump:company";

    /// <summary>When the session ends, in Unix seconds.</summary>
    public const string ExpiresClaim = "bump:session_expires";

    /// <summary>Present for an operator. Absent for a person who is not on the list.</summary>
    public const string OperatorClaim = "bump:operator";

    /// <summary>
    /// Why a caller with no key may not go on, or null for an operator. For the filters that
    /// take a bearer key or a session, which the policy alone cannot express.
    /// </summary>
    public static IResult? Refusal(ClaimsPrincipal user)
    {
        if (user.HasClaim(claim => claim.Type == OperatorClaim)) return null;

        return user.Identity?.IsAuthenticated == true
            ? JsonResults.Forbidden("This address is not on the list of operators.")
            : JsonResults.Unauthorized("Authentication required.");
    }

    private readonly OperatorSettings _settings;
    private readonly TimeProvider _clock;

    public OperatorAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        OperatorSettings settings,
        TimeProvider clock)
        : base(options, logger, encoder)
    {
        _settings = settings;
        _clock = clock;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var signedIn = OperatorSession.Read(
            Request.Cookies[OperatorSession.CookieName], _clock.GetUtcNow(), _settings.SessionSecret);

        if (signedIn is null)
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim>
        {
            new(EmailClaim, signedIn.Email),
            new(CompanyClaim, signedIn.Company),
            new(ExpiresClaim, signedIn.ExpiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
        };

        if (_settings.IsOperator(signedIn.Company, signedIn.Email))
            claims.Add(new Claim(OperatorClaim, "true"));

        var identity = new ClaimsIdentity(claims, SchemeName, EmailClaim, null);

        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
