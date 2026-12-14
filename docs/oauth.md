# OAuth

A personal API key only gives access to your own account. To act for other Splitwise users, use the OAuth 2
authorization code flow with your app's client ID, client secret and redirect URI:

```csharp
using var oauth = new SplitwiseOAuth(clientId, clientSecret);

// 1. Send the user to Splitwise. Keep the state (for example in the session) to check it later.
string state = SplitwiseOAuth.CreateState();
Uri loginUrl = oauth.GetAuthorizationUrl(new Uri("https://app.example.com/callback"), state);

// 2. Splitwise redirects to https://app.example.com/callback?code=...&state=...
//    Reject the request unless state matches the value you kept.

// 3. Exchange the code for an access token and use it.
SplitwiseAccessToken token = await oauth.ExchangeCodeAsync(code, new Uri("https://app.example.com/callback"));
using var client = new SplitwiseClient(new SplitwiseClientOptions { TokenProvider = new StaticTokenProvider(token.AccessToken) });
```

- The client ID and secret are sent to the token endpoint with HTTP Basic authentication; the secret never appears
  in URLs, exception messages or `ToString()` output. `SplitwiseAccessToken.ToString()` hides the tokens too.
- A rejected exchange throws `SplitwiseOAuthException` with the OAuth `Error` code (for example `invalid_grant`) and
  `ErrorDescription`.
- Store tokens as carefully as passwords. To load them per user or from a store, implement
  `ISplitwiseTokenProvider`; the client asks it for the token on every request.
- `SplitwiseOAuth(clientId, clientSecret, httpClient)` uses an `HttpClient` you own.
- With dependency injection, register your `ISplitwiseTokenProvider` as a singleton and leave `ApiKey` unset (see
  [dependency-injection.md](dependency-injection.md)).
