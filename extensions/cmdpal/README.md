# Quick Open for GitLab: PowerToys Command Palette extension

<sub>This extension is not affiliated, endorsed, sponsored, or approved with or by GitLab Inc. GITLAB is a trademark of GitLab Inc. in the United States and other countries and regions.</sub>

A [Command Palette](https://learn.microsoft.com/windows/powertoys/command-palette/overview) extension: type a few letters, get your GitLab projects ranked like the quickopen-for-gitlab service ranks them, press Enter to open one.

## Install

From the Microsoft Store: search for **Quick Open for GitLab** (requires PowerToys with Command Palette).

## Use

Open Command Palette, type `Quick Open for GitLab`, press Enter, and search. Enter opens the project in your browser; **Copy project URL** is in the item's menu (Ctrl+K).

The main item's menu also has the settings, **Set GitLab token**, **Remove GitLab token** and **Refresh project list**.

## Two modes

Set in Command Palette settings, Extensions, Quick Open for GitLab, with the **Read GitLab directly** toggle. Each mode has its own section below it; the other section is ignored.

| Mode | Settings | Token |
| --- | --- | --- |
| **quickopen-for-gitlab service** (toggle off, default) | **Service URL**: `http://127.0.0.1:8765`, or `https://your-host/k/<access key>` for a server | held by the service |
| **Directly from GitLab** (toggle on) | **GitLab URL**, **Only projects I am a member of** | **Set GitLab token**: a `read_api` personal access token, stored in Windows Credential Manager, never in a file |

In direct mode the project list is fetched once (a few seconds per hundred projects), cached on disk and refreshed every hour; open counts are kept locally.

## Build and test

Requires the .NET 10 SDK (or later) and Windows 10 19041+. From this folder:

```powershell
dotnet test --project QuickOpenForGitLab.Core.Tests        # ranking (shared cases with the Python service), clients, caches
dotnet build QuickOpenForGitLab -p:Platform=x64             # Debug build
```

Install the Debug build in Command Palette (Windows Developer Mode on), then run **Reload** in Command Palette:

```powershell
Add-AppxPackage -Register QuickOpenForGitLab\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\AppxManifest.xml
```

The ranking in `QuickOpenForGitLab.Core/Ranking.cs` is a port of `app.py`; both must return exactly the results of `../../tests/ranking_cases.json`. Change them together.

## Store package

```powershell
foreach ($a in "x64", "ARM64") {
  dotnet build QuickOpenForGitLab -c Release -p:Platform=$a -p:GenerateAppxPackageOnBuild=true `
    -p:AppxPackageSigningEnabled=false -p:AppxPackageDir="AppPackages\$a\"
}
# then makeappx bundle (see .github/workflows/release.yml), upload the .msixbundle to Partner Center
```

Each GitHub release builds the bundle as a workflow artifact (**store-bundle**). Bump the version in `Package.appxmanifest` and `QuickOpenForGitLab.csproj` (`AppxPackageVersion`) together. Listing texts: [docs/store-listing.md](docs/store-listing.md). Icons: `python tools/make_icons.py` (Pillow).
