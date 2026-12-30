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

Carousels uses Clc.Configuration to read **`%ProgramData%\clc-carousels\Config\application.json`** on Windows in every environment. For development, create the directory and save the [sanitized example](samples/application.example.json) at that path. Set `Database:Server` to the approved non-production SQL Server name. Grant the running identity read access to the file and the required Polaris tables. The connection uses the `Polaris` database, Windows integrated security and `TrustServerCertificate=True`. No SQL password is needed.

From the repository root with the .NET 10 SDK, run

```powershell
dotnet restore src/Carousels.sln
dotnet build src/Carousels.sln -c Release --no-restore
dotnet run --project src/Carousels.csproj --launch-profile http
```

The HTTP profile listens on `http://localhost:5082`. Ordinary builds and publishes have a synthetic identity, so anonymous `GET /health/ready` returns 503 even when the service is running.

### Migrate before replacement

1. Securely back up the old site, IIS settings and **both** legacy files outside the managed tree. Record the old `ASPNETCORE_ENVIRONMENT` on each host. Start with the effective host defaults from `appsettings.json` and `appsettings.{Environment}.json`. The example includes the repository's logging and `AllowedHosts` defaults.
2. Overlay `Config\settings.json`, then `Config\settings.<ASPNETCORE_ENVIRONMENT>.json` from the old working directory (for example, `Config\settings.Production.json`), then environment overrides such as `Database__Server`. Merge by key, retaining base-only values. Review effective logging, allowed hosts, listeners and HTTPS redirection. Store the result as nested JSON in the single external file. Use the DEV host's own values even though its runtime is `Production`.
3. Restart after edits. Missing or malformed files and blank or absent `Database:Server` stop startup. Check the reported path and pool read access. Application settings no longer merge local files, environment variables or arguments. Host environment and listener defaults such as `ASPNETCORE_URLS` still work. Keep operational files and credentials out of source, publish directories and workflow inputs.

## Managed IIS deployment

[Contract 4](.clc/release.json) uses [Clc.Deployment beta.23][toolkit], SDK 10.0.405 and [the application lock](src/packages.lock.json). There is no test project. Follow the [lock regeneration instructions][build] after dependency changes. **Verify deployment integration** checks DEV on PRs and all four packages on manual dispatch.

- **Administrators** need separate DEV and Production Windows Server 2022 x64 hosts, IIS management tools, the x64 .NET 10 Hosting Bundle installed after IIS, Git and stable x64 PowerShell 7.6.6 or later in 7.x. Use a dedicated in-process site and single-worker pool with anonymous access, trusted local HTTPS and a separate least-privilege runtime account.
- **GitHub owners** should [protect master and release tags, enable immutable releases and restrict privileged runners][github]. Verify selected repository access to `clc-deployment-dev` and `clc-deployment-production`. Commissioning and deployment select these organization groups by channel. Each server has one shared Windows x64 runner with default labels. Keep PR and general CI work on hosted runners and verify active all-workflow actor restrictions.
- **Environments** — Use `carousels-dev` and `carousels-production`. Select branch `master` for commissioning in both environments and tag `v*.*.*-dev.*` for DEV or `v*.*.*` for Production. The toolkit checks the exact tag and channel. Set `CLC_RUNTIME_ACCOUNT` and optional fresh-site `CLC_HTTPS_BINDINGS` only in each environment.
- **Fresh host** — dispatch **Initialize Deployment Host** on protected `master` for the target. Review **Preview** before **Initialize** on an unused namespace. Keep the site and pool stopped while provisioning pool credentials in IIS, logon rights, bindings, certificate, SQL access and external configuration. Grant the worker read/execute on `Application` and `Config`.
- **Existing site** — schedule exclusive maintenance, resolve pending operations and verify the dedicated site already points at `%ProgramData%\clc-carousels\Application`. Confirm the account, pool, bindings and ACLs. Follow [adoption prerequisites][setup]. With clean deployment storage, select **Adopt existing** for both **Preview** and **Initialize**, supply differing site/pool names and leave HTTPS overrides empty. Confirm `Adopted`. Keep matching managed records and skip initialization on routine upgrades.
- **Validate** with adoption unchecked and overrides cleared. Expect `ReadyForFirstDeployment` or `ReadyForDeployment`. Validate checks the host. Application configuration is checked at startup.

### DEV acceptance and recovery

Authorized `vX.Y.Z-dev.N` tags target DEV with the Production runtime. Stable tags target Production from protected master history. Beta and RC tags only publish artifacts.

On DEV, verify TLS, one worker, automatic startup and the receipt in `Deployment\state.json`. Anonymous HTTPS `GET /health/ready` must return 200, `no-store`, contract 2, `ready`, `carousels`, the expected release ID and commit, and `Production`. Readiness does not query Polaris. Test both JSON actions, the legacy callback, catalog links, covers and cross-origin sample embeds with approved DEV records. Confirm external configuration survives replacement.

For preparation failures, correct the cause and retry the failed deployment job. After a failed cutover, keep IIS stopped and preserve state, the attempt and its verified backup. Follow [recovery][recovery] with the pinned toolkit and unresolved attempt ID to restore via `Restore-ClcIisDeployment` or authorize repair forward. Restore compatible external settings separately. First-install restore leaves IIS stopped. Before restarting a pre-migration version, restore both legacy files and its original environment.

[toolkit]: https://github.com/clcdpc/clc-deployment/tree/a981e65ca4c9791a372d33523b3138974541c8f6
[build]: https://github.com/clcdpc/clc-deployment/blob/a981e65ca4c9791a372d33523b3138974541c8f6/docs/shared-release-orchestration.md#create-and-maintain-the-locks
[github]: https://github.com/clcdpc/clc-deployment/blob/a981e65ca4c9791a372d33523b3138974541c8f6/docs/github-setup.md
[setup]: https://github.com/clcdpc/clc-deployment/blob/a981e65ca4c9791a372d33523b3138974541c8f6/docs/setup-guide.md#adopt-an-existing-host
[recovery]: https://github.com/clcdpc/clc-deployment/blob/a981e65ca4c9791a372d33523b3138974541c8f6/docs/deployment.md#retry-and-recovery
