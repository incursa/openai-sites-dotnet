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

/// <summary>Configures the single user simulated on local development requests.</summary>
public sealed class ChatGPTSitesLocalAuthOptions
{
    /// <summary>Gets or sets the stable local identifier.</summary>
    public string UserId { get; set; } = "local_seedy";

    /// <summary>Gets or sets the local email address.</summary>
    public string Email { get; set; } = "seedy@sites.test";

    /// <summary>Gets or sets the unescaped full name. The middleware encodes it as UTF-8.</summary>
    public string FullName { get; set; } = "Seedy";
}
