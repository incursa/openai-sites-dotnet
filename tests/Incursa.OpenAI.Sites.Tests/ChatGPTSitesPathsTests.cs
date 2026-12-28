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

public sealed class ChatGPTSitesPathsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("relative")]
    [InlineData(" https://example.test")]
    [InlineData("https://app.local/home")]
    [InlineData("//example.test")]
    [InlineData("/\\example.test")]
    [InlineData("/\r\n/example.test")]
    [InlineData("/x/..//example.test")]
    [InlineData("/x/..\\\\example.test")]
    [InlineData("/signin-with-chatgpt?next=/")]
    [InlineData("/signout-with-chatgpt#done")]
    [InlineData("/callback")]
    [InlineData("/%63allback")]
    [InlineData("/sign%69n-with-chatgpt?next=/")]
    [InlineData("/something/../callback")]
    [InlineData("/something/.%2E/callback")]
    [InlineData("/a/%2e%2e/signin-with-chatgpt?test=1#fragment")]
    public void UnsafePathsFallBackToRoot(string? input)
    {
        Assert.Equal("/", ChatGPTSitesPaths.SafeReturnPath(input));
        Assert.Equal("/signin-with-chatgpt?return_to=%2F", ChatGPTSitesPaths.SignInPath(input));
        Assert.Equal("/signout-with-chatgpt?return_to=%2F", ChatGPTSitesPaths.SignOutPath(input));
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/a/./b/../c", "/a/c")]
    [InlineData("/one/two/..", "/one/")]
    [InlineData("/dir\\file", "/dir/file")]
    [InlineData("/report?x=one+two&y=%2F#part", "/report?x=one+two&y=%2F#part")]
    [InlineData("/path?#", "/path")]
    [InlineData("/café menu?q=O'Neil#tab 2", "/caf%C3%A9%20menu?q=O%27Neil#tab%202")]
    [InlineData("/callback/child", "/callback/child")]
    [InlineData("/Callback", "/Callback")]
    [InlineData("/%2fhome?x=//site.test", "/%2fhome?x=//site.test")]
    [InlineData("/a//b", "/a//b")]
    public void KeepsLocalPathsAndNormalizesLikeABrowser(string input, string expected)
    {
        Assert.Equal(expected, ChatGPTSitesPaths.SafeReturnPath(input));
    }

    [Fact]
    public void BuildersEncodeTheEntireReturnComponent()
    {
        const string path = "/user/a!*'()?q=a+b&v=%23#tab 2";
        const string encoded = "%2Fuser%2Fa!*'()%3Fq%3Da%2Bb%26v%3D%2523%23tab%25202";
        Assert.Equal("/signin-with-chatgpt?return_to=" + encoded, ChatGPTSitesPaths.SignInPath(path));
        Assert.Equal("/signout-with-chatgpt?return_to=" + encoded, ChatGPTSitesPaths.SignOutPath(path));
        Assert.Equal("/signout-with-chatgpt?return_to=%2F", ChatGPTSitesPaths.SignOutPath());
    }
}
