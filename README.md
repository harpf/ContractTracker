# ContractTracker

**Keep track of your contracts and never miss a cancellation deadline again.**

ContractTracker is a desktop app for Windows that stores your contracts in one
encrypted place, works out the last day on which you can still cancel, and shows you
at a glance what is coming up. It was built for LevITec by Zauner and is free software.

> **Version 1.0.** Please read [Before you start](#before-you-start) first.

---

## What it does

- **Contracts in one place:** partner, title, term, notice period, renewal rules,
  costs, notes and categories.
- **Cancellation deadlines worked out for you:** the app calculates the last day on
  which your notice must reach the other party and shows how it got there. If
  information is missing, it says what is missing instead of guessing a date.
- **Renewals:** for contracts that renew automatically, the app suggests the next term.
  Nothing changes until you confirm it.
- **Overview:** upcoming and overdue deadlines, a timeline of how long each contract
  still runs (grouped by category), and recurring costs per month and year.
- **Categories:** colour-coded labels such as "Software" or "Insurance". A contract can
  have several.
- **Attachments:** attach the contract PDF or other files. They are stored encrypted
  next to your data.
- **Current and past contracts:** filter to see only active, only historical, or all
  contracts.
- **Calendar export:** export deadlines as an `.ics` file for Outlook or Apple Calendar.
- **Change history:** every change to dates, notice periods or status is recorded.
- **Automatic backups:** after the first change of a day, the app makes an encrypted
  backup, checks that it can be read and keeps as many backups for as many days as you
  choose. You can add a second location such as a USB drive or a network share, and
  restore any backup into a new folder.
- **Safe on several computers:** the app notices when the workspace is already open on
  another computer and then opens it read-only. If the workspace was changed elsewhere
  in the meantime, nothing is overwritten – you decide which version to keep, and the
  other one is kept as a conflict copy.
- **English or German:** the app starts in German if Windows is set to German and in
  English otherwise. You can switch at any time under *Settings → Language · Sprache*;
  the change applies immediately, even while a contract is open.
- **Swiss or German number format:** `CHF 1'234.50` or `1.234,50 CHF`, chosen per
  computer.

---

## Install

**Requirements:** Windows 11 (64-bit). No administrator rights needed. Windows 10 has not
been tested yet.

1. Open the [latest release](https://github.com/harpf/ContractTracker/releases/latest)
   and download **`LevITec.ContractTracker-win-Setup.exe`**.
2. Run the file. ContractTracker installs for your Windows user and starts.
3. Windows may show **"Windows protected your PC"**, because the installer is not yet
   digitally signed. Click **More info** → **Run anyway**.

A portable version (`LevITec.ContractTracker-win-Portable.zip`) is also available in
each release if you prefer not to install the app.

How releases are built and signed is described in the
[code signing policy](CODE_SIGNING_POLICY.md).

### Updates

When the app starts, it checks whether a new version is available. If there is one,
you will see **"Update available"** in the sidebar and under *Settings*. Updates are
only installed after you confirm. Save any open changes first.

### Uninstall

Go to **Windows Settings → Apps → Installed apps → ContractTracker → Uninstall**.

Uninstalling removes only the program. **Your data stays where it is:** your workspace
folder, its attachments and your app settings are not deleted.

---

## Getting started

1. **Create a workspace.** On first start the app opens *Settings*. Choose an empty
   folder with *Choose folder …*, enter a password with at least 12 characters and
   click *Create new*.
2. **Add a contract.** Go to *Contracts* → *＋ New contract*. Enter at least the partner
   and the title. Add the term and notice period to get a calculated deadline.
3. **Look at the overview.** *Overview* shows overdue and upcoming deadlines, the
   timeline and your recurring costs. Double-click a contract to open it.
4. **Optional:** create categories under *Settings*, attach files to a contract, or
   export all deadlines to your calendar with *Export all deadlines as ICS*.

Next time, open the app, enter your password and click *Open*.

---

## Before you start

Please keep these points in mind:

- **Your password cannot be recovered.** There is no "forgot password". If you lose it,
  your data cannot be decrypted by anyone. Write it down and keep it somewhere safe.
- **Choose a second backup location.** Backups are stored in the workspace folder. If
  that folder is lost, the backups are lost with it. Under *Settings → Backups* you can
  add a second location, for example an external drive; it also receives a copy of the
  attachments. Try restoring a backup once, so you know it works.
- **Use one computer at a time.** If the workspace is open on another computer,
  ContractTracker only opens it read-only and shows a yellow notice. Lock or close the
  app on the other computer, then click *Switch to editing* – no need to enter the
  password again. With OneDrive or Dropbox, wait until the files
  have finished syncing.
- **Check calculated deadlines against the contract.** The calculation is careful and
  shows every step, but it is not legal advice. Public holidays are not taken into
  account, and the method is still being reviewed.

---

## Your data and privacy

- **Everything stays on your computer** or in the folder you choose. ContractTracker
  has no online account and no cloud service of its own.
- **Encrypted:** the database is encrypted with SQLCipher, and attachments are encrypted
  with AES-256. Without your password the files cannot be read.
- **The only connection to the internet** is the update check against the GitHub
  releases of this project when the app starts.
- **Where things are stored:**

  | What | Where |
  |---|---|
  | Contracts, categories, history | `contracttracker.db` in your workspace folder |
  | Attachments (encrypted) | `Anhaenge` subfolder of your workspace folder |
  | Backups (encrypted) | `Sicherungen` subfolder of your workspace folder, and your second location if you chose one |
  | Conflict copies (encrypted) | `Konflikte` subfolder, only if the workspace was changed on two computers |
  | Usage notice (computer name and time, no contract data) | `contracttracker.lock` in your workspace folder while it is open |
  | Working copy while the workspace is open (encrypted) | `%LocalAppData%\ContractTracker\Arbeitskopien`, removed when you lock or close the app |
  | App settings (language, number format, last workspace, second backup location) | `%LocalAppData%\ContractTracker` |
  | The program itself | `%LocalAppData%\LevITec.ContractTracker` |
  | Temporary copies of opened attachments | `%TEMP%\ContractTracker`, removed when you lock or close the app |

- Attachments can be up to 100 MB each.

The full details are in the [privacy policy](PRIVACY.md).

---

## What it does not do (yet)

- No subscriptions view and no reminders or notifications yet.
- No simultaneous editing on two computers – the app protects against it instead.
- No invoicing, accounting or full document archive — ContractTracker is meant to
  complement such systems, not replace them.
- No macOS version yet (planned).

All changes per version are listed in the [changelog](CHANGELOG.md).

---

## For developers

ContractTracker is built with .NET 10, C#, Avalonia UI and SQLite (SQLCipher).
You need the .NET 10 SDK (see `global.json`).

```bash
dotnet build ContractTracker.slnx
dotnet test ContractTracker.slnx
dotnet run --project src/ContractTracker.Desktop/ContractTracker.Desktop.csproj
```

- Warnings are treated as errors; package versions are managed centrally in
  `Directory.Packages.props`.
- Every push is built and tested on Windows by GitHub Actions; a tag `vX.Y.Z` builds the
  installer and publishes a release (see `docs/04-release.md`).
- Test data must be clearly fictitious. Never commit real contract data or credentials.
- The project documentation (requirements, architecture decisions, release process) is
  in `docs/` and written in German.

---

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by
[SignPath Foundation](https://signpath.org) — **not active yet**; current releases are
unsigned. Team roles, build process and what is signed are described in the
[code signing policy](CODE_SIGNING_POLICY.md). See also the [privacy policy](PRIVACY.md).

---

## Licence

Copyright © 2026 LevITec by Zauner

ContractTracker is free software: you can redistribute it and/or modify it under the
terms of the GNU General Public License as published by the Free Software Foundation,
either version 3 of the License, or (at your option) any later version. It is
distributed in the hope that it will be useful, but **without any warranty**. See
[`LICENSE`](LICENSE) for the full text.

**The name and logos are excluded.** The names "ContractTracker" and "LevITec" and the
files in `src/ContractTracker.Desktop/Assets/Brand/` are not licensed under the GPL. In
accordance with section 7(e) of the GPL, no trademark rights are granted. Modified
versions must use their own name and logos.
