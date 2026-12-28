# Upstream baseline

This translation follows [openai/sites at 7eb9d4b9cf93ad7e64aebc8a5ca70e29ec2cfb94](https://github.com/openai/sites/tree/7eb9d4b9cf93ad7e64aebc8a5ca70e29ec2cfb94)
on `main`, committed 2026-08-21 13:37:51 -0700. The upstream packages are
`@openai/create-sites` 0.3.0 and `@openai/sites-vite-plugin` 0.2.0.
[NOTICE.md](../NOTICE.md) reproduces OpenAI's MIT license.

## Translation map

Paths in this table are relative to the upstream `packages` directory.

| Source | .NET equivalent |
| --- | --- |
| `create-sites/templates/addons/auth/app/chatgpt-auth.ts` | `ChatGPTUser`, `ChatGPTSitesHeaders.Parse` and `ChatGPTSitesPaths` implement the header and return URL contract. ASP.NET Core request extensions replace Next.js `headers()` and `redirect()`. |
| `create-sites/src/index.ts`, `create-sites/templates/vinext/.openai/hosting.json` | `SitesHostingConfig.FromAddOns` chooses `DB` and `FILES` independently. The JSON fields `d1` and `r2` are nullable strings. Auth and UI choices do not change them. |
| `create-sites/templates/vinext/vite.config.ts`, `create-sites/templates/addons/d1` and `create-sites/templates/addons/r2` | `ToLocalBindings()` projects configured names into `d1_databases` and `r2_buckets` with template names and the local placeholder database ID. These descriptors stay separate from hosting.json. |
| `sites-vite-plugin/src/index.ts` → `configureServer` | `UseChatGPTSitesLocalAuth` simulates development sessions before downstream authorization. ASP.NET Core exposes a shared header dictionary in place of Node's parsed and raw header lists. |
| `sites-vite-plugin/src/index.ts` → `configResolved` and `closeBundle` | An explicit `SitesDeploymentPackager.Package(projectRoot)` call uses the supplied site root and refreshes only `dist/.openai`. No middleware or simulated identity is written to the site. |

## Protocol decisions

- Both ID and email are required. The parser reads the name only for the exact
  `percent-encoded-utf-8` marker. Malformed escapes or invalid UTF-8 fall back
  to the email for display. The ASP.NET Core adapter treats multiple values
  for a single identity field as ambiguous.
- Return URLs preserve local paths, queries and fragments. The builders use
  JavaScript component escaping. The normalizer rejects authority prefixes
  and the three reserved endpoints after removing dot segments. It checks
  percent-escaped endpoint names because ASP.NET Core can decode them. It also
  rejects a leading double slash created by normalization, so a relative
  Location cannot become a network-path redirect.
- The simulator strips incoming identity headers and removes its own cookie
  even on requests that continue anonymously outside loopback. It checks
  the request target against the host and scheme. Only `localhost`,
  `127.0.0.1` and `[::1]` qualify, with a peer address of `127.0.0.1`,
  `::1` or `::ffff:127.0.0.1`. Exactly one `__sites_local_auth=1` pair
  enables the local identity on ordinary routes.
- Nonlocal authentication requests receive 403. The local callback returns
  501. For sign-in and sign-out, cross-site rejection precedes prefetch
  suppression and method checks. Successful GET requests redirect with
  302 and POST sign-out uses 303. All simulator responses use private,
  no-store caching.
- The .NET scheme translates a challenge into a sign-in redirect. The direct
  require helper signals the redirect with a null result, so the endpoint
  must stop processing. Production identity verification belongs to the
  trusted upstream host.
- The packager validates the hosting object and stages the input tree before
  replacing the previous output. It rejects symbolic links in deployment
  paths, traversal and migration sources under `dist`. Unknown JSON fields
  survive the byte-for-byte copy.

## Coverage and scope

`sites-vite-plugin/test/sites.test.ts` maps to the TestServer identity and
endpoint tests and the core filesystem tests. The single plugin registration
test becomes separate checks for development middleware and build packaging.
`create-sites/test/create-sites.test.ts` supplies the binding combinations
and order independence checks. Additional tests cover authentication claims,
challenges, UTF-8 errors, redirect normalization, invalid input and HTTPS.

The translation omits the interactive Node initializer, package manager
selection and installation, Vinext and Next.js project generation, React,
Tailwind and shadcn/ui templates. Cloudflare Workers execution, Wrangler,
Miniflare, database access and Drizzle schema generation remain outside
these libraries. The packager accepts existing migrations and does not
provision infrastructure or deploy an ASP.NET Core runtime.
