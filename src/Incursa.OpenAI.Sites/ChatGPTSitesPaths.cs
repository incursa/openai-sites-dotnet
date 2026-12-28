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

namespace Incursa.OpenAI.Sites;

using System.Globalization;
using System.Text;

/// <summary>Builds redirect paths for the ChatGPT Sites authentication endpoints.</summary>
public static class ChatGPTSitesPaths
{
    /// <summary>The sign-in endpoint.</summary>
    public const string SignIn = "/signin-with-chatgpt";

    /// <summary>The sign-out endpoint.</summary>
    public const string SignOut = "/signout-with-chatgpt";

    /// <summary>The host-managed authentication callback.</summary>
    public const string Callback = "/callback";

    /// <summary>Checks whether a pathname is reserved for authentication.</summary>
    /// <param name="path">A pathname without its query or fragment.</param>
    /// <returns>True for the three exact authentication paths.</returns>
    public static bool IsReserved(string path) => path is SignIn or SignOut or Callback;

    /// <summary>Builds a sign-in URL with a safe return path.</summary>
    /// <param name="returnTo">The desired path after sign-in.</param>
    /// <returns>The relative sign-in URL.</returns>
    public static string SignInPath(string? returnTo = "/") => Build(SignIn, returnTo);

    /// <summary>Builds a sign-out URL with a safe return path.</summary>
    /// <param name="returnTo">The desired path after sign-out.</param>
    /// <returns>The relative sign-out URL.</returns>
    public static string SignOutPath(string? returnTo = "/") => Build(SignOut, returnTo);

    /// <summary>Normalizes a same-origin return path and rejects redirects to authentication endpoints.</summary>
    /// <param name="value">The unwrapped return path, including any query and fragment.</param>
    /// <returns>A root-relative path, or the site root for unsafe input.</returns>
    public static string SafeReturnPath(string? value)
    {
        if (string.IsNullOrEmpty(value) || value[0] != '/')
        {
            return "/";
        }

        // Browser URL parsing removes tabs and line breaks before interpreting the authority.
        value = value.Replace("\t", string.Empty, StringComparison.Ordinal)
            .Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
        var end = value.Length;
        while (end > 0 && value[end - 1] <= ' ')
        {
            end--;
        }

        var parts = value[..end].Split('#', 2);
        var target = parts[0].Split('?', 2);
        var path = target[0].Replace('\\', '/');
        if (path.StartsWith("//", StringComparison.Ordinal))
        {
            return "/";
        }

        path = NormalizePath(path);

        // ASP.NET Core may decode percent-escaped endpoint names before dispatch.
        if (path.StartsWith("//", StringComparison.Ordinal) || IsReserved(Uri.UnescapeDataString(path)))
        {
            return "/";
        }

        var result = Escape(path, "\"<>^`{}");
        if (target.Length == 2 && target[1].Length > 0)
        {
            result += "?" + Escape(target[1], "\"<>'");
        }

        if (parts.Length == 2 && parts[1].Length > 0)
        {
            result += "#" + Escape(parts[1], "\"<>`");
        }

        return result;
    }

    private static string Build(string endpoint, string? returnTo)
    {
        // Match encodeURIComponent, including the five punctuation characters it leaves literal.
        var encoded = Uri.EscapeDataString(SafeReturnPath(returnTo))
            .Replace("%21", "!", StringComparison.Ordinal)
            .Replace("%27", "'", StringComparison.Ordinal)
            .Replace("%28", "(", StringComparison.Ordinal)
            .Replace("%29", ")", StringComparison.Ordinal)
            .Replace("%2A", "*", StringComparison.Ordinal);
        return $"{endpoint}?return_to={encoded}";
    }

    private static string NormalizePath(string path)
    {
        // Only dot segments are decoded for traversal. Preserve all other escapes verbatim.
        var segments = path[1..].Split('/');
        var count = 0;
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i].Replace("%2e", ".", StringComparison.OrdinalIgnoreCase);
            if (segment is not ("." or ".."))
            {
                segments[count++] = segments[i];
                continue;
            }

            if (segment == ".." && count > 0)
            {
                count--;
            }

            if (i == segments.Length - 1)
            {
                segments[count++] = string.Empty;
            }
        }

        return "/" + string.Join("/", segments, 0, count);
    }

    private static string Escape(string value, string extraCharacters)
    {
        var result = new StringBuilder(value.Length);
        foreach (var octet in Encoding.UTF8.GetBytes(value))
        {
            if (octet <= 32 || octet >= 127 || extraCharacters.Contains((char)octet))
            {
                result.Append('%').Append(octet.ToString("X2", CultureInfo.InvariantCulture));
            }
            else
            {
                result.Append((char)octet);
            }
        }

        return result.ToString();
    }
}
