# CLC Carousels

CLC Carousels provides a public JSON carousel service backed by Polaris record sets and a browser-side Splide carousel that can be embedded on library websites.

## Client-side setup

New integrations should use the Splide-based client served from `/content`:

```html
<script src="https://carousels.clcohio.org/content/clc-splide-carousel.js"></script>
```

The script automatically loads Splide 4.1.4 CSS and JavaScript plus the CLC carousel stylesheet, then initializes every `.clc-carousel[data-rsid]` element on the page.

A minimal carousel is:

```html
<section
    class="clc-carousel"
    data-rsid="92105"
    data-branch-id="17"
    data-title="Featured Titles">
</section>
```

See [the client-side sample and documentation](samples/client-side/README.md) for all supported attributes, dependency-loading options, accessibility behavior, the JavaScript API, and manual dependency imports.

## Samples

The current browser examples are in [`samples/client-side`](samples/client-side):

- `index.html` demonstrates the recommended one-script setup.
- `manual-import.html` demonstrates explicit Splide/CSS imports with automatic dependency loading disabled.

The legacy `/js/clc-carousel.js` and `/css/clc-carousel.css` assets remain in the project for existing consumers. New integrations should use `/content/clc-splide-carousel.js` and `/content/clc-splide-carousel.css`.

## Service endpoint

The browser client requests:

```text
/home/jsonp?rsid=<record-set-id>&ctx=<branch-or-context-id>
```

The endpoint returns JSON unless the legacy `callback=callback` parameter is supplied.

## Configuration and development

Carousels uses Clc.Configuration to read **`%ProgramData%\clc\carousels\Config\application.json`** on Windows in every environment. For development, create the directory and save the [sanitized example](samples/application.example.json) at that path. Set `Database:Server` to the approved non-production SQL Server name. Grant the running identity read access to the file and the required Polaris tables. The connection uses the `Polaris` database, Windows integrated security and `TrustServerCertificate=True`. No SQL password is needed.

From the repository root with the .NET 10 SDK, run

```powershell
dotnet restore src/Carousels.sln
dotnet build src/Carousels.sln -c Release --no-restore
dotnet test src/Carousels.sln -c Release --no-build
dotnet run --project src/Carousels.csproj --launch-profile http
```

The HTTP profile listens on `http://localhost:5082`. Ordinary builds and publishes have a synthetic identity, so anonymous `GET /health/ready` returns 503 even when the service is running.

Run `dotnet Carousels.dll --clc-appdata-directory` beside a built or published DLL to discover the selected root before startup. For a separate development instance, put `{"ClcConfiguration":{"ApplicationDirectoryName":"carousels-local"}}` in `appsettings.json` beside that DLL. Confirm the result ends in `clc\carousels-local` and provision only that folder. Keep this local file out of release artifacts. An override selects a different last segment without changing the application ID. The deployment toolkit always selects the canonical path.

### Migrate before replacement

**From the flat deployment** back up `%ProgramData%\clc-carousels\Config\application.json` and inspect archived `-legacy` directories and the active IIS content root. Copy the reviewed effective JSON object unchanged to the new `Config\application.json`. Preserve `Database:Server`, `Logging:LogLevel`, `AllowedHosts`, listener and any Kestrel settings. Obtain a missing server and approved host list from the operator. Never substitute the example server. Do not overlay older files on an authoritative snapshot.

**From a pre-ProgramData installation** reconstruct that object as follows.

1. Securely back up the old site, IIS settings and **both** legacy files outside the managed tree. Record the old `ASPNETCORE_ENVIRONMENT` on each host. Start with the effective host defaults from `appsettings.json` and `appsettings.{Environment}.json`. The example includes the repository's logging and `AllowedHosts` defaults.
2. Overlay `Config\settings.json`, then `Config\settings.<ASPNETCORE_ENVIRONMENT>.json` from the old working directory (for example, `Config\settings.Production.json`), then environment overrides such as `Database__Server`. Merge by key, retaining base-only values. Review effective logging, allowed hosts, listeners and HTTPS redirection. Store the result as nested JSON in the single external file. Use the DEV host's own values even though its runtime is `Production`.
3. Restart after edits. Missing or malformed files and blank or absent `Database:Server` stop startup. Check the reported path and pool read access. Application settings no longer merge local files, environment variables or arguments. Host environment and listener defaults such as `ASPNETCORE_URLS` still work. Keep operational files and credentials out of source, publish directories and workflow inputs.

Clc.Logging replaces the default console providers. Both output paths keep the category, event ID, severity and exception type. Raw messages, embed URLs and provider exception details are omitted even at verbose levels. Collect `Logs\yyyy-MM-dd.log` and stderr on failure or recycle overlap. The file uses server-local dates and no size limit. `Logging:File:Enabled` defaults to true and `RetentionDays` to 30 prior days plus today. Retire `MaxArchiveFiles` and `MaxFileSizeBytes` if present. Keep historical logs and collector offsets separately. There is no application-managed key ring, login or scheduled process. Preserve any existing keys for rollback.

## Managed IIS deployment

[Contract 4](.clc/release.json) uses [Clc.Deployment toolkit beta.27][toolkit], SDK 10.0.405 and [the application lock](src/packages.lock.json). The toolkit supports the existing exact `Clc.Deployment.AspNetCore` beta.25 reference without changing either lock. [Service tests](tests/Carousels.Tests.csproj) run with the [test lock](tests/packages.lock.json) in each qualified build. Follow the [lock regeneration instructions][build] after dependency changes. **Verify deployment integration** checks DEV on PRs and all four packages on manual dispatch.

