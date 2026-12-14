# Changelog

All notable changes to this project are documented here. The project follows
[Semantic Versioning](https://semver.org/).

## 0.1.0

First release.

- `Avolutions.Splitwise`: client for all 27 endpoints of the Splitwise API v3.0 (users, groups, friends, expenses,
  comments, notifications, currencies and categories), with paging over expenses, retries of reading requests,
  typed exceptions, OAuth 2 authorization code helper, tracing and metrics. No runtime dependencies; trimming and
  Native AOT compatible.
- `Avolutions.Splitwise.Extensions.DependencyInjection`: `AddSplitwiseClient` for `IServiceCollection`, with
  `IHttpClientFactory`, configuration binding and validation at startup.
