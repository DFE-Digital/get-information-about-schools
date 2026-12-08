using System;
using Microsoft.Extensions.Configuration;

namespace Edubase.Web.UI.App_Start;

public sealed class CoreAuthenticationSettings
{
    public const string SamlScheme = "Saml2";
    public const string ExternalCookieScheme = "ExternalCookie";
    public string Mode { get; }
    public bool Enabled => Mode != "Disabled";
    public bool IsSimulator => Mode == "Simulator";
    public string EntityId { get; }
    public Uri CallbackUrl { get; }
    public Uri PublicOrigin { get; }
    public string MetadataLocation { get; }
    public string IdentityProviderEntityId { get; }
    public string FederationLocation { get; }

    public CoreAuthenticationSettings(IConfiguration configuration)
    {
        Mode = configuration["AuthenticationMode"] ?? "Disabled";
        if (Mode != "Disabled" && Mode != "SecureAccess" && Mode != "Simulator")
        {
            throw new InvalidOperationException("AuthenticationMode must be Disabled, SecureAccess or Simulator.");
        }

        if (!Enabled) return;

        CallbackUrl = RequireWebUri(configuration["ExternalAuthDefaultCallbackUrl"], "ExternalAuthDefaultCallbackUrl");
        if (CallbackUrl.AbsolutePath != "/Account/ExternalLoginCallback" ||
            !string.IsNullOrEmpty(CallbackUrl.Query) || !string.IsNullOrEmpty(CallbackUrl.Fragment))
        {
            throw new InvalidOperationException("ExternalAuthDefaultCallbackUrl must point to /Account/ExternalLoginCallback without query or fragment.");
        }
        if (!string.IsNullOrWhiteSpace(configuration["PublicOrigin"]))
        {
            PublicOrigin = RequireWebUri(configuration["PublicOrigin"], "PublicOrigin");
            if (PublicOrigin.GetLeftPart(UriPartial.Authority) != CallbackUrl.GetLeftPart(UriPartial.Authority))
            {
                throw new InvalidOperationException("PublicOrigin and ExternalAuthDefaultCallbackUrl must have the same origin.");
            }
        }

        EntityId = configuration["ApplicationIdpEntityId"];
        if (IsSimulator)
        {
            if (string.IsNullOrWhiteSpace(EntityId)) EntityId = "http://edubase.gov";
            var simulatorUri = configuration["SASimulatorUri"];
            var simulatorGuid = configuration["SASimulatorGuid"] ?? string.Empty;
            if (!Uri.TryCreate(simulatorUri + simulatorGuid, UriKind.Absolute, out var simulator) ||
                (simulator.Scheme != Uri.UriSchemeHttps && !simulator.IsFile &&
                 !(simulator.Scheme == Uri.UriSchemeHttp && simulator.IsLoopback)))
            {
                throw new InvalidOperationException("SASimulatorUri plus SASimulatorGuid must be an absolute HTTPS, loopback HTTP or file URI.");
            }
            var root = simulator.AbsoluteUri.TrimEnd('/');
            IdentityProviderEntityId = root + "/Metadata";
            MetadataLocation = simulator.IsFile ? new Uri(IdentityProviderEntityId).LocalPath : IdentityProviderEntityId;
            FederationLocation = simulator.IsFile ? new Uri(root + "/Federation").LocalPath : root + "/Federation";
        }
        else
        {
            if (!Uri.TryCreate(EntityId, UriKind.Absolute, out _))
            {
                throw new InvalidOperationException("ApplicationIdpEntityId must be an absolute entity identifier.");
            }
            MetadataLocation = RequireWebUri(configuration["MetadataLocation"], "MetadataLocation").AbsoluteUri;
            IdentityProviderEntityId = MetadataLocation;
        }
    }

    private static Uri RequireWebUri(string value, string key)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new InvalidOperationException(key + " must be an absolute HTTPS URL without embedded credentials.");
        }
        return uri;
    }
}
