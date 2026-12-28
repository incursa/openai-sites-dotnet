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

using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;

internal sealed class ChatGPTSitesLocalAuthMiddleware
{
    private const string CookieName = "__sites_local_auth";
    private static readonly IPAddress MappedLoopback = IPAddress.Loopback.MapToIPv6();
    private readonly RequestDelegate next;
    private readonly string userId;
    private readonly string email;
    private readonly string encodedName;

    public ChatGPTSitesLocalAuthMiddleware(RequestDelegate next, ChatGPTSitesLocalAuthOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(options.UserId);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Email);
        this.next = next;
        userId = options.UserId;
        email = options.Email;
        encodedName = Uri.EscapeDataString(options.FullName);
    }

    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var headers = request.Headers;
        foreach (var key in headers.Keys.Where(IsIdentityHeader).ToArray())
        {
            headers.Remove(key);
        }

        var signedIn = RemoveLocalCookies(headers);
        var origin = GetLocalOrigin(context, out var path);
        if (origin is null)
        {
            return ChatGPTSitesPaths.IsReserved(path)
                ? Respond(context.Response, StatusCodes.Status403Forbidden)
                : next(context);
        }

        if (path == ChatGPTSitesPaths.Callback)
        {
            return Respond(context.Response, StatusCodes.Status501NotImplemented);
        }

        if (path is ChatGPTSitesPaths.SignIn or ChatGPTSitesPaths.SignOut)
        {
            return HandleSignInOrOut(context, origin, path == ChatGPTSitesPaths.SignIn);
        }

        if (signedIn)
        {
            headers[ChatGPTSitesHeaders.UserId] = userId;
            headers[ChatGPTSitesHeaders.Email] = email;
            headers[ChatGPTSitesHeaders.FullName] = encodedName;
            headers[ChatGPTSitesHeaders.FullNameEncoding] = ChatGPTSitesHeaders.PercentEncodedUtf8;
        }

        return next(context);
    }

    private static bool IsIdentityHeader(string name) =>
        name.StartsWith(ChatGPTSitesHeaders.Prefix, StringComparison.OrdinalIgnoreCase);

    private static string? GetLocalOrigin(HttpContext context, out string path)
    {
        var request = context.Request;
        path = request.Path.Value ?? "/";
        var host = request.Host.Value;
        if (string.IsNullOrEmpty(host) ||
            !Uri.TryCreate($"{request.Scheme}://{host}", UriKind.Absolute, out var authority) ||
            authority.Scheme is not ("http" or "https") ||
            !host.StartsWith(authority.Host, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var suffix = host.AsSpan(authority.Host.Length);
        if (!suffix.IsEmpty && (suffix[0] != ':' || suffix[1..].ContainsAnyExceptInRange('0', '9')))
        {
            return null;
        }

        // The request target can carry its own authority, independent of the Host header.
        var raw = context.Features.Get<IHttpRequestFeature>()?.RawTarget;
        var target = string.IsNullOrEmpty(raw) ? request.Path.ToUriComponent() : raw;

        // HTTP URLs treat backslashes as path separators, including in a leading slash pair.
        if (!Uri.TryCreate(authority, target.Replace('\\', '/'), out var url))
        {
            return null;
        }

        path = url.AbsolutePath;
        var remote = context.Connection.RemoteIpAddress;
        if (authority.Host is not ("localhost" or "127.0.0.1" or "[::1]") ||
            (!IPAddress.Loopback.Equals(remote) && !IPAddress.IPv6Loopback.Equals(remote) && !MappedLoopback.Equals(remote)))
        {
            return null;
        }

        var origin = authority.GetLeftPart(UriPartial.Authority);
        return url.GetLeftPart(UriPartial.Authority) == origin ? origin : null;
    }

    private static bool RemoveLocalCookies(IHeaderDictionary headers)
    {
        // The parsed cookie collection collapses duplicates. Count raw pairs before trusting a value.
        if (headers.Cookie.Count == 0)
        {
            return false;
        }

        var applicationCookies = new List<string>();
        var count = 0;
        var valid = false;
        foreach (var line in headers.Cookie)
        {
            if (line is null)
            {
                continue;
            }

            foreach (var pair in line.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (pair.StartsWith(CookieName + "=", StringComparison.Ordinal))
                {
                    count++;
                    valid = pair == CookieName + "=1";
                }
                else
                {
                    applicationCookies.Add(pair);
                }
            }
        }

        if (count > 0)
        {
            if (applicationCookies.Count == 0)
            {
                headers.Remove("Cookie");
            }
            else
            {
                headers.Cookie = string.Join("; ", applicationCookies);
            }
        }

        return count == 1 && valid;
    }

    private static Task HandleSignInOrOut(HttpContext context, string origin, bool signIn)
    {
        var request = context.Request;
        var response = context.Response;
        var headers = request.Headers;
        var suppliedOrigin = headers.Origin.ToString();
        if ((suppliedOrigin.Length > 0 && suppliedOrigin != origin) || headers["Sec-Fetch-Site"] == "cross-site")
        {
            return Respond(response, StatusCodes.Status403Forbidden);
        }

        if (headers.ContainsKey("next-router-prefetch") || headers["x-middleware-prefetch"] == "1" ||
            IsPrefetch(headers["Purpose"].ToString()) || IsPrefetch(headers["Sec-Purpose"].ToString()))
        {
            return Respond(response, StatusCodes.Status204NoContent);
        }

        if (request.Method != "GET" && (signIn || request.Method != "POST"))
        {
            response.Headers.Allow = signIn ? "GET" : "GET, POST";
            return Respond(response, StatusCodes.Status405MethodNotAllowed);
        }

        response.Headers.Location = GetReturnPath(request.QueryString);
        var value = signIn ? "1" : string.Empty;
        var expiry = signIn ? string.Empty : "Max-Age=0; ";
        var secure = request.IsHttps ? "; Secure" : string.Empty;
        response.Headers.SetCookie = $"{CookieName}={value}; Path=/; {expiry}HttpOnly; SameSite=Lax{secure}";
        return Respond(response, request.Method == "POST" ? StatusCodes.Status303SeeOther : StatusCodes.Status302Found);
    }

    private static bool IsPrefetch(string value) =>
        value.Split([',', ';'], StringSplitOptions.TrimEntries)
            .Any(part => part.Equals("prefetch", StringComparison.OrdinalIgnoreCase));

    private static string GetReturnPath(QueryString query)
    {
        foreach (var pair in new QueryStringEnumerable(query.Value))
        {
            if (pair.DecodeName().Span.SequenceEqual("return_to"))
            {
                return ChatGPTSitesPaths.SafeReturnPath(pair.DecodeValue().ToString());
            }
        }

        return "/";
    }

    private static Task Respond(HttpResponse response, int status)
    {
        response.StatusCode = status;
        response.Headers.CacheControl = "private, no-store";
        return Task.CompletedTask;
    }
}
