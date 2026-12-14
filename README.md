# Splitwise .NET client

An **unofficial** .NET client library for the [Splitwise API v3.0](https://dev.splitwise.com/).

This project is not affiliated with, endorsed by, or supported by Splitwise, Inc. Using the Splitwise API
means accepting the [Splitwise API Terms of Use](https://dev.splitwise.com/#section/Terms-of-Use).

> **Status: work in progress.** The client API is not implemented yet. This README describes what works today
> and is updated as features land.

## Packages

| Package | Contents |
|---|---|
| `Avolutions.Splitwise` | The client library. No runtime dependencies besides .NET. |
| `Avolutions.Splitwise.Extensions.DependencyInjection` | Integration with `Microsoft.Extensions.DependencyInjection` and `IHttpClientFactory`. |

Both target `net10.0` and are trimming and Native AOT compatible. Packages are attached to the
[GitHub releases](https://github.com/avolutions/splitwise-dotnet/releases); they are not published to a NuGet feed.

## Building and testing

Requirements: the .NET SDK version pinned in `global.json` (currently 10.0.405).

```sh
dotnet build -warnaserror
dotnet test
```

Warnings are errors, and analyzers run at the `latest-recommended` level.

Integration tests against the live API are skipped unless `SPLITWISE_API_KEY` is set.

## Repository layout

```
src/Splitwise/                                    the client library
src/Splitwise.Extensions.DependencyInjection/     dependency injection integration
tests/Splitwise.Tests/                            unit and contract tests
tests/Splitwise.IntegrationTests/                 tests against the live API (opt-in)
samples/ConsoleNoDi/                              console sample without DI (Native AOT)
samples/WorkerWithDi/                             generic host sample with DI
openapi/                                          the Splitwise OpenAPI spec the models are built from
eng/                                              maintenance scripts
```

## Updating the Splitwise API spec

The data models are built from the official OpenAPI spec in
[splitwise/api-docs](https://github.com/splitwise/api-docs). To import the latest version:

```sh
dotnet run eng/update-spec.cs                  # latest commit on main
dotnet run eng/update-spec.cs -- --ref <ref>   # a specific branch, tag or commit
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
5. Applies `openapi/patches.json` to fix known errors in the upstream spec (see below) and writes the result to
   `openapi/splitwise.bundled.json`.
6. Writes the imported commit and its date to `openapi/SPEC_VERSION`.

Running it twice for the same commit produces no changes. Set `GITHUB_TOKEN` if you hit the GitHub API rate limit.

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

The version of both packages is set by hand in `Directory.Build.props` (`<Version>`). When a new version reaches
`main`, the release workflow builds, tests and packs, then creates the GitHub release `v<Version>` with the packages
attached. Pushes that keep the same version do not create a release.

## License

MIT, see `LICENSE`. The Splitwise API spec under `openapi/` is excluded, see `NOTICE`.
