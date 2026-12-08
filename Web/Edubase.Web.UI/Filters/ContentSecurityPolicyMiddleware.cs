using System;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Edubase.Web.UI.Filters
{
    public sealed class ContentSecurityPolicyMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly string _policy;

        public ContentSecurityPolicyMiddleware(RequestDelegate next, IConfiguration configuration)
        {
            _next = next;
            _policy = configuration["AppSettings:Content-Security-Policy"]
                ?? throw new InvalidOperationException("Content security policy is not configured.");
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            context.Items["ScriptNonce"] = nonce;

            var securityPolicy = _policy.Replace("nonce-inject", $"nonce-{nonce}");
            context.Response.Headers["Content-Security-Policy"] = securityPolicy;
            context.Response.Headers["X-Content-Security-Policy"] = securityPolicy;

            await _next(context);
        }
    }
}
