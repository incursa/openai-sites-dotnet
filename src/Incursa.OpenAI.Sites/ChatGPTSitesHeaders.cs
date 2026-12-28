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

/// <summary>Reads the identity headers supplied by a trusted Sites host.</summary>
public static class ChatGPTSitesHeaders
{
    /// <summary>The namespace reserved for authenticated identity headers.</summary>
    public const string Prefix = "oai-authenticated-user-";

    /// <summary>The stable identifier header.</summary>
    public const string UserId = Prefix + "id";

    /// <summary>The email header.</summary>
    public const string Email = Prefix + "email";

    /// <summary>The encoded full name header.</summary>
    public const string FullName = Prefix + "full-name";

    /// <summary>The character encoding indicator for the full name.</summary>
    public const string FullNameEncoding = Prefix + "full-name-encoding";

    /// <summary>The supported full name encoding.</summary>
    public const string PercentEncodedUtf8 = "percent-encoded-utf-8";

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>Reads trusted headers by name, returning null if the ID or email is missing.</summary>
    /// <param name="lookup">A case-insensitive lookup returning null for absent headers.</param>
    /// <returns>The supplied user, or null for an anonymous request.</returns>
    public static ChatGPTUser? Parse(Func<string, string?> lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        var id = lookup(UserId);
        var email = lookup(Email);
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(email))
        {
            return null;
        }

        var value = lookup(FullName);
        var name = !string.IsNullOrEmpty(value) && lookup(FullNameEncoding) == PercentEncodedUtf8
            ? DecodeName(value)
            : null;
        return new ChatGPTUser(id, email, name);
    }

    private static string? DecodeName(string value)
    {
        // decodeURIComponent rejects malformed escapes and UTF-8, and leaves literal '+' intact.
        try
        {
            var bytes = StrictUtf8.GetBytes(value);
            var length = 0;
            for (var i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] != '%')
                {
                    bytes[length++] = bytes[i];
                    continue;
                }

                if (i + 2 >= bytes.Length ||
                    !byte.TryParse(bytes.AsSpan(i + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var decoded))
                {
                    return null;
                }

                bytes[length++] = decoded;
                i += 2;
            }

            return StrictUtf8.GetString(bytes, 0, length);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
        catch (EncoderFallbackException)
        {
            return null;
        }
    }
}
