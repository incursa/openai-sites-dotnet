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

/// <summary>Represents the local Cloudflare binding lists derived from hosting metadata.</summary>
/// <param name="D1Databases">The enabled local databases.</param>
/// <param name="R2Buckets">The enabled local object storage buckets.</param>
public sealed record SitesLocalBindings(
    [property: JsonPropertyName("d1_databases")] IReadOnlyList<SitesD1Binding> D1Databases,
    [property: JsonPropertyName("r2_buckets")] IReadOnlyList<SitesR2Binding> R2Buckets);
