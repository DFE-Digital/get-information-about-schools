using System;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Sustainsys.Saml2;
using Sustainsys.Saml2.AspNetCore2;
using Sustainsys.Saml2.Metadata;
using Sustainsys.Saml2.WebSso;

namespace Edubase.Web.UI.App_Start;

public static class CoreAuthenticationServiceRegistration
{
    public static void AddWebUiAuthentication(this IServiceCollection services, IConfiguration configuration, TimeSpan sessionExpireTimeSpan)
    {
        var settings = new CoreAuthenticationSettings(configuration);
        services.AddSingleton(settings);
        var authentication = services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = ".AspNet.ApplicationCookie";
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Unauthorized";
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = sessionExpireTimeSpan;
                options.SlidingExpiration = true;
            })
            .AddCookie(CoreAuthenticationSettings.ExternalCookieScheme, options =>
            {
                options.Cookie.Name = ".AspNet.ExternalCookie";
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                options.SlidingExpiration = false;
            });

        if (!settings.Enabled) return;

        authentication.AddSaml2(CoreAuthenticationSettings.SamlScheme, _ => { });
        services.AddOptions<Saml2Options>(CoreAuthenticationSettings.SamlScheme)
            .Configure<IHostEnvironment>((options, environment) =>
            {
                if (settings.IsSimulator && !environment.IsDevelopment())
                {
                    throw new InvalidOperationException("Simulator authentication is permitted only in the Development hosting environment.");
                }

                options.SignInScheme = CoreAuthenticationSettings.ExternalCookieScheme;
                options.SignOutScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.SPOptions.EntityId = new EntityId(settings.EntityId);
                options.SPOptions.ReturnUrl = settings.CallbackUrl;
                options.SPOptions.PublicOrigin = settings.PublicOrigin;
                options.SPOptions.MinIncomingSigningAlgorithm = settings.IsSimulator
                    ? "http://www.w3.org/2000/09/xmldsig#rsa-sha1"
                    : "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256";
                options.SPOptions.OutboundSigningAlgorithm = "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256";
                var provider = new IdentityProvider(new EntityId(settings.IdentityProviderEntityId), options.SPOptions)
                {
                    AllowUnsolicitedAuthnResponse = false,
                    DisableOutboundLogoutRequests = true,
                    Binding = Saml2BindingType.HttpRedirect,
                    MetadataLocation = settings.MetadataLocation
                };
                options.IdentityProviders.Add(provider);
                if (settings.IsSimulator)
                {
                    var federation = new Federation(settings.FederationLocation, false, options);
                    if (federation.MetadataValidUntil <= DateTime.UtcNow)
                    {
                        throw new InvalidOperationException("Simulator federation metadata could not be loaded or is expired.");
                    }
                    foreach (var identityProvider in options.IdentityProviders.KnownIdentityProviders)
                    {
                        identityProvider.DisableOutboundLogoutRequests = true;
                    }
                }
            }).ValidateOnStart();
    }
}
