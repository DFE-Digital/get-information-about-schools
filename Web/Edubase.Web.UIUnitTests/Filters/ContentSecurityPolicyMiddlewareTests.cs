using System.Collections.Generic;
using System.Threading.Tasks;
using Edubase.Web.UI.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Edubase.Web.UIUnitTests.Filters
{
    public class ContentSecurityPolicyMiddlewareTests
    {
        [Fact]
        public async Task InvokeAsync_UsesTheRequestNonceInThePolicy()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string>
                {
                    ["AppSettings:Content-Security-Policy"] = "default-src 'self'; script-src 'self' 'nonce-inject';"
                })
                .Build();

            var firstContext = new DefaultHttpContext();
            var secondContext = new DefaultHttpContext();
            var middleware = new ContentSecurityPolicyMiddleware(context =>
            {
                Assert.False(string.IsNullOrEmpty(context.Items["ScriptNonce"] as string));
                return Task.CompletedTask;
            }, configuration);

            await middleware.InvokeAsync(firstContext);
            await middleware.InvokeAsync(secondContext);

            var firstNonce = (string)firstContext.Items["ScriptNonce"];
            var secondNonce = (string)secondContext.Items["ScriptNonce"];

            Assert.Equal($"default-src 'self'; script-src 'self' 'nonce-{firstNonce}';", firstContext.Response.Headers["Content-Security-Policy"].ToString());
            Assert.Equal(firstContext.Response.Headers["Content-Security-Policy"].ToString(), firstContext.Response.Headers["X-Content-Security-Policy"].ToString());
            Assert.NotEqual(firstNonce, secondNonce);
        }
    }
}
