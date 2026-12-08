# Security Policy

Internals Viewer reads SQL Server storage structures directly, records SQL Server with Time Travel Debugging
and runs a helper that needs administrator rights. It is a tool for people who already have full control of the server
they point it at. This policy sets out what counts as a vulnerability, how to report one, and what the app
does with your data and credentials.

## Use at Your Own Risk

Internals Viewer is provided as is, without warranty of any kind, under the GNU General Public License v3 in
[LICENSE](LICENSE). You run it at your own risk.

Do not run it against a production server. It never modifies a database, but it reads pages directly, which
adds I/O load, and some features go further:

- Clear Buffer Pool, on by default for a traced query, runs `CHECKPOINT` and then `DBCC DROPCLEANBUFFERS`,
  so every database on the instance loses its cached pages.
- Full Trace restarts the SQL Server service at the end of each run recorded with Time Travel Debugging, to
  detach the recorder, which drops every connection, and the instance runs many times slower while recording.
  Before recording it also takes the query's database offline and back online, which drops every connection
  to that database.

Harm caused by running the tool against a server you depend on is not a vulnerability and will not get an
advisory. If you think the app could have warned you better, open an ordinary issue.

## Supported Versions

Fixes are released for the latest version only. The Microsoft Store version updates automatically. If you
installed from a GitHub release, update to the latest release before reporting.

| Version                | Supported |
| ---------------------- | --------- |
| 4.6.x (latest release) | Yes       |
| Earlier                | No        |

## Reporting a Vulnerability

Please do not open a public issue for a security problem.

Report it privately through GitHub:
<https://github.com/danny-sg/internals-viewer/security/advisories/new>

Include:

- The version, and whether it was installed from the Microsoft Store or a GitHub release.
- What you did and what happened.
- Optionally, a file that triggers the problem if there is one (`.mdf`, `.bak`, `.xel`, `.ivtrace`, an execution plan, a
  `.pdb` or a Time Travel Debugging trace), as long as it contains nothing confidential.

Internals Viewer is maintained by one person. You should get an acknowledgement within 7 days. A confirmed
problem is fixed in the next release and published as a GitHub security advisory, with credit to the
reporter unless you ask not to be named. If you have heard nothing after 14 days, open a public issue that
says only that you have sent a report, with no details.

## Scope

In scope:

- Opening a crafted file causes memory corruption, code execution, or reads outside that file. The backup
  file reader (MTF, MS_XPRESS and zstd decompression), the transaction log reader, the Extended Events
  parser, the execution plan parser, the exported run (`.ivtrace`) reader and the native DIA and Time Travel
  Debugging bridges are the main surface.
- Gaining more privilege than you already have through the elevated trace harness.
- A password or connection string written anywhere it should not be, or sent anywhere other than the SQL
  Server you connected to.
- A network connection other than the ones listed under Data.
- The MCP server connecting to a server or database, running a query, or answering a request without the
  access token. See MCP Server below.
- A problem with how releases are built or signed.

Out of scope:

- Anything that needs `sysadmin` on the instance or local administrator on the machine to begin with, where
  the outcome is something that access already allows. The app needs `sysadmin` to read pages and local
  administrator to record a trace. That access is the point of the tool.
- Harm from running the tool against a production server. See Use at Your Own Risk above.
- Vulnerabilities in SQL Server, Time Travel Debugging, the Windows App SDK or a NuGet package.
  Report those to their maintainers.

## Data

Internals Viewer does not collect any data. It sends no telemetry, crash reports, analytics or usage
statistics, and has no user account or update check of its own. The Microsoft Store keeps the Store
version up to date. Other installs update from the releases in this repository. The app keeps a technical
log for diagnosing problems, readable inside the app. It is held in memory and is not written to disk
unless you export it to a file yourself.

The app makes two kinds of network connection:

- To the SQL Server instance you ask it to connect to.
- To the Microsoft public symbol server at `msdl.microsoft.com`, to download `.pdb` symbol files for call
  stacks, and only when you ask it to. The request contains the symbol file name and identity, nothing else.

