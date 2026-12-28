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

using System.Text.Json.Serialization;

/// <summary>Describes the optional bindings in a site's .openai/hosting.json file.</summary>
/// <param name="D1">The D1 database binding name, or null when disabled.</param>
/// <param name="R2">The R2 bucket binding name, or null when disabled.</param>
public sealed record SitesHostingConfig(
    [property: JsonPropertyName("d1")] string? D1 = null,
    [property: JsonPropertyName("r2")] string? R2 = null)
{
    /// <summary>Chooses the default binding names used by create-sites.</summary>
    /// <param name="d1">Whether to enable database access.</param>
    /// <param name="r2">Whether to enable object storage.</param>
    /// <returns>The hosting metadata for the selected add-ons.</returns>
    public static SitesHostingConfig FromAddOns(bool d1 = false, bool r2 = false) =>
        new(d1 ? "DB" : null, r2 ? "FILES" : null);

    /// <summary>Creates local binding descriptors using the Vinext template defaults.</summary>
    /// <returns>Local development metadata without any provisioned resources.</returns>
    public SitesLocalBindings ToLocalBindings() =>
        new(
            string.IsNullOrEmpty(D1) ? [] : [new SitesD1Binding(D1)],
            string.IsNullOrEmpty(R2) ? [] : [new SitesR2Binding(R2)]);
}
