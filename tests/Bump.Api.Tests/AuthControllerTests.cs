using Bump.Api.Operators;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bump.Api.Tests;

/// <summary>Signing in, with the broker stood in for.</summary>
public sealed class AuthControllerTests
{
    private readonly OperatorSettings _settings = OperatorSessionTests.OneCompany();
    private readonly DefaultHttpContext _http = new();

    [Fact]
    public void Signing_in_sends_the_browser_to_the_broker()
    {
        var redirect = Assert.IsType<RedirectResult>(Controller().SignIn());

        Assert.Equal(_settings.Broker.SignInUrl(), redirect.Url);
        Assert.Equal(0, _http.Response.Headers.SetCookie.Count);
    }

    [Theory]
    [InlineData("ticket-ana", true)]
    [InlineData("ticket-stranger", false)]
    public async Task A_good_ticket_begins_a_session_for_anyone_and_makes_an_operator_of_no_one(string ticket, bool isOperator)
    {
        var redirect = Assert.IsType<RedirectResult>(await Controller().Ticket(ticket, default));
        Assert.Equal("/home", redirect.Url);

        var cookie = Assert.Single(_http.Response.Headers.SetCookie)!;
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);

        var token = cookie.Split(';')[0][(OperatorSession.CookieName.Length + 1)..];
        var session = OperatorSession.Read(token, DateTimeOffset.UtcNow, _settings.SessionSecret)!;
        Assert.Equal("acme", session.Company);
        Assert.Equal(isOperator, _settings.IsOperator(session.Company, session.Email));
    }

    [Theory]
    [InlineData("made-up", 401)]
    [InlineData(null, 400)]
    public async Task A_bad_ticket_begins_nothing(string? ticket, int status)
    {
        var refused = Assert.IsType<ObjectResult>(await Controller().Ticket(ticket, default));

        Assert.Equal(status, refused.StatusCode);
        Assert.Equal(0, _http.Response.Headers.SetCookie.Count);
    }

    [Fact]
    public async Task Without_a_broker_nobody_signs_in()
    {
        _settings.Broker = new BrokerSettings();

        Assert.Equal(404, Assert.IsType<ObjectResult>(Controller().SignIn()).StatusCode);
        Assert.Equal(404, Assert.IsType<ObjectResult>(await Controller().Ticket("ticket-ana", default)).StatusCode);
    }

    private AuthController Controller() => new(
        _settings, new ReleaseSettings { Environment = "test" }, new Redeemer(), TimeProvider.System,
        NullLogger<AuthController>.Instance)
    {
        ControllerContext = new ControllerContext { HttpContext = _http }
    };

    private sealed class Redeemer : ITicketRedeemer
    {
        public Task<string?> RedeemAsync(string ticket, CancellationToken ct = default) =>
            Task.FromResult(ticket switch
            {
                "ticket-ana" => "ana@example.org",
                "ticket-stranger" => "stranger@example.org",
                _ => null
            });
    }
}