When the MCP server is turned on, the app also accepts connections from MCP clients on the same machine. See
MCP Server below.

Everything else stays on your machine:

- Settings are in the package's local settings when installed from the Store or an `.msix`, otherwise in
  `%LOCALAPPDATA%\InternalsViewer\ApplicationData\LocalSettings.json`.
- Symbols are in `C:\Symbols` by default. The folder is set in Settings.
- Extended Events traces are in `%ProgramData%\InternalsViewer\Traces` by default. The folder is set in
  Settings.
- Time Travel Debugging recordings are in `%ProgramData%\InternalsViewer\TimeTravel`.
- Exported runs are wherever you save them. They hold the query, its plan and events, the rows in any log
  records, and for a Full Trace the values each call was passed and returned, so treat them as containing
  your data.

The documentation site at internalsviewer.com is a static site on GitHub Pages with no analytics scripts.

## Credentials

- Windows Authentication is the default and stores no secret.
- With SQL Server Authentication or Active Directory Password, the password is kept with the Recent
  Connections entry so you can reconnect without typing it again. It is encrypted with the Windows Data
  Protection API (DPAPI) for the current user, so only the same Windows account on the same machine can
  decrypt it. If it cannot be decrypted you are prompted for it. The stored connection string never contains
  the password.
- The app connects to SQL Server with `TrustServerCertificate=true`. The connection is encrypted but the
  server certificate is not validated, so the app will not detect a server impersonating yours. Connect
  over a network you trust.

## MCP Server

The MCP server lets an AI assistant on the same machine read what you have open in Internals Viewer and
move the app to the things it is explaining. It is off until you turn on Enable Server in Settings.

- It cannot connect to a server or a database, run a query or start a trace. It only sees what you have
  already opened yourself: the databases you connected to and the queries you ran or imported. Within a
  database you already connected to, it can read other pages, indexes and allocations and open them in a
  tab, as you could.
- It changes only what the app shows: the selection, scrolling, zoom, the open tabs, the Query tab's menu
  toggles, and the marks and arrows it draws on the Trace Timeline. Record Full Trace can only be turned on once you have accepted its warning and licence yourself,
  and it applies to the next query you run. It cannot change anything on the Settings page.
- It listens on the loopback address only, so other machines cannot reach it, and every request has to
  carry an access token. The app generates the token, stores it encrypted with DPAPI for the current user
  and never displays it. It is written only into the configuration of the clients you register.
- Registering a client is a button in Settings. The server has no tool for it.
- What the server returns goes to the client, and from there to whatever AI service the client uses. Query
  text, page contents and Full Trace values the assistant reads leave your machine that way, so do not use
  it on data that must not be sent to that service.

## Elevated Components

Recording with Time Travel Debugging needs administrator rights and shows a UAC prompt.
`InternalsViewer.TraceHarness.exe` is started elevated to record SQL Server with Microsoft's TTD. It checks
that the TTD binaries are signed by Microsoft before running them, restarts the SQL Server service at the end of
the run to detach the recorder (or before attaching, when an earlier recording is still loaded in it), and writes the
recording under `%ProgramData%\InternalsViewer\TimeTravel`.

Nothing else in the app runs elevated.

## Releases and Signing

- The Microsoft Store version is signed by Microsoft after certification. Prefer it.
- GitHub releases are built by GitHub Actions from the tagged commit and signed with a self-signed
  certificate. The certificate and its password are GitHub Actions encrypted secrets that exist on the build
  runner only during the build. `Install.ps1` adds that certificate to your trusted store, so only run it for
  a package downloaded from the releases in this repository.
- The native components (DIA bridge, Time Travel Debugging bridge and trace harness) are built from the C++
  projects under `src/Query` and shipped from `src/runtimes/win-x64/native`.
- NuGet dependencies are monitored by Dependabot.
