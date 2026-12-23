using System.Security.Cryptography;
using System.Text;
using Bump.Api.Operators;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Net.Http.Headers;

namespace Bump.Api;

/// <summary>
/// MVC authorization filter that guards <c>/api/apps</c>.
///
/// Two paths are accepted:
///   1. Bearer key in the <c>Authorization</c> header (from app SDKs and CLIs).
///      Keys come from <c>Bump:Api:Security:Apps:ClientSecrets</c>. Always allowed.
///   2. An operator's session, but only on safe methods (GET/HEAD). Lets the
///      React admin UI list/inspect apps without holding a Bearer key.
///
/// Bearer comparisons run <see cref="CryptographicOperations.FixedTimeEquals"/>
/// against every configured key so timing cannot leak which key matched.
/// </summary>
public sealed class ApiKeyAuthFilter : IAuthorizationFilter
{
    private const string BearerPrefix = "Bearer ";

    private readonly byte[][] _keys;
    private readonly ILogger<ApiKeyAuthFilter> _logger;

    public ApiKeyAuthFilter(
        IConfiguration config,
        ILogger<ApiKeyAuthFilter> logger)
    {
        _logger = logger;

        var configured = config.GetSection("Bump:Api:Security:Apps:ClientSecrets").Get<string[]>() ?? Array.Empty<string>();
        _keys = configured
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => Encoding.UTF8.GetBytes(k))
            .ToArray();

        if (_keys.Length == 0)
        {
            _logger.LogWarning("No API keys configured. /api/apps will only accept an operator's session, for safe methods.");
        }
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;

        // 1) Bearer key path.
        if (request.Headers.TryGetValue(HeaderNames.Authorization, out var header))
        {
            var value = header.ToString();
            if (!value.StartsWith(BearerPrefix, StringComparison.Ordinal))
            {
                context.Result = JsonResults.Unauthorized("Authorization header must use the Bearer scheme.").AsAction();
                return;
            }

            var token = value[BearerPrefix.Length..].Trim();
            var tokenBytes = Encoding.UTF8.GetBytes(token);

            var matched = 0;
            foreach (var keyBytes in _keys)
            {
                matched |= CryptographicOperations.FixedTimeEquals(tokenBytes, keyBytes) ? 1 : 0;
            }

            if (matched == 0)
            {
                context.Result = JsonResults.Unauthorized("Invalid API key.").AsAction();
            }
            return;
        }

        // 2) Operator session: safe methods only.
        var method = request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method))
        {
            context.Result = OperatorAuthenticationHandler.Refusal(context.HttpContext.User)?.AsAction();
            return;
        }

        context.Result = JsonResults.Unauthorized("Authentication required.").AsAction();
    }
}

/// <summary>Attribute placement for <see cref="ApiKeyAuthFilter"/> on apps controllers.</summary>
public sealed class ApiKeyAuthorizeAttribute : ServiceFilterAttribute
{
    public ApiKeyAuthorizeAttribute() : base(typeof(ApiKeyAuthFilter)) { }
}
