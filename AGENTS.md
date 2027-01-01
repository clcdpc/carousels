# carousels — repository guidance

Library websites embed this .NET 10 service's browser client to display
Polaris record sets. Read the [service overview](README.md), [client API](samples/client-side/README.md)
and [host setup](src/Program.cs). A working local page alone cannot establish
compatibility with deployed embeds.

## Contracts to protect

- Exercise [both actions](src/Controllers/HomeController.cs) at `/home/jsonp`
  and `/home/jsonp2` over HTTP. Preserve cross-origin GETs, `rsid`, `ctx`,
  `size`, the fallback context of 1 and default small covers. Compare JSON
  field names, catalog links, image URLs, media types and UTF-8 behavior.
  Only the exact `callback=callback` value selects the legacy JavaScript
  wrapper. Test omitted and unrelated callbacks, quotes and non-ASCII titles.
- Keep [Polaris access](src/Providers/CarouselItems/PolarisDbCarouselItemProvider.cs)
  read-only and parameterized. Exercise empty sets, missing ISBN or UPC
  values and the 250-item cap. Account for randomized selection. Check
  eligibility and bounds without assuming a stable first record.
- Preserve [the Splide loader](src/wwwroot/content/clc-splide-carousel.js),
  public data attributes, JavaScript API and versioned stylesheet selection.
  Keep existing `/js/clc-carousel.js` and `/css/clc-carousel.css` URLs working.
  Check dependency order, duplicate scripts and multiple carousels on a page.
  Render untrusted titles as text and verify link and image URL handling.
- Trace configuration from [startup](src/Program.cs). When migrating sources,
  preserve effective values, including base settings and environment overrides.
  Document migration and recovery if paths change. Keep operational settings,
  credentials and real database content out of fixtures and published samples.

## Verification

From the repository root with the .NET 10 SDK run

    dotnet restore src/Carousels.sln
    dotnet build src/Carousels.sln -c Release --no-restore
    dotnet test src/Carousels.sln -c Release --no-build

[Startup tests](tests/StartupTests.cs) exercise the real pipeline without Polaris. For service changes use isolated
providers and synthetic record sets. For browser changes point disposable
copies of [automatic loading](samples/client-side/index.html) and
[manual imports](samples/client-side/manual-import.html) at local test assets
and responses from a separate origin. Avoid calls to production systems.
Check hidden-to-visible containers, keyboard focus, accessible names, narrow
layouts, empty results and failed loads. Record browser and HTTP evidence
separately from the build and identify any untested legacy behavior.

## Design and proportionality

Choose the simplest complete solution. Distinguish required outcomes and
explicit constraints from examples and suggested approaches. Prefer existing
platform and library capabilities. Justify new abstractions, settings,
dependencies and restrictions with a concrete need or credible failure.
Check which supported uses a restriction would exclude.

Give each decision and its state one owner. If fixes keep creating exceptions,
revisit ownership and ordering. Simplify the affected path where useful.
Keep record selection and embed compatibility in the application. Reuse
shared configuration and deployment checks where they cover the same failure.

## Implementation and delivery

- Read the request, linked decisions, affected code, tests and CI. For substantial
  work, map each requirement to evidence and identify behavior to preserve.
  Resolve consequential conflicts first. Trace shared callers, fix the cause
  and keep unrelated changes intact. Use braces even for single statements.
- Fetch the latest remote `master` and start a short-lived branch at its tip.
  Never implement directly on the integration branch. Use
  `codex/i<issue-number>-<short-description>` for the primary issue or
  `codex/<short-description>` for unnumbered work. Continue follow-ups on
  the existing branch and PR without renaming them.
- Handle batches sequentially in one checkout and one PR in the requested
  or dependency order. Check interactions as you go. Use parallel agents or
  separate implementation worktrees only on explicit request.
- For defects, reproduce where feasible and test the fix, failure paths and
  a passing control. Review the full diff, verify the combined result, commit
  and push. Open or update the PR against `master`. Leave it open. Merge,
  tag, publish, deploy or change external systems only with explicit authorization.
- For documentation changes, check links, commands and claims against the
  current tree. Report what ran, passed, failed or was skipped and why.
  Keep required CI gates intact. Separate simulated evidence from live results.

## PR closure audits

For a closure audit, follow-up audit or merge-readiness review, the PR number
is enough. Stay read-only and keep feedback private unless directed otherwise.
Preserve the checkout and isolate temporary probes.

1. Fetch the published head and current target. Record both SHAs, the merge
   base and the tested revision. Read the PR, requirements, discussion and
   previous findings. Inspect every changed file against the agreed scope.
2. Trace affected callers, failures and side effects. Check fixture fidelity
   and weakened assertions. Repeat the full review on follow-ups, including
   prior findings, interactions and previously passing behavior. Reuse valid
   evidence and rerun missing or invalidated checks.
3. Give each material finding a severity, location, expected and observed
   behavior, baseline comparison, evidence, impact, cause and smallest fix.
   Tie it to a requirement, supported behavior or material risk. Check whether
   the change or proposed fix adds needless complexity or excludes valid uses.
   Separate baseline defects, optional hardening and design preferences.
4. Recheck both tips and reconcile changes. Report functional approval
   (GRANTED or WITHHELD), hosted CI and applicable checks (PASS, FAIL,
   NOT REQUIRED or UNVERIFIED),
   limitations and one READY or NOT READY verdict. Require the agreed behavior,
   no material regressions and all mandatory verification for READY. Separate
   post-deployment acceptance. Never count an unrun check as a pass.
   Stop when the agreed criteria are met and material issues are resolved.
5. For required corrections, supply one follow-up Codex task in a single
   fenced text block. Require verification, commit and push on the same PR
   branch and leave the PR open.
