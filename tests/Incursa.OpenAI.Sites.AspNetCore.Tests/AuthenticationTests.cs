// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

namespace Incursa.OpenAI.Sites.AspNetCore.Tests;

using System.Security.Claims;
using Microsoft.AspNetCore.Http;

public sealed class AuthenticationTests
{
    [Fact]
    public async Task TrustedIdentityAuthenticatesAndSatisfiesAuthorization()
    {
        await using var site = await TestSite.StartAsync(local: false);
        var context = await site.SendAsync("/private", headers: SetIdentity);
        Assert.Equal(200, context.Response.StatusCode);
        Assert.NotNull(context.User.Identity);
        Assert.True(context.User.Identity.IsAuthenticated);
        Assert.Equal("ChatGPTSites", context.User.Identity.AuthenticationType);
        Assert.Equal("42", context.User.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("test@example.test", context.User.FindFirstValue(ClaimTypes.Email));
        Assert.Equal("Zoë 🌍", context.User.Identity.Name);
        Assert.Equal(new ChatGPTUser("42", "test@example.test", "Zoë 🌍"), context.Items["user"]);
    }

    [Fact]
    public async Task AnonymousChallengeIncludesThePathAndQuery()
    {
        await using var site = await TestSite.StartAsync(local: false);
        var context = await site.SendAsync("/private?a=1&b=2", headers: h => h[ChatGPTSitesHeaders.Email] = "partial");
        Assert.Equal(302, context.Response.StatusCode);
        Assert.Equal("/signin-with-chatgpt?return_to=%2Fprivate%3Fa%3D1%26b%3D2", context.Response.Headers.Location.ToString());
        Assert.False(context.Items.ContainsKey("user"));
    }

    [Fact]
    public async Task RepeatedUserIdsAreAmbiguous()
    {
        await using var site = await TestSite.StartAsync(local: false);
        var context = await site.SendAsync("/private", headers: h =>
        {
            SetIdentity(h);
            h.Append(ChatGPTSitesHeaders.UserId, "43");
        });
        Assert.Equal(302, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("/require", "%2Frequire")]
    [InlineData("/require?next=%2Fpage%3Fx%3D1", "%2Fpage%3Fx%3D1")]
    [InlineData("/require?next=%2F%2Fexample.test", "%2F")]
    [InlineData("/require?next=/callback", "%2F")]
    public async Task RequireRedirectsAnonymousRequests(string target, string encoded)
    {
        await using var site = await TestSite.StartAsync(local: false);
        var context = await site.SendAsync(target);
        Assert.Equal(302, context.Response.StatusCode);
        Assert.Equal("/signin-with-chatgpt?return_to=" + encoded, context.Response.Headers.Location.ToString());
        Assert.False(context.Items.ContainsKey("user"));
    }

    [Fact]
    public async Task RequireAndClaimsFallBackToEmailForInvalidName()
    {
        await using var site = await TestSite.StartAsync(local: false);
        var context = await site.SendAsync("/require", headers: h =>
        {
            SetIdentity(h);
            h[ChatGPTSitesHeaders.FullName] = "%FF";
        });
        Assert.Equal(200, context.Response.StatusCode);
        Assert.Equal(new ChatGPTUser("42", "test@example.test"), context.Items["user"]);
        Assert.Equal("test@example.test", context.User.Identity?.Name);
        Assert.False(context.Response.Headers.ContainsKey("Location"));
    }

    private static void SetIdentity(IHeaderDictionary headers)
    {
        headers[ChatGPTSitesHeaders.UserId] = "42";
        headers[ChatGPTSitesHeaders.Email] = "test@example.test";
        headers[ChatGPTSitesHeaders.FullName] = "Zo%C3%AB%20%F0%9F%8C%8D";
        headers[ChatGPTSitesHeaders.FullNameEncoding] = "percent-encoded-utf-8";
    }
}
