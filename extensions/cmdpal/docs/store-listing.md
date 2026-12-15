# Microsoft Store listing: Quick Open for GitLab

Texts for Partner Center (Store listings, Properties, Submission options). GitLab's trademark guidelines (section 1.1.2) require the product name to be "... for GitLab" and the disclaimer below to stay in the description. Store identity:
`alainlim.QuickOpenforGitLab`, publisher `CN=37B13BCF-A5F0-4F66-A5C9-A4E00CE02F8A`.

## Product name

Quick Open for GitLab

## Short description (max 100 characters)

Jump to any GitLab project from PowerToys Command Palette: fuzzy, acronym-aware search.

## Description

Quick Open for GitLab is an extension for PowerToys Command Palette. Type a few letters and jump to any of your GitLab™ projects, on gitlab.com or your self-hosted GitLab.

It understands how you remember projects:
- acronyms: "pgs" finds Payment_Gateway_Service_Infrastructure
- word starts: "graph man" finds graphics-management
- letters in order: "tfmod" finds terraform-modules
- and it learns: the projects you open most come first among equally good matches.

Two ways to use it:
- Directly from GitLab: paste a personal access token with the read_api scope only. It is stored in Windows Credential Manager, never in a file, and it can never write to GitLab.
- With a quickopen-for-gitlab service (free, open source), on your PC or your own server, shared with Listary and your browser.

Press Enter to open the project in your browser, or copy its URL.

Requires Microsoft PowerToys with Command Palette enabled. Open source (MIT): https://github.com/tegomass/quickopen-for-gitlab

This extension is not affiliated, endorsed, sponsored, or approved with or by GitLab Inc. GITLAB is a trademark of GitLab Inc. in the United States and other countries and regions.

## Features (one per line)

Fuzzy, acronym-aware search of your GitLab projects
gitlab.com and self-hosted GitLab
Learns which projects you open most
Read-only token, stored in Windows Credential Manager
Works with or without a quickopen-for-gitlab service
Open in browser or copy the project URL

## Keywords

GitLab, Command Palette, PowerToys, launcher, quick open, fuzzy search, projects, developer tools

## Category

Developer tools

## Privacy policy URL

https://github.com/tegomass/quickopen-for-gitlab/blob/main/PRIVACY.md

## Website / support

https://github.com/tegomass/quickopen-for-gitlab

## Store logo

`docs/store-logo.png` (300 x 300).

## Screenshots

At least one, 1366 x 768 or larger: Command Palette open on Quick Open for GitLab with a query and its results (use made-up or public projects only).

## Notes for certification

This extension requires Microsoft PowerToys (Microsoft Store or https://github.com/microsoft/PowerToys) with Command Palette enabled. It has no window of its own.

To test without any account setup, use gitlab.com and its public projects:
1. Install PowerToys, enable Command Palette, install this extension.
2. Open Command Palette, type "Quick Open for GitLab", press Enter.
3. Open its menu (Ctrl+K), choose "Set GitLab token", paste a gitlab.com personal access token with the read_api scope.
4. In Command Palette settings, Extensions, Quick Open for GitLab, turn on "Read GitLab directly" and save.
5. Type part of a project name: matching projects are listed; Enter opens one in the browser.
