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

/// <summary>Identifies a signed-in ChatGPT Sites user.</summary>
/// <param name="UserId">The stable user identifier.</param>
/// <param name="Email">The email supplied by the host.</param>
/// <param name="FullName">The decoded name, when available.</param>
public sealed record ChatGPTUser(string UserId, string Email, string? FullName = null)
{
    /// <summary>Gets the full name or, when unavailable, the email address.</summary>
    public string DisplayName => FullName ?? Email;
}
