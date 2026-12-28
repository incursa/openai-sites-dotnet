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

using System.Text.Json;

public sealed class SitesHostingConfigTests
{
    [Theory]
    [InlineData(false, false, """{"d1":null,"r2":null}""")]
    [InlineData(true, false, """{"d1":"DB","r2":null}""")]
    [InlineData(false, true, """{"d1":null,"r2":"FILES"}""")]
    [InlineData(true, true, """{"d1":"DB","r2":"FILES"}""")]
    public void AddOnsMatchTheTemplate(bool d1, bool r2, string json)
    {
        var config = SitesHostingConfig.FromAddOns(d1, r2);
        Assert.Equal(json, JsonSerializer.Serialize(config));
        Assert.Equal(config, JsonSerializer.Deserialize<SitesHostingConfig>(json));
        Assert.Equal(config, SitesHostingConfig.FromAddOns(r2: r2, d1: d1));
    }

    [Fact]
    public void AbsentBindingsProduceEmptyLists()
    {
        var config = JsonSerializer.Deserialize<SitesHostingConfig>("{}");
        Assert.NotNull(config);
        Assert.Equal(new SitesHostingConfig(), config);
        Assert.Equal("""{"d1_databases":[],"r2_buckets":[]}""", JsonSerializer.Serialize(config.ToLocalBindings()));
    }

    [Fact]
    public void CustomNamesFlowIntoTheLocalBindingDescriptors()
    {
        var config = JsonSerializer.Deserialize<SitesHostingConfig>("""{"d1":"DATABASE","r2":"BUCKET"}""");
        Assert.NotNull(config);
        const string json = """
            {"d1_databases":[{"binding":"DATABASE","database_name":"site-creator-d1","database_id":"00000000-0000-4000-8000-000000000000"}],"r2_buckets":[{"binding":"BUCKET","bucket_name":"site-creator-r2"}]}
            """;
        Assert.Equal(json, JsonSerializer.Serialize(config.ToLocalBindings()));
        var bindings = JsonSerializer.Deserialize<SitesLocalBindings>(json);
        Assert.NotNull(bindings);
        Assert.Equal(new SitesD1Binding("DATABASE"), Assert.Single(bindings.D1Databases));
        Assert.Equal(new SitesR2Binding("BUCKET"), Assert.Single(bindings.R2Buckets));
    }
}
