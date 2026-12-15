# Privacy policy

quickopen-for-gitlab (the service, and the "Quick Open for GitLab" extension for PowerToys Command Palette) collects no personal data. There is no telemetry, no analytics and no account.

## What it reads, and where it goes

- **Your GitLab project list** (path, name, URL, last activity date), read from the GitLab instance you configure, with the token you provide. It is kept on your own device or your own server, to answer searches.
- **How many times you open each project**, to rank the projects you use most first. Kept in a local file next to the project list.
- **Your GitLab token** (direct mode of the extension) is stored in Windows Credential Manager, encrypted for your Windows account. The service keeps it in its own `.env` file, on the machine you run it on.

## Network requests

The service and the extension only talk to:

- the GitLab instance you configure (gitlab.com or your own), to read the project list;
- in the extension's service mode, the quickopen-for-gitlab service whose URL you configure.

Nothing is sent to the authors or to any third party. Search queries are not logged.

## Removing your data

- Extension: run "Remove GitLab token", then uninstall the extension; Windows deletes its files.
- Service: stop it and delete its Docker volume (`docker compose down -v`).

## Contact

Questions: open an issue at https://github.com/tegomass/quickopen-for-gitlab/issues.
