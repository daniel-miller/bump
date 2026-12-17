using System.Reflection;
using Bump.Api.Auth;
using Bump.Api.Services;
using Bump.Api.Services.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace Bump.Api.Tests;

// The global status names every owner and service, so only an admin may read it. An owner's board
// is public, so it stays reachable without a session.
public class StatusAccessTests
{
    private static AuthorizeAttribute? AuthorizeOn(string action) =>
        typeof(StatusController).GetMethod(action)!.GetCustomAttribute<AuthorizeAttribute>();

    [Fact]
    public void TheGlobalStatus_NeedsAnAdminSession()
    {
        var authorize = AuthorizeOn(nameof(StatusController.Get));

        Assert.NotNull(authorize);
        Assert.Equal("admin", authorize.Roles);
        Assert.Equal(SessionAuthHandler.SchemeName, authorize.AuthenticationSchemes);
    }

    [Theory]
    [InlineData(nameof(StatusController.GetForOwner))]
    [InlineData(nameof(StatusController.Site))]
    [InlineData(nameof(StatusController.AnnouncementsForOwner))]
    public void AnOwnerBoard_StaysPublic(string action)
    {
        Assert.Null(AuthorizeOn(action));
        Assert.Null(typeof(StatusController).GetCustomAttribute<AuthorizeAttribute>());
    }

    // A handle that no longer resolves must not reach the composer, where no owner means every owner.
    [Fact]
    public void TheComposer_TakesAnOwnerRatherThanAHandle()
    {
        var scope = typeof(StatusComposer).GetMethod(nameof(StatusComposer.ComposeAsync))!.GetParameters()[0];

        Assert.Equal(typeof(Owner), scope.ParameterType);
    }
}
