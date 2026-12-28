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

/// <summary>Describes a local D1 database using the template's placeholder ID by default.</summary>
/// <param name="Binding">The D1 binding name.</param>
/// <param name="DatabaseName">The local database name.</param>
/// <param name="DatabaseId">The database identifier.</param>
public sealed record SitesD1Binding(
    [property: JsonPropertyName("binding")] string Binding,
    [property: JsonPropertyName("database_name")] string DatabaseName = "site-creator-d1",
    [property: JsonPropertyName("database_id")] string DatabaseId = "00000000-0000-4000-8000-000000000000");
