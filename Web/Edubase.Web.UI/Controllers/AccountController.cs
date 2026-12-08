using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Edubase.Common;
using Edubase.Data.Repositories;
using Edubase.Services.Exceptions;
using Edubase.Services.Security;
using Edubase.Services.Security.ClaimsIdentityConverters;
using Edubase.Services.Texuna;
using Edubase.Web.UI.App_Start;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Edubase.Web.UI.Controllers
{
    [Route("Account")]
    public class AccountController : Controller
    {
        private readonly ISecurityService _securityService;
        private readonly IUserPreferenceRepository _userPreferenceRepository;
        private readonly ITokenRepository _tokenRepository;
        private readonly CoreAuthenticationSettings _authentication;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            ISecurityService securityService,
            IUserPreferenceRepository userPreferenceRepository,
            ITokenRepository tokenRepository,
            CoreAuthenticationSettings authentication,
            ILogger<AccountController> logger)
        {
            _securityService = securityService;
            _userPreferenceRepository = userPreferenceRepository;
            _tokenRepository = tokenRepository;
            _authentication = authentication;
            _logger = logger;
        }

        [HttpGet(nameof(Login))]
        [AllowAnonymous]
        public IActionResult Login(string returnUrl)
        {
            if (!_authentication.Enabled)
            {
                _logger.LogWarning("Sign-in was requested while AuthenticationMode is Disabled.");
                return StatusCode(503, "Sign-in is not configured for this environment.");
            }
            var redirectUri = Url.Action(nameof(ExternalLoginCallback), "Account", new { ReturnUrl = returnUrl.Clean() ?? "/" });
            return Challenge(new AuthenticationProperties { RedirectUri = redirectUri }, CoreAuthenticationSettings.SamlScheme);
        }

        [HttpGet(nameof(ExternalLoginCallback))]
        [AllowAnonymous]
        public async Task<IActionResult> ExternalLoginCallback(string returnUrl)
        {
            var authResult = await HttpContext.AuthenticateAsync(CoreAuthenticationSettings.ExternalCookieScheme);
            var principal = authResult?.Principal;
            if (!_authentication.Enabled || authResult?.Succeeded != true || principal?.Identity is not ClaimsIdentity { IsAuthenticated: true } identity)
            {
                _logger.LogWarning("External sign-in callback had no valid external authentication ticket.");
                await HttpContext.SignOutAsync(CoreAuthenticationSettings.ExternalCookieScheme);
                return RedirectToAction("LoginFailed", "Unauthorized", new { area = "" });
            }

            await HttpContext.SignOutAsync(CoreAuthenticationSettings.ExternalCookieScheme);
            try
            {
                identity = _authentication.IsSimulator
                    ? new StubClaimsIdConverter().Convert(identity)
                    : new SecureAccessClaimsIdConverter().Convert(identity);
            }
            catch (EduSecurityException)
            {
                _logger.LogWarning("External sign-in identity did not contain a valid required user-ID claim.");
                return RedirectToAction("LoginFailed", "Unauthorized", new { area = "" });
            }

            principal = new ClaimsPrincipal(identity);
            var roles = await _securityService.GetRolesAsync(principal);
            identity.AddClaims(roles.Select(x => new Claim(ClaimTypes.Role, x)));

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties());

            return await GetLandingPage(principal);
        }

        private async Task<IActionResult> GetLandingPage(ClaimsPrincipal principal)
        {
            var searchToken = (await _userPreferenceRepository.GetAsync(principal.GetUserId()))?.SavedSearchToken;
            if (searchToken != null && (await _tokenRepository.GetAsync(searchToken)) != null)
            {
                TempData["SavedToken"] = searchToken;
                TempData["UserId"] = principal.GetUserId();
                return Redirect(string.Concat(Url.RouteUrl("EstabSearch"), "?tok=", searchToken));
            }

            if (principal.IsInRole(EdubaseRoles.ESTABLISHMENT))
            {
                var urn = await _securityService.GetMyEstablishmentUrn(principal);
                if (urn.HasValue)
                {
                    return RedirectToRoute("EstabDetails", new { id = urn });
                }
            }
            else if (principal.IsInRole(EdubaseRoles.EDUBASE_GROUP_MAT) || principal.IsInRole(EdubaseRoles.SSAT))
            {
                var uid = await _securityService.GetMyMATUId(principal);
                if (uid.HasValue)
                {
                    return RedirectToRoute("GroupDetails", new { id = uid });
                }
            }

            return RedirectToAction("Index", "Home");
        }

        [HttpGet(nameof(LogOff))]
        public async Task<IActionResult> LogOff(string returnUrl)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme, new AuthenticationProperties { RedirectUri = "/" });
            await HttpContext.SignOutAsync(CoreAuthenticationSettings.ExternalCookieScheme);
            return Redirect("/");
        }
    }
}
