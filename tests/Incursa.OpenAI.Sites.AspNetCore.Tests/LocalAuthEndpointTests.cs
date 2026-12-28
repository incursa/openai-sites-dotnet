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

public sealed class LocalAuthEndpointTests
{
    [Theory]
    [InlineData("example.test", "http://localhost/signin-with-chatgpt")]
    [InlineData("localhost", "http://example.test/signin-with-chatgpt")]
    [InlineData("localhost", "//example.test/signin-with-chatgpt")]
    [InlineData("localhost", @"/\example.test/signin-with-chatgpt")]
    [InlineData("localhost", @"https://localhost:7123/signin-with-chatgpt")]
    [InlineData("localhost", "https://localhost/signin-with-chatgpt")]
    [InlineData("localhost", "http://localhost:7123/signin-with-chatgpt")]
    [InlineData("localhost", "http://127.0.0.1/signin-with-chatgpt")]
    public async Task RejectsForgedHostAndMismatchedRequestTargets(string host, string rawTarget)
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync("/signin-with-chatgpt", host: host, rawTarget: rawTarget);
        AssertNoChange(context.Response, 403);
    }

    [Theory]
    [InlineData("Origin", "https://example.test")]
    [InlineData("Origin", "null")]
    [InlineData("Origin", "http://localhost:9001")]
    [InlineData("Sec-Fetch-Site", "cross-site")]
    public async Task RejectsCrossSiteRequestsBeforePrefetchOrMethodChecks(string header, string value)
    {
        await using var site = await TestSite.StartAsync();
        foreach (var path in new[] { "/signin-with-chatgpt", "/signout-with-chatgpt" })
        {
            var context = await site.SendAsync(path, "DELETE", headers: h =>
            {
                h[header] = value;
                h["Purpose"] = "prefetch";
            });
            AssertNoChange(context.Response, 403);
        }
    }

    [Theory]
    [InlineData("next-router-prefetch", "")]
    [InlineData("next-router-prefetch", "0")]
    [InlineData("next-router-prefetch", "1")]
    [InlineData("x-middleware-prefetch", "1")]
    [InlineData("Purpose", "PREFETCH")]
    [InlineData("Sec-Purpose", "prefetch;prerender")]
    [InlineData("Purpose", "something,  Prefetch ; other")]
    public async Task PrefetchHasNoSideEffectsEvenWithUnsupportedMethod(string header, string value)
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync("/signin-with-chatgpt", "POST", headers: h => h[header] = value);
        AssertNoChange(context.Response, 204);
        var signOut = await site.SendAsync("/signout-with-chatgpt", headers: h => h[header] = value);
        AssertNoChange(signOut.Response, 204);
    }

    [Theory]
    [InlineData("/signin-with-chatgpt", "POST", "GET")]
    [InlineData("/signin-with-chatgpt", "HEAD", "GET")]
    [InlineData("/signout-with-chatgpt", "DELETE", "GET, POST")]
    [InlineData("/signout-with-chatgpt", "OPTIONS", "GET, POST")]
    public async Task MethodNotAllowedIncludesAllowHeader(string path, string method, string allow)
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync(path, method);
        AssertNoChange(context.Response, 405);
        Assert.Equal(allow, context.Response.Headers.Allow.ToString());
    }

    [Fact]
    public async Task CallbackIsNotImplemented()
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync("/callback?code=test", headers: h => h["Purpose"] = "prefetch");
        AssertNoChange(context.Response, 501);
    }

    [Theory]
    [InlineData("/signin-with-chatgpt", "GET", 302, "1; Path=/; ")]
    [InlineData("/signout-with-chatgpt", "GET", 302, "; Path=/; Max-Age=0; ")]
    [InlineData("/signout-with-chatgpt", "POST", 303, "; Path=/; Max-Age=0; ")]
    public async Task RedirectsWithExactCookieAndCachePolicy(string path, string method, int status, string cookie)
    {
        await using var site = await TestSite.StartAsync();
        foreach (var scheme in new[] { "http", "https" })
        {
            var context = await site.SendAsync(
                path + "?return_to=%2Fnews%3Ffrom%3Dsite%23today",
                method,
                scheme: scheme,
                host: "LOCALHOST:5050",
                headers: h =>
                {
                    h.Origin = scheme + "://localhost:5050";
                    h["Sec-Fetch-Site"] = "same-origin";
                    h["x-middleware-prefetch"] = "0";
                    h["Purpose"] = "not-prefetch";
                });
            var response = context.Response;
            Assert.Equal(status, response.StatusCode);
            Assert.Equal("/news?from=site#today", response.Headers.Location.ToString());
            Assert.Equal("private, no-store", response.Headers.CacheControl.ToString());
            var secure = scheme == "https" ? "; Secure" : string.Empty;
            Assert.Equal("__sites_local_auth=" + cookie + "HttpOnly; SameSite=Lax" + secure, response.Headers.SetCookie.ToString());
        }
    }

    [Theory]
    [InlineData("", "/")]
    [InlineData("?return_to=https%3A%2F%2Fexample.test", "/")]
    [InlineData("?return_to=%2F%2Fexample.test", "/")]
    [InlineData("?return_to=%2F%5Cexample.test", "/")]
    [InlineData("?return_to=/callback", "/")]
    [InlineData("?return_to=/signout-with-chatgpt", "/")]
    [InlineData("?return_to=/signin-with-chatgpt%3Freturn_to=/", "/")]
    [InlineData("?return_to=/items%3Fq%3Da+b", "/items?q=a%20b")]
    [InlineData("?return_to=/first&return_to=/second", "/first")]
    [InlineData("?RETURN_TO=/ignored&return_to=/second", "/second")]
    public async Task OnlyUsesTheFirstExactSafeReturnParameter(string query, string expected)
    {
        await using var site = await TestSite.StartAsync();
        var context = await site.SendAsync("/signin-with-chatgpt" + query);
        Assert.Equal(302, context.Response.StatusCode);
        Assert.Equal(expected, context.Response.Headers.Location.ToString());
    }

    private static void AssertNoChange(HttpResponse response, int status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("private, no-store", response.Headers.CacheControl.ToString());
        Assert.False(response.Headers.ContainsKey("Set-Cookie"));
        Assert.False(response.Headers.ContainsKey("Location"));
    }
}
