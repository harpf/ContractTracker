# Privacy policy

This policy describes what ContractTracker does with your data. It applies to the
desktop app as published in the releases of this repository.

## In short

- Your contracts, attachments and settings stay on your computer or in the folder you
  choose.
- ContractTracker has no user account, no telemetry, no analytics and no cloud service of
  its own.
- The only connection to the internet is the **update check** described below.

## Data you enter

Contracts, categories, costs, warranty and payment details, notes, attachments and the
change history are stored only in your workspace folder:

| What | Where |
|---|---|
| Contracts, categories, change history | `contracttracker.db` in your workspace folder, encrypted with SQLCipher |
| Attachments | `Anhaenge` subfolder of your workspace folder, encrypted with AES-256-GCM |
| Backups | `Sicherungen` subfolder of your workspace folder, encrypted like the database; optionally also at a second location you choose, together with a copy of the encrypted attachments |
| Conflict copies | `Konflikte` subfolder of your workspace folder, encrypted like the database |
| Working copy while the workspace is open | `%LocalAppData%\ContractTracker\Arbeitskopien`, encrypted, removed when you lock or close the app |
| Temporary copies of opened attachments | `%TEMP%\ContractTracker`, removed when you lock or close the app |

Without your password this data cannot be read, not even by the developers. ContractTracker
never sends it anywhere.

While the workspace is open, a small usage notice (`contracttracker.lock`) lies in the
workspace folder. It contains the computer name, the process number and the time the
workspace was opened and last confirmed – no contract data. Anyone who can see the
workspace folder can therefore see which computer is using it.

For payment cards, the app stores only the card brand, the cardholder name, the last four
digits and the expiry date. It does not accept or store full card numbers or security codes (CVV).

If you put the workspace folder into a cloud service such as OneDrive or Dropbox, or onto a
network drive, that service stores the encrypted files. Its own privacy policy applies.

## App settings

The app saves the language, the number format, the path of the last workspace, the
path of the second backup location and the last known data version of each workspace in
`%LocalAppData%\ContractTracker` on your computer. These settings are not encrypted, are
not sent anywhere and contain no contract data.

## Update check

**Every time the app starts** and whenever you click *Check for updates now*, ContractTracker
asks the public GitHub releases of this project
(`https://github.com/harpf/ContractTracker`) whether a newer version is available.

- GitHub receives the usual technical data of such a request. This includes your **IP
  address**, the time of the request and the files requested. No contract data, settings,
  file names or personal details are sent.
- An update is downloaded **only after you confirm** it.
- The check is anonymous. GitHub limits it to 60 requests per hour per IP address.
- GitHub processes this data under its own privacy statement:
  <https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement>
- If there is no internet connection, the check fails quietly and the app works as usual.

## Uninstalling

Uninstalling removes the program. Your workspace folder, its attachments and your app
settings are **not** deleted, so you keep your data. To remove them, delete the workspace
folder and `%LocalAppData%\ContractTracker` yourself.

## Changes and contact

Changes to this policy are listed in the [changelog](CHANGELOG.md). For questions, please
open an issue in this repository.
