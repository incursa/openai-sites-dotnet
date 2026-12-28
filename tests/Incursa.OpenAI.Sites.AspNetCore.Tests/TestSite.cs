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

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal sealed class TestSite : IAsyncDisposable
{
    private readonly WebApplication app;

    private TestSite(WebApplication app)
    {
        this.app = app;
    }

    public static async Task<TestSite> StartAsync(bool local = true, Action<ChatGPTSitesLocalAuthOptions>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddChatGPTSitesAuthentication();
        builder.Services.AddAuthorization();

        var app = builder.Build();
        if (local)
        {
            app.UseChatGPTSitesLocalAuth(configure);
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/identity", (HttpContext context) =>
        {
            context.Items["user"] = context.Request.GetChatGPTUser();
            context.Items["cookies"] = context.Request.Cookies;
        });
        app.MapGet("/private", (HttpContext context) =>
        {
            context.Items["user"] = context.GetChatGPTUser();
        }).RequireAuthorization();
        app.MapGet("/require", (HttpContext context) =>
        {
            var user = context.RequireChatGPTUser(context.Request.Query["next"]);
            if (user is not null)
            {
                context.Items["user"] = user;
            }
        });
        await app.StartAsync();
        return new TestSite(app);
    }

    public Task<HttpContext> SendAsync(
        string path,
        string method = "GET",
        string? cookie = null,
        string host = "localhost",
        string? address = "127.0.0.1",
        string scheme = "http",
        string? rawTarget = null,
        Action<IHeaderDictionary>? headers = null)
    {
        return app.GetTestServer().SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
            var request = context.Request;
            request.Scheme = scheme;
            request.Method = method;
            request.Host = new HostString(host);
            var parts = path.Split('?', 2);
            request.Path = parts[0];
            if (parts.Length == 2)
            {
                request.QueryString = new QueryString("?" + parts[1]);
            }

            context.Features.GetRequiredFeature<IHttpRequestFeature>().RawTarget = rawTarget ?? path;
            if (cookie is not null)
            {
                request.Headers.Cookie = cookie;
            }

            headers?.Invoke(request.Headers);
        });
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
