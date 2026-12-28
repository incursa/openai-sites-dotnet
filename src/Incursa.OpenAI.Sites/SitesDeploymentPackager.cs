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

using System.Text.Json;

/// <summary>Prepares the Sites metadata directory alongside a site's build output.</summary>
public static class SitesDeploymentPackager
{
    /// <summary>Replaces dist/.openai with hosting.json and any local migrations.</summary>
    /// <param name="projectRoot">The site directory containing .openai/hosting.json.</param>
    /// <param name="migrationsPath">An optional source directory relative to the project root.</param>
    /// <returns>The absolute path to the packaged .openai directory.</returns>
    /// <exception cref="JsonException">The hosting file does not contain a valid hosting object.</exception>
    /// <exception cref="IOException">A required input is missing, a link was encountered or copying failed.</exception>
    public static string Package(string projectRoot, string migrationsPath = "drizzle")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(migrationsPath);

        var root = Path.GetFullPath(projectRoot);
        var migrations = ResolveMigrations(root, migrationsPath);
        var source = Path.Combine(root, ".openai");
        var hosting = Path.Combine(source, "hosting.json");
        var dist = Path.Combine(root, "dist");
        var output = Path.Combine(dist, ".openai");

        ExistsWithoutLinks(source);
        ExistsWithoutLinks(hosting);
        ExistsWithoutLinks(dist);
        ExistsWithoutLinks(output);

        // Copy the original bytes so additional fields and formatting survive a build.
        var bytes = File.ReadAllBytes(hosting);
        using var input = new MemoryStream(bytes, writable: false);
        _ = JsonSerializer.Deserialize<SitesHostingConfig>(input)
            ?? throw new JsonException("Expected an object in .openai/hosting.json.");

        var staging = Path.Combine(dist, $".openai-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        try
        {
            File.WriteAllBytes(Path.Combine(staging, "hosting.json"), bytes);
            if (migrations is not null)
            {
                CopyDirectory(migrations, Path.Combine(staging, "drizzle"));
            }

            if (Directory.Exists(output))
            {
                Directory.Delete(output, recursive: true);
            }

            Directory.Move(staging, output);
            return output;
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static string? ResolveMigrations(string root, string path)
    {
        var parts = path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        if (Path.IsPathRooted(path) || parts.Length == 0 ||
            parts[0].Equals("dist", StringComparison.OrdinalIgnoreCase) ||
            parts.Any(part => part is "." or ".."))
        {
            throw new ArgumentException("Use a project-relative migrations directory outside dist.", nameof(path));
        }

        var current = root;
        foreach (var part in parts)
        {
            current = Path.Combine(current, part);
            if (!ExistsWithoutLinks(current))
            {
                return null;
            }
        }

        return current;
    }

    private static bool ExistsWithoutLinks(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException($"Deployment paths cannot be symbolic links or reparse points: {path}");
            }

            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos().OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            ExistsWithoutLinks(entry.FullName);
            var target = Path.Combine(destination, entry.Name);
            if (entry is DirectoryInfo directory)
            {
                CopyDirectory(directory.FullName, target);
            }
            else
            {
                File.Copy(entry.FullName, target);
            }
        }
    }
}
