# Contributing

Work happens on `develop`; open pull requests against it. `main` holds released versions.

## Building and testing

Requirements: the .NET SDK version pinned in `global.json` (currently 10.0.405).

```sh
dotnet build -warnaserror
dotnet test
```

Warnings are errors, and analyzers run at the `latest-recommended` level.

The contract tests in `tests/Splitwise.Tests/Contract` check every endpoint against `openapi/splitwise.bundled.json`:
the request must use the documented method and path, a response built from the documented schema must be readable,
the response examples of the spec must succeed or fail as documented, and every documented error status must throw its
exception type (for example 404 → `SplitwiseNotFoundException`).

CI also publishes `samples/ConsoleNoDi` with Native AOT, so trimming or AOT warnings in the library fail the build.
Publishing it locally on Windows needs the "Desktop development with C++" workload of Visual Studio.

### Integration tests

The tests in `tests/Splitwise.IntegrationTests` call the live API and are skipped unless `SPLITWISE_API_KEY` is set:

```sh
export SPLITWISE_API_KEY=<your key>          # PowerShell: $env:SPLITWISE_API_KEY = "<your key>"
dotnet test --project tests/Splitwise.IntegrationTests
```

- `ReadOnlyTests` read every list and single item (users, groups, friends, expenses with paging, notifications,
  currencies, categories) and check error handling with an unknown expense and an invalid key. `update_user` is
  called with your own first name, so nothing changes.
- `RoundTripTests` create a group named `splitwise-dotnet test <time>`, delete and restore it, add an expense, update
  it, comment on it, delete and restore it, and finally delete the group. The group is deleted even if a step fails.
  It stays in your account's deleted groups.
- `OAuthTests` run only with `SPLITWISE_CLIENT_ID` and `SPLITWISE_CLIENT_SECRET` set. They send an invalid code to
  the token endpoint and check that it throws `SplitwiseOAuthException`. Splitwise answers an invalid code and invalid
  app credentials alike (an HTML 404 page), so only a full sign-in in a browser shows that the credentials work.

They are not run in CI. Use an account you test with: the round trip creates real data, and Splitwise may send
notifications about it.

## Repository layout

```
src/Splitwise/                                    the client library
src/Splitwise.Extensions.DependencyInjection/     dependency injection integration
tests/Splitwise.Tests/                            unit and contract tests
tests/Splitwise.IntegrationTests/                 tests against the live API (opt-in)
samples/ConsoleNoDi/                              console sample without DI, published with Native AOT
samples/WorkerWithDi/                             generic host sample with DI
openapi/                                          the Splitwise OpenAPI spec the models are built from
eng/                                              maintenance scripts
```

## Updating the Splitwise API spec

