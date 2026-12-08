using System.Security.Claims;
using Edubase.Web.UI.App_Start;
using Edubase.Web.UI.Filters;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Edubase.Web.UIUnitTests.App_Start;

public class CoreAuthorizationTests
{
    [Fact]
    public void AnonymousAuthorizationRedirectsThroughLoginRatherThanExternalCallback()
    {
        var context = Context(new ClaimsPrincipal(new ClaimsIdentity()));
        context.HttpContext.Request.Path = "/Establishments/Edit";
        context.HttpContext.Request.QueryString = new QueryString("?id=100001");

        new EdubaseAuthorizeAttribute().OnAuthorization(context);

        Assert.Equal("/Account/Login?ReturnUrl=%2FEstablishments%2FEdit%3Fid%3D100001", Assert.IsType<RedirectResult>(context.Result).Url);
    }

    [Theory]
    [InlineData("permitted", true)]
    [InlineData("unrelated", false)]
    public void AuthenticatedAuthorizationRetainsRoleRestrictions(string role, bool permitted)
    {
        var context = Context(new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, role) }, "Cookies")));

        new EdubaseAuthorizeAttribute { Roles = " permitted, another " }.OnAuthorization(context);

        if (permitted) Assert.Null(context.Result);
        else Assert.IsType<ForbidResult>(context.Result);
    }

    [Fact]
    public void AllowAnonymousDoesNotStartAnAuthenticationChallenge()
    {
        var context = Context(new ClaimsPrincipal(new ClaimsIdentity()));
        context.ActionDescriptor.EndpointMetadata = new List<object> { new AllowAnonymousAttribute() };

        new EdubaseAuthorizeAttribute().OnAuthorization(context);

        Assert.Null(context.Result);
    }

    [Theory]
    [InlineData("Cookies", 59)]
    [InlineData("ExternalCookie", 5)]
    public async Task CookiesAreAcceptedBeforeAndRejectedAfterTheirConfiguredLifetime(string scheme, int minutes)
    {
        var clock = new AuthenticationClock();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddWebUiAuthentication(new ConfigurationBuilder().Build(), TimeSpan.FromMinutes(59));
        services.ConfigureAll<CookieAuthenticationOptions>(options => options.TimeProvider = clock);
        using var provider = services.BuildServiceProvider();
        string cookie;
        using (var scope = provider.CreateScope())
        {
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            http.Request.Scheme = "https";
            await http.SignInAsync(scheme, new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "test-user") }, "test")));
            cookie = http.Response.Headers.SetCookie.ToString().Split(';')[0];
        }
        clock.Now += TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(1);
        Assert.True((await AuthenticateCookie(provider, scheme, cookie)).Succeeded);
        clock.Now += TimeSpan.FromSeconds(2);
        var expired = await AuthenticateCookie(provider, scheme, cookie);
        Assert.False(expired.Succeeded);
        Assert.Null(expired.Principal);
    }

    private static async Task<AuthenticateResult> AuthenticateCookie(ServiceProvider provider, string scheme, string cookie)
    {
        using var scope = provider.CreateScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Request.Scheme = "https";
        http.Request.Headers.Cookie = cookie;
        return await http.AuthenticateAsync(scheme);
    }

    private static AuthorizationFilterContext Context(ClaimsPrincipal principal) => new(
        new ActionContext(new DefaultHttpContext { User = principal }, new RouteData(), new ActionDescriptor(), new ModelStateDictionary()),
        new List<IFilterMetadata>());

    private sealed class AuthenticationClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
