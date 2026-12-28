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

namespace Incursa.OpenAI.Sites.Tests;

public sealed class ChatGPTSitesHeadersTests
{
    [Theory]
    [InlineData(null, "me@example.test")]
    [InlineData("", "me@example.test")]
    [InlineData("123", null)]
    [InlineData("123", "")]
    public void BothUserIdAndEmailAreRequired(string? userId, string? email)
    {
        Assert.Null(Parse(userId, email, "Example", "percent-encoded-utf-8"));
    }

    [Theory]
    [InlineData(null, "percent-encoded-utf-8", null)]
    [InlineData("", "percent-encoded-utf-8", null)]
    [InlineData("Plain", null, null)]
    [InlineData("Plain", "Percent-Encoded-UTF-8", null)]
    [InlineData("Plain", "utf-8", null)]
    [InlineData("Plain", "percent-encoded-utf-8", "Plain")]
    [InlineData("Zo%C3%AB%20%F0%9F%8C%8D", "percent-encoded-utf-8", "Zoë 🌍")]
    [InlineData("茶+A%2bb%2520", "percent-encoded-utf-8", "茶+A+b%20")]
    public void DecodesOnlyMarkedNames(string? value, string? encoding, string? expected)
    {
        var user = Parse("42", "test@example.test", value, encoding);
        Assert.NotNull(user);
        Assert.Equal(new ChatGPTUser("42", "test@example.test", expected), user);
        Assert.Equal(expected ?? "test@example.test", user.DisplayName);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("name%1")]
    [InlineData("%GG")]
    [InlineData("% a")]
    [InlineData("Alice%20B%ff")]
    [InlineData("%C3%28")]
    [InlineData("%ED%A0%80")]
    [InlineData("%C0%AF")]
    [InlineData("%E2%82")]
    public void MalformedNamesDoNotInvalidateTheIdentity(string name)
    {
        var user = Parse("42", "e", name, "percent-encoded-utf-8");
        Assert.NotNull(user);
        Assert.Equal(new ChatGPTUser("42", "e"), user);
        Assert.Equal("e", user.DisplayName);
    }

    private static ChatGPTUser? Parse(string? id, string? email, string? name, string? encoding)
    {
        var headers = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["OAI-Authenticated-User-Id"] = id,
            ["oai-authenticated-user-email"] = email,
            ["oai-authenticated-user-full-name"] = name,
            ["oai-authenticated-user-full-name-encoding"] = encoding,
        };
        return ChatGPTSitesHeaders.Parse(key => headers.GetValueOrDefault(key));
    }
}
