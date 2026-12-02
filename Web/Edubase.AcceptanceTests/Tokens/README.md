# Tokens browser acceptance tests

`Tokens.feature` runs entirely through a Chromium browser using Playwright. The
steps do not call the search APIs or read user preferences from storage directly.
They select open establishments, primary education and City of London, save the
set, sign out and back in, then clear and reapply it. Assertions compare the
restored selections, sort order, total count and ordered URNs across every results
page. The chosen filters must return at least one establishment.

## Running

Build `Edubase.AcceptanceTests`, then install its matching browser once:

```powershell
powershell -ExecutionPolicy Bypass -File .\Web\Edubase.AcceptanceTests\bin\Debug\net10.0\playwright.ps1 install chromium
```

If installation reports an untrusted corporate certificate chain, set
`$env:NODE_USE_SYSTEM_CA = '1'` before the command to use Windows' trusted
certificates. Do not disable TLS certificate verification.

Run the Tokens scenario from Visual Studio Test Explorer. It uses the existing
`Configuration\acceptance.tests.config.alwaysignore` settings and HTTP credentials.
Only dev, test and sandbox environments are supported. The target website and its
backend services must be running and configured for the selected sign-in simulator.

The default identity is the existing hard-coded TESTER ONLY back-office account
for that environment. To use another dedicated test account, set both
`GIAS_TOKENS_NAME_ID` and `GIAS_TOKENS_USER_ID` in the test runner's environment.
No account is created or read from the database by these steps. Do not run this
scenario concurrently against the same account: it temporarily changes that
account's saved filter. Teardown restores the exact original preference using
Playwright's authenticated request context, then verifies it on a fresh browser
page. This housekeeping-only API call is necessary for legacy empty filter sets
that cannot be saved through the UI. All scenario actions and assertions remain
browser-driven; no direct request is used to make a scenario step pass.

Set `GIAS_TOKENS_HEADED=true` in the test runner's environment to watch the browser.
Restart Visual Studio after changing its inherited environment variables.

## Authentication and diagnostics

Remote sign-in uses the Azure simulator's actual form. Local sign-in intercepts
only the local identity-provider URL and uses the existing development SAML signer
to display a submit form. The browser submits the signed response to GIAS; the
real SAML validation, role lookup and application session handling still execute.
This does not test a production identity provider.

Each scenario owns its browser and cookie context, which are closed even on
failure. Failed scenarios write a screenshot and Playwright trace beneath
`bin\Debug\net10.0\Tokens\artifacts` and report the directory in test output.
Traces can contain authentication and application data: keep them private.
Open a trace with the project's `playwright.ps1 show-trace <trace.zip>` command.
