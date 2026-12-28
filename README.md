# Incursa.OpenAI.Sites

Incursa's .NET translation of [openai/sites](https://github.com/openai/sites)
provides ChatGPT Sites identity helpers, local sign-in for ASP.NET Core and a
deployment metadata packager. Both libraries target .NET 8 and .NET 10.

| Package | Contents |
| --- | --- |
| `Incursa.OpenAI.Sites` | User and header parsing, safe redirect paths, D1 and R2 configuration, deployment packaging |
| `Incursa.OpenAI.Sites.AspNetCore` | Request extensions, authentication scheme, development middleware and a reference to the core library |

## Install

For an ASP.NET Core app, install the integration package. It includes the core library as a dependency.

```sh
dotnet add package Incursa.OpenAI.Sites.AspNetCore
```

For identity helpers and deployment tooling alone, install the core package.

```sh
dotnet add package Incursa.OpenAI.Sites
```

## Try local sign-in

From the repository root, create a temporary web app and reference the local project.

```sh
demo="$(mktemp -d)/Demo"
dotnet new web -f net10.0 -o "$demo"
dotnet add "$demo/Demo.csproj" reference src/Incursa.OpenAI.Sites.AspNetCore/Incursa.OpenAI.Sites.AspNetCore.csproj
```

Replace `$demo/Program.cs` with the following example.

```csharp
using Incursa.OpenAI.Sites;
using Incursa.OpenAI.Sites.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddChatGPTSitesAuthentication();
builder.Services.AddAuthorization();

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.UseChatGPTSitesLocalAuth();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", (HttpContext context) =>
    Results.Ok(new
    {
        User = context.GetChatGPTUser(),
        SignIn = ChatGPTSitesPaths.SignInPath("/profile"),
        SignOut = ChatGPTSitesPaths.SignOutPath()
    }));

app.MapGet("/profile", (HttpContext context) =>
    Results.Ok(context.GetChatGPTUser())).RequireAuthorization();

app.Run();
```

```sh
ASPNETCORE_ENVIRONMENT=Development dotnet run --project "$demo" --no-launch-profile --urls http://localhost:5080
```

Visit `http://localhost:5080/profile`. The challenge redirects to
local sign-in and back to the profile as Seedy (`local_seedy`, `seedy@sites.test`).
Visit `http://localhost:5080/signout-with-chatgpt` to clear the cookie.
For a different local identity, pass a delegate to `UseChatGPTSitesLocalAuth`
and set `UserId`, `Email` and the unescaped `FullName`.

**Trust boundary.** Enable the simulator only in development, before authentication
and before any middleware that rewrites the connection address or host. Keep the
development server on loopback. Its cookie is a fixed, unsigned flag.

In production, restrict access to a trusted Sites host that removes all
client-supplied `oai-authenticated-user-*` headers and sets verified identity
headers. The library reads those headers directly. A client that can reach the
app without going through that host could impersonate another user.

`AddChatGPTSitesAuthentication()` sets the default scheme to `ChatGPTSites`.
The principal carries name identifier, email and display name claims. Use
`UserId` as the stable key. The request and context `GetChatGPTUser()` helpers
also work independently of the scheme. In a custom endpoint,
`context.RequireChatGPTUser("/profile")` redirects anonymous requests. Return
immediately when it returns null.

## Package a site

The source of binding names is `.openai/hosting.json`. To enable both default
bindings, use the following file.

```json
{
  "d1": "DB",
  "r2": "FILES"
}
```

Use JSON `null` for a disabled binding. To generate the same configuration in
a build tool, serialize `SitesHostingConfig.FromAddOns(d1: true, r2: true)`
with `System.Text.Json`. Call the packager after building the site.

```csharp
using Incursa.OpenAI.Sites;

var metadataPath = SitesDeploymentPackager.Package(projectRoot);
```

Each call replaces `dist/.openai` under the specified project root. It validates
and copies the required hosting file byte for byte, then includes the optional
`drizzle` tree. Supply `migrationsPath: "db/migrations"` to read a different
project-relative source. The output remains `dist/.openai/drizzle`. Other
files in `dist` remain untouched. This step prepares metadata only. The
application build, host runtime and resource provisioning are separate.

## Local development

Use the .NET 10 or 11 SDK with the .NET 8 and 10 runtimes and ASP.NET Core 10.
The core tests run on both targets. The ASP.NET Core integration tests use
TestServer on .NET 10.

```sh
dotnet build Incursa.OpenAI.Sites.slnx -c Release
dotnet test Incursa.OpenAI.Sites.slnx -c Release
dotnet pack Incursa.OpenAI.Sites.slnx -c Release -o artifacts/packages
```

See the [upstream baseline](https://github.com/incursa/openai-sites-dotnet/blob/main/docs/upstream-baseline.md) for the pinned sources,
protocol decisions and deferred tooling. Incursa licenses this translation
under [Apache 2.0](https://github.com/incursa/openai-sites-dotnet/blob/main/LICENSE).
[NOTICE.md](https://github.com/incursa/openai-sites-dotnet/blob/main/NOTICE.md) includes the upstream MIT license.
