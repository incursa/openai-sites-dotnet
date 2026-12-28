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

using Microsoft.AspNetCore.Http;

public sealed class LocalIdentityTests
{
    private const string Session = "__sites_local_auth=1";
    private static readonly ChatGPTUser DefaultUser = new("local_seedy", "seedy@sites.test", "Seedy");

    [Fact]
    public async Task SessionAndIdentitySurviveMultipleSitesAndRestarts()
    {
        string cookie;
        await using (var first = await TestSite.StartAsync())
        {
            var response = (await first.SendAsync("/signin-with-chatgpt?return_to=%2Fidentity%3Ffrom%3Dsignin")).Response;
            Assert.Equal(302, response.StatusCode);
            Assert.Equal("/identity?from=signin", response.Headers.Location.ToString());
            Assert.Equal(Session + "; Path=/; HttpOnly; SameSite=Lax", response.Headers.SetCookie.ToString());
            cookie = response.Headers.SetCookie.ToString().Split(';')[0];
            var identity = await first.SendAsync("/identity", cookie: cookie + "; theme=dark", headers: Spoof);
            Assert.Equal(DefaultUser, identity.Items["user"]);
            Assert.Equal("theme=dark", identity.Request.Headers.Cookie.ToString());
            Assert.Equal("Seedy", identity.Request.Headers["oai-authenticated-user-full-name"].ToString());
            Assert.Equal("percent-encoded-utf-8", identity.Request.Headers["oai-authenticated-user-full-name-encoding"].ToString());
            Assert.False(identity.Request.Headers.ContainsKey("oai-authenticated-user-extra"));
            Assert.Equal("Seedy", identity.User.Identity?.Name);

            await using var second = await TestSite.StartAsync();
            var other = await second.SendAsync("/signin-with-chatgpt");
            Assert.Equal(response.Headers.SetCookie.ToString(), other.Response.Headers.SetCookie.ToString());
            var reused = await second.SendAsync("/identity", cookie: cookie);
            Assert.Equal(DefaultUser, reused.Items["user"]);
            Assert.False(reused.Request.Headers.ContainsKey("Cookie"));

            var signOut = await first.SendAsync("/signout-with-chatgpt", "POST", cookie);
            Assert.Equal(303, signOut.Response.StatusCode);
            Assert.Contains("Max-Age=0", signOut.Response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
            Assert.Null((await first.SendAsync("/identity")).Items["user"]);
        }

        await using var restarted = await TestSite.StartAsync();
        Assert.Equal(DefaultUser, (await restarted.SendAsync("/identity", cookie: cookie)).Items["user"]);
    }

    [Theory]
    [InlineData("theme=dark")]
    [InlineData("theme=dark; __sites_local_auth=")]
    [InlineData("__sites_local_auth=true; theme=dark")]
    [InlineData("theme=dark; __sites_local_auth=%31")]
    [InlineData("__sites_local_auth=1; theme=dark; __sites_local_auth=1")]
    [InlineData("__sites_local_auth=0; __sites_local_auth=1; theme=dark")]
    public async Task InvalidSessionsAndSpoofedHeadersNeverAuthenticate(string cookie)
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync("/identity", cookie: cookie, headers: Spoof);
        Assert.Null(context.Items["user"]);
        Assert.False(context.User.Identity?.IsAuthenticated);
        Assert.DoesNotContain(context.Request.Headers.Keys, name => name.StartsWith("oai-authenticated-user-", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("theme=dark", context.Request.Headers.Cookie.ToString());
        var cookies = Assert.IsAssignableFrom<IRequestCookieCollection>(context.Items["cookies"]);
        Assert.Equal("dark", cookies["theme"]);
        Assert.False(cookies.ContainsKey("__sites_local_auth"));
    }

    [Fact]
    public async Task CountsDuplicatesAcrossCookieLinesAndPreservesOtherPairs()
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync("/identity", headers: h =>
        {
            h.Append("Cookie", "x=abc==; " + Session);
            h.Append("Cookie", Session + "; y=one");
        });
        Assert.Null(context.Items["user"]);
        Assert.Equal("x=abc==; y=one", context.Request.Headers.Cookie.ToString());
    }

    [Fact]
    public async Task CustomIdentityUsesEncodedUtf8AndWorksWithAuthorization()
    {
        await using var site = await TestSite.StartAsync(configure: options =>
        {
            options.UserId = "demo";
            options.Email = "demo@example.test";
            options.FullName = "李 + López";
        });
        var context = await site.SendAsync("/private", cookie: Session);
        Assert.Equal(200, context.Response.StatusCode);
        Assert.Equal(new ChatGPTUser("demo", "demo@example.test", "李 + López"), context.Items["user"]);
        Assert.Equal("%E6%9D%8E%20%2B%20L%C3%B3pez", context.Request.Headers[ChatGPTSitesHeaders.FullName].ToString());
    }

    [Theory]
    [InlineData("localhost:8080", "127.0.0.1")]
    [InlineData("LOCALHOST", "::1")]
    [InlineData("[::1]:7123", "::1")]
    [InlineData("127.0.0.1", "::ffff:127.0.0.1")]
    public async Task AllowsOnlyTheExpectedLocalAddresses(string host, string remote)
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync("/identity", cookie: Session, host: host, address: remote);
        Assert.Equal(DefaultUser, context.Items["user"]);
    }

    [Theory]
    [InlineData("example.test", "127.0.0.1")]
    [InlineData("localhost.example.test", "127.0.0.1")]
    [InlineData("localhost:invalid", "127.0.0.1")]
    [InlineData("localhost@localhost", "127.0.0.1")]
    [InlineData("", "127.0.0.1")]
    [InlineData("127.0.0.2", "127.0.0.1")]
    [InlineData("localhost", "127.0.0.2")]
    [InlineData("localhost", "192.0.2.7")]
    [InlineData("localhost", "::ffff:192.0.2.7")]
    [InlineData("localhost", null)]
    public async Task NonlocalRequestsPassThroughWithoutIdentity(string host, string? address)
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync("/identity", cookie: Session, host: host, address: address, headers: Spoof);
        Assert.Equal(200, context.Response.StatusCode);
        Assert.Null(context.Items["user"]);
        Assert.False(context.Request.Headers.ContainsKey("Cookie"));
        Assert.False(context.Request.Headers.ContainsKey("oai-authenticated-user-extra"));

        foreach (var path in new[] { "/signin-with-chatgpt", "/signout-with-chatgpt", "/callback" })
        {
            var denied = await site.SendAsync(path, host: host, address: address);
            Assert.Equal(403, denied.Response.StatusCode);
            Assert.Equal("private, no-store", denied.Response.Headers.CacheControl.ToString());
            Assert.False(denied.Response.Headers.ContainsKey("Set-Cookie"));
        }
    }

    private static void Spoof(IHeaderDictionary headers)
    {
        headers["OAI-Authenticated-User-Id"] = "spoof";
        headers["oai-authenticated-user-email"] = "spoof@example.test";
        headers["oai-authenticated-user-full-name"] = "Spoof";
        headers["oai-authenticated-user-full-name-encoding"] = "percent-encoded-utf-8";
        headers["oai-authenticated-user-extra"] = "extra";
    }
}