- **Administrators** need separate DEV and Production Windows Server 2022 x64 hosts, IIS management tools, the x64 .NET 10 Hosting Bundle installed after IIS, Git and stable x64 PowerShell 7.6.6 or later in 7.x. Use a dedicated in-process site and single-worker pool with anonymous access, trusted local HTTPS and a separate least-privilege runtime account.
- **GitHub owners** should [protect master and release tags, enable immutable releases and restrict privileged runners][github]. Verify selected repository access to `clc-deployment-dev` and `clc-deployment-production`. Commissioning and deployment select these organization groups by channel. Each server has one shared Windows x64 runner with default labels. Keep PR and general CI work on hosted runners and verify active all-workflow actor restrictions.
- **Environments** — Use `carousels-dev` and `carousels-production`. Select branch `master` for commissioning in both environments and tag `v*.*.*-dev.*` for DEV or `v*.*.*` for Production. The toolkit checks the exact tag and channel. Set `CLC_RUNTIME_ACCOUNT` and `CLC_HOSTNAME` only in each environment. Advanced `CLC_HTTPS_BINDINGS` and the dispatch override may contain explicit bindings only with hostname mode unset.
- **Fresh host** — dispatch **Initialize Deployment Host** on `master` under the repository policy for the target. Review **Preview** before **Initialize** on an unused namespace. Keep the site and pool stopped while provisioning pool credentials in IIS, logon rights, bindings, certificate, SQL access and external configuration.
- **Flat DEVWEB** — freeze old retries and stop writers. Back up IIS, permissions, configuration, logs and the whole deployment namespace. Resolve pending attempts with the old pin. For verified initialization only, archive the old resources outside active paths and recommission the `carousels` site and pool after approval. A flat root blocks provisioning. For valuable managed history follow the [same-ID move][move] with a verified independent copy and Preview before Apply. Preserve receipts and attempts. Adoption cannot move storage.
- **Permissions** — retain secure provisioning. Add only required access without changing ownership, denies, inheritance or existing grants. Grant directory-only traversal and metadata access on `clc` and this root, read/execute on `Application`, read on `Config`, modify on `Logs`, and no ordinary access to siblings, `Deployment` or `Inbox`. Escalate excessive access for review.
- **TLS** — review HTTP 80 and SNI HTTPS 443 in Preview. The toolkit assigns an eligible certificate or defers. If deferred, an administrator can start the site for win-acme, check assignment, then stop site and pool and confirm worker exit. Use **ConfigureHttps** on a stopped, undeployed managed target to complete the pair or assign an installed certificate. Keep HTTP and manage renewals externally. [Host setup][setup].
- **Validate** with adoption unchecked and overrides cleared. Require trusted HTTPS and `ReadyForFirstDeployment` or `ReadyForDeployment`. During deployment the staged application checks that the explicit configuration path agrees with discovery, parses the file and checks `Database:Server` before IIS shutdown. A mismatch means the staged identity or configuration path needs review. This check opens no SQL connection. Verify logging and actual database access under the runtime account.

### DEV acceptance and recovery

Authorized `vX.Y.Z-dev.N` tags target DEV with the Production runtime. Stable tags target Production from master history. Beta and RC tags only publish artifacts.

On DEV, verify TLS, one worker, automatic startup and the receipt in `Deployment\state.json`. Anonymous HTTPS `GET /health/ready` must return 200, `no-store`, contract 2, `ready`, `carousels`, the expected release ID and commit, and `Production`. Readiness does not query Polaris. Test both JSON actions, the legacy callback, catalog links, covers and cross-origin sample embeds with approved DEV records. Confirm external configuration survives replacement.

For preparation failures, correct the cause and retry the failed deployment job. After a failed cutover, keep IIS stopped and preserve state, the attempt and its verified backup. Follow [recovery][recovery] with the pinned toolkit and unresolved attempt ID to restore via `Restore-ClcIisDeployment` or authorize repair forward. Restore compatible external settings separately. First-install restore leaves IIS stopped. Never start flat binaries against the nested layout. Before new writes, use the documented layout rollback where applicable. Otherwise preserve new evidence and reconcile writes before restoring the old site, pins, settings, access and collectors together.

[toolkit]: https://github.com/clcdpc/clc-deployment/tree/ca6497abc793202513bf2df95e7b8b0b331ebaa1
[build]: https://github.com/clcdpc/clc-deployment/blob/ca6497abc793202513bf2df95e7b8b0b331ebaa1/docs/shared-release-orchestration.md#create-and-maintain-the-locks
[github]: https://github.com/clcdpc/clc-deployment/blob/ca6497abc793202513bf2df95e7b8b0b331ebaa1/docs/github-setup.md
[setup]: https://github.com/clcdpc/clc-deployment/blob/ca6497abc793202513bf2df95e7b8b0b331ebaa1/docs/setup-guide.md
[move]: https://github.com/clcdpc/clc-deployment/blob/ca6497abc793202513bf2df95e7b8b0b331ebaa1/docs/programdata-migration.md
[recovery]: https://github.com/clcdpc/clc-deployment/blob/ca6497abc793202513bf2df95e7b8b0b331ebaa1/docs/deployment.md#retry-and-recovery
