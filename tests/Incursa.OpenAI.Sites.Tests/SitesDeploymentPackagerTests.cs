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

public sealed class SitesDeploymentPackagerTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("sites-").FullName;

    [Theory]
    [InlineData("drizzle")]
    [InlineData("db/migrations")]
    public void CopiesHostingAndNestedMigrationsWithoutTouchingTheSite(string migrations)
    {
        const string hosting = "{\"d1\":\"DATABASE\", \"extra\":true}\n";
        WriteHosting(hosting);
        var source = Directory.CreateDirectory(Path.Combine(root, migrations)).FullName;
        var metadata = Directory.CreateDirectory(Path.Combine(source, "meta")).FullName;
        File.WriteAllText(Path.Combine(source, "0000_initial.sql"), "CREATE TABLE example;\n");
        File.WriteAllText(Path.Combine(metadata, "_journal.json"), "{}\n");
        var dist = Directory.CreateDirectory(Path.Combine(root, "dist")).FullName;
        var page = Path.Combine(dist, "index.html");
        File.WriteAllText(page, "<h1>Sites</h1>");

        var output = SitesDeploymentPackager.Package(root, migrations);

        Assert.Equal(Path.Combine(dist, ".openai"), output);
        Assert.Equal(hosting, File.ReadAllText(Path.Combine(output, "hosting.json")));
        Assert.Equal("CREATE TABLE example;\n", File.ReadAllText(Path.Combine(output, "drizzle", "0000_initial.sql")));
        Assert.Equal("{}\n", File.ReadAllText(Path.Combine(output, "drizzle", "meta", "_journal.json")));
        Assert.Equal("<h1>Sites</h1>", File.ReadAllText(page));
    }

    [Fact]
    public void PreservesUtf8ByteOrderMark()
    {
        WriteHosting("\uFEFF{}");
        var output = SitesDeploymentPackager.Package(root);
        Assert.Equal(
            File.ReadAllBytes(Path.Combine(root, ".openai", "hosting.json")),
            File.ReadAllBytes(Path.Combine(output, "hosting.json")));
    }

    [Fact]
    public void RebuildRemovesStaleFilesAndMigrations()
    {
        WriteHosting("{}");
        var source = Directory.CreateDirectory(Path.Combine(root, "drizzle"));
        File.WriteAllText(Path.Combine(source.FullName, "0000.sql"), "SELECT 1;");
        var output = SitesDeploymentPackager.Package(root);
        Assert.True(File.Exists(Path.Combine(output, "drizzle", "0000.sql")));
        File.WriteAllText(Path.Combine(output, "stale.txt"), "stale");
        source.Delete(recursive: true);

        Assert.Equal(output, SitesDeploymentPackager.Package(root));
        Assert.Equal(Path.Combine(output, "hosting.json"), Assert.Single(Directory.GetFileSystemEntries(output)));
    }

    [Fact]
    public void UsesExplicitProjectRootAndAllowsAbsentMigrations()
    {
        const string hosting = "{\"r2\":\"BUCKET\"}\n";
        WriteHosting(hosting);
        var output = SitesDeploymentPackager.Package(root);
        var file = Assert.Single(Directory.GetFileSystemEntries(output));
        Assert.Equal(Path.Combine(root, "dist", ".openai", "hosting.json"), file);
        Assert.Equal(hosting, File.ReadAllText(file));
    }

    [Fact]
    public void MissingHostingFileFailsWithItsPath()
    {
        var error = Assert.ThrowsAny<IOException>(() => SitesDeploymentPackager.Package(root));
        Assert.Contains(Path.Combine(root, ".openai", "hosting.json"), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DirectoryInPlaceOfHostingFileFails()
    {
        Directory.CreateDirectory(Path.Combine(root, ".openai", "hosting.json"));
        Assert.Throws<UnauthorizedAccessException>(() => SitesDeploymentPackager.Package(root));
    }

    [Fact]
    public void FileInPlaceOfMigrationsDirectoryFailsAndCleansUpStaging()
    {
        WriteHosting("{}");
        File.WriteAllText(Path.Combine(root, "drizzle"), "unexpected");
        Assert.ThrowsAny<IOException>(() => SitesDeploymentPackager.Package(root));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(root, "dist")));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("not json")]
    [InlineData("""{"r2":42}""")]
    [InlineData("""{"d1":{}}""")]
    public void InvalidMetadataLeavesThePreviousPackageInPlace(string invalid)
    {
        WriteHosting("{}");
        var output = SitesDeploymentPackager.Package(root);
        WriteHosting(invalid);
        Assert.Throws<JsonException>(() => SitesDeploymentPackager.Package(root));
        Assert.Equal("{}", File.ReadAllText(Path.Combine(output, "hosting.json")));
    }

    [Theory]
    [InlineData(".")]
    [InlineData("../elsewhere")]
    [InlineData("dist")]
    [InlineData("dist/.openai")]
    public void RejectsUnsafeMigrationDirectories(string source)
    {
        WriteHosting("{}");
        Assert.Throws<ArgumentException>(() => SitesDeploymentPackager.Package(root, source));
        Assert.Throws<ArgumentException>(() => SitesDeploymentPackager.Package(root, root));
    }

    [Fact]
    public void RefusesLinksInsideMigrations()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        WriteHosting("{}");
        var source = Directory.CreateDirectory(Path.Combine(root, "drizzle"));
        Directory.CreateSymbolicLink(Path.Combine(source.FullName, "cycle"), root);
        Assert.Throws<IOException>(() => SitesDeploymentPackager.Package(root));
    }

    public void Dispose() => Directory.Delete(root, recursive: true);

    private void WriteHosting(string contents)
    {
        Directory.CreateDirectory(Path.Combine(root, ".openai"));
        File.WriteAllText(Path.Combine(root, ".openai", "hosting.json"), contents);
    }
}
