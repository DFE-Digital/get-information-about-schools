using System;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Sustainsys.Saml2.Exceptions;

namespace Edubase.Web.UI.App_Start;

public sealed class CoreSamlFailureMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CoreSamlFailureMiddleware> _logger;

    public CoreSamlFailureMiddleware(RequestDelegate next, ILogger<CoreSamlFailureMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception) when (context.Request.Path.StartsWithSegments("/Saml2") &&
            !context.Response.HasStarted &&
            exception is Saml2Exception or SecurityTokenException or XmlException or FormatException)
        {
            _logger.LogWarning("SAML sign-in failed with {FailureType}. Trace identifier: {TraceIdentifier}",
                exception.GetType().Name, context.TraceIdentifier);
            await context.SignOutAsync(CoreAuthenticationSettings.ExternalCookieScheme);
            context.Response.Redirect("/Unauthorized/LoginFailed");
        }
    }
}