The data models are built from the official OpenAPI spec in
[splitwise/api-docs](https://github.com/splitwise/api-docs). To import the latest version:

```sh
dotnet run eng/update-spec.cs                          # latest commit on main
dotnet run eng/update-spec.cs -- --ref <ref>           # a specific branch, tag or commit
dotnet run eng/update-spec.cs -- --summary summary.md  # also write the summary to a Markdown file
```

The wrappers `eng/update-spec.sh` and `eng/update-spec.ps1` do the same and pass their arguments on.

Updating needs [Node.js](https://nodejs.org/) (for `npx`) in addition to the .NET SDK. Building and testing the
library does not.

The script currently:

1. Resolves the ref to an exact commit through the GitHub API.
2. Downloads that commit and replaces `openapi/upstream/` with the spec files (`splitwise.yaml`, `paths/`, `schemas/`,
   `responses/`).
3. Bundles the multi-file spec into `openapi/splitwise.bundled.json` with
   [Redocly CLI](https://redocly.com/docs/cli/) (version pinned in the script). Schemas that upstream only references
   by file become named entries under `components/schemas`.
4. Gives every schema and response exactly one PascalCase name (for example `User`, `Expense`, `ByShares`), so the
   generated C# types get clean names. Names that need a manual choice are listed as overrides in the script
   (`schemas/expense/common.yaml` becomes `ExpenseCommon`).
5. Moves request and response bodies that upstream writes inline into `components/schemas`, named after their
   endpoint: `CreateGroupRequest`, `CreateGroupResponse`, `CreateGroup400Response`.
6. Applies `openapi/patches.json` to fix known errors in the upstream spec (see below) and writes the result to
   `openapi/splitwise.bundled.json`.
7. Generates the internal data classes in `src/Splitwise/Generated/SplitwiseDtos.g.cs` with
   [NSwag](https://github.com/RicoSuter/NSwag) (a local dotnet tool, see `.config/dotnet-tools.json`; settings in
   `openapi/nswag.json`).
8. Writes the imported commit and its date to `openapi/SPEC_VERSION`.
9. Runs `dotnet build -warnaserror` and `dotnet test`.
10. Prints a summary: endpoints (method and path) and schemas added, removed or changed, generated types added or
    removed, and the build and test results.

The script exits with 1 if the build or the tests fail. The files are updated and the summary is printed anyway,
so you can see what broke. Running it twice for the same commit produces no changes. Set `GITHUB_TOKEN` if you hit
the GitHub API rate limit.

The public API does not change during an update: the generated types are internal, and the public models are written
by hand.

If Splitwise adds, removes or retags an endpoint, the endpoint coverage tests fail (step 9) and list each difference
between `openapi/splitwise.bundled.json` and the endpoint registry in `src/Splitwise/Internal/Endpoints.cs`. The
registry has one group per documentation tag, and each group matches a property of `ISplitwiseClient`. If a response
changes in a way the client cannot read, the contract tests fail and name the endpoint.

### Weekly update pull request

The workflow `.github/workflows/update-spec.yml` runs the script every Monday at 06:00 UTC, and on demand from the
Actions tab (optionally with an upstream ref). If anything changed, it commits to the branch
`chore/update-splitwise-spec` and opens a pull request against `develop` with the summary as its description. While
that pull request is open, later runs replace the branch and update the pull request, so there is only ever one
pending update, always against the latest spec. A failing build or test is marked in the pull request title. It never
pushes to `develop` or `main` itself.

One-time setup: in the repository settings under Actions → General, enable "Allow GitHub Actions to create and
approve pull requests". Pull requests opened with the built-in token do not trigger other workflows, so `ci.yml` does
not run on them; the update itself builds and tests, and the result is in the description.

### Generated code

`src/Splitwise/Generated/` is generated. Never edit it by hand: the next update overwrites it. Fix the spec with a
patch instead (see below).

The generated classes are `internal` in the namespace `Splitwise.Generated`. They only serve to read and write
the JSON. The public models in `Splitwise.Models` are written by hand and mapped from them, so a spec update never
changes the public API unnoticed.

Enum-like values (for example a group's `type`) are generated as plain `string` properties, not C# enums: a
generated enum would fail to read any value Splitwise adds later. The public models convert them to enums with an
`Unknown` member. `splitwise.bundled.json` keeps the allowed values.

### Fixing errors in the upstream spec

Errors in the upstream spec (for example IDs declared as 32-bit integers) are fixed in `openapi/patches.json`,
never in generated code. The file is an [RFC 6902 JSON Patch](https://datatracker.ietf.org/doc/html/rfc6902)
supporting `add`, `remove`, `replace` and `test`, applied to the bundled spec after renaming, so paths use the
final names:

```json
{"op": "add", "path": "/components/schemas/User/properties/id/format", "value": "int64"}
```

To add a patch: add the operation to `patches.json`, explain it in `openapi/patches.md`, and run the update script.
When a patch no longer applies because upstream changed, the update fails and names the operation. Fix or remove
it and run the script again. To patch an array element by position, put a `test` operation in front of it (as the
existing query parameter patches do), so a reordering upstream fails instead of patching the wrong element.

The files in `openapi/` belong to Splitwise and are not covered by this project's MIT license (see `NOTICE`).

## Versioning and releases

Versions follow [Semantic Versioning](https://semver.org/). Both packages share the `<Version>` in
`Directory.Build.props`, which is set from the release branch name. To release:

1. Create the branch `release/<version>` from `develop`, for example `release/0.2.0`, and push it.
   `.github/workflows/release-branch.yml` sets `<Version>` to `0.2.0` and commits it to the branch. A name that is not
   a version (`major.minor.patch`, optionally with a pre-release suffix such as `-beta.1`) fails the workflow.
2. Merge the changes for the release into the release branch through pull requests.
3. Merge the release branch into `develop` with a pull request. The release branch can be deleted afterwards.
4. Merge `develop` into `main` with a pull request. Use a merge commit, not squash, so `main` and `develop` keep the
   same history.

`main` only ever receives changes from `develop`. Wait with other merges into `develop` until the release is out, or
they are released with it.

When a new version reaches `main`, `.github/workflows/publish.yml` builds, tests and packs, pushes both packages to
nuget.org, and creates the GitHub release `v<Version>` with the packages attached. The release notes are generated
from the pull requests merged since the previous release, so give pull requests meaningful titles (Conventional
Commits, for example `feat: add ...`). Pushes that keep the same version do nothing. A failed run can be started
again from the Actions tab; packages already on nuget.org are skipped.

The workflow signs in to nuget.org with [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing),
so no API key is stored in GitHub. One-time setup:

1. On nuget.org, add a Trusted Publishing policy for the repository `avolutions/splitwise-dotnet` and the workflow
   file `publish.yml`.
2. In the GitHub repository settings under Secrets and variables → Actions → Secrets, add the repository secret
   `NUGET_USER` with the nuget.org user name that owns the policy.
