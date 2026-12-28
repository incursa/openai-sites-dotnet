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

namespace Incursa.OpenAI.Sites.AspNetCore;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

/// <summary>Integrates trusted ChatGPT Sites identity headers with ASP.NET Core.</summary>
public static class ChatGPTSitesExtensions
{
    /// <summary>The registered authentication scheme name.</summary>
    public const string Scheme = "ChatGPTSites";

    /// <summary>Registers Sites as the default authentication and challenge scheme.</summary>
    /// <remarks>Only use behind a trusted host that removes client-supplied identity headers.</remarks>
    /// <param name="services">The application's service collection.</param>
    /// <returns>The authentication builder.</returns>
    public static AuthenticationBuilder AddChatGPTSitesAuthentication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddAuthentication(Scheme)
            .AddScheme<AuthenticationSchemeOptions, ChatGPTSitesAuthenticationHandler>(Scheme, null);
    }

    /// <summary>Enables the loopback sign-in simulator. Register before authentication in development only.</summary>
    /// <param name="app">The request pipeline.</param>
    /// <param name="configure">Optional overrides for the simulated identity.</param>
    /// <returns>The application builder.</returns>
    public static IApplicationBuilder UseChatGPTSitesLocalAuth(
        this IApplicationBuilder app,
        Action<ChatGPTSitesLocalAuthOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = new ChatGPTSitesLocalAuthOptions();
        configure?.Invoke(options);
        return app.UseMiddleware<ChatGPTSitesLocalAuthMiddleware>(options);
    }

    /// <summary>Reads a user's identity from trusted Sites request headers.</summary>
    /// <param name="request">The incoming request.</param>
    /// <returns>The supplied user, or null when the identity is missing or ambiguous.</returns>
    public static ChatGPTUser? GetChatGPTUser(this HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ChatGPTSitesHeaders.Parse(name =>
            request.Headers.TryGetValue(name, out var values) && values.Count == 1 ? values[0] : null);
    }

    /// <summary>Reads the user supplied by a trusted Sites host.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>The supplied user, or null for an anonymous request.</returns>
    public static ChatGPTUser? GetChatGPTUser(this HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Request.GetChatGPTUser();
    }

    /// <summary>Returns the current user or redirects an anonymous request to sign-in.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="returnTo">The desired destination, defaulting to the current path and query.</param>
    /// <returns>The user, or null after a redirect. Stop processing the endpoint on null.</returns>
    public static ChatGPTUser? RequireChatGPTUser(this HttpContext context, string? returnTo = null)
    {
        var user = context.GetChatGPTUser();
        if (user is null)
        {
            RedirectToSignIn(context, returnTo);
        }

        return user;
    }

    internal static void RedirectToSignIn(HttpContext context, string? returnTo)
    {
        var request = context.Request;
        returnTo ??= request.PathBase + request.Path + request.QueryString;
        context.Response.Headers.CacheControl = "private, no-store";
        context.Response.Redirect(ChatGPTSitesPaths.SignInPath(returnTo));
    }
}
