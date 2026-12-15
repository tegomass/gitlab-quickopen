# Contributing

Thanks for helping improve quickopen-for-gitlab.

## Reporting a bug or asking for a feature

Open an [issue](../../issues/new). For a bug, include your GitLab version (or gitlab.com), the launcher or browser you use, the query you typed and what you expected. Never paste a token, and replace private project names with made-up ones.

## Making a change

1. Fork the repository and create a branch from `main`.
2. Run the tests: `python -m unittest test_app` (Python 3.13, no install needed).
   For the Command Palette extension: `dotnet test --project extensions/cmdpal/QuickOpenForGitLab.Core.Tests` (.NET 10 SDK). A ranking change must change `app.py` and `extensions/cmdpal/QuickOpenForGitLab.Core/Ranking.cs` together; both must pass `tests/ranking_cases.json`.
3. Keep the change focused on one thing, and add a test for it. Ranking changes need a test that shows the new order.
4. Open a pull request that explains what changed and why.

## Ground rules

- **Standard library only.** `app.py` has no dependencies, and should stay that way. The extension uses only the Command Palette SDK.
- **Read-only.** quickopen-for-gitlab never writes to GitLab, and must keep working with a `read_api` token.
- **Local only.** Queries and project names stay on the user's machine: no telemetry, no remote calls besides the GitLab API.
- **Licensing.** By contributing, you agree that your work is released under the [MIT License](LICENSE).
