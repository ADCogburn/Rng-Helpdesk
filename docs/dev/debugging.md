# Debugging and manual API calls

Read this when debugging the API in VS Code or calling it by hand with Bruno. Local Postgres must
already be set up: see [`local-setup.md`](local-setup.md).

## VS Code

`.vscode/launch.json` + `.vscode/tasks.json` provide an "RngHelpdesk.Api" debug configuration (F5)
that builds and launches the `http` profile from `RngHelpdesk.Api/Properties/launchsettings.json`.

- The file is **lowercase** `launchsettings.json` on disk, not the usual `launchSettings.json`;
  `launch.json` points at it explicitly via `launchSettingsFilePath`.
- The profile binds fixed ports, `http://localhost:5080` and `https://localhost:5081`. The web dev
  proxy and Bruno both target `5081`.
- `UseHttpsRedirection()` is unconditional, so use the https port. First time only:
  `dotnet dev-certs https --trust`.
- Swagger UI is at `/swagger` in Development.

## Bruno

The collection lives at `bruno/RngHelpdesk-Api/`, one request per endpoint, in folders matching the
controllers.

1. Open the collection and select the `Local` environment (`baseUrl` = `https://localhost:5081`).
2. Run `Auth/Login` first. It logs in as the Development-seeded `admin`/`password` account, and a
   post-response script stores the JWT in the `token` variable that every other request sends.

`Admin/Promote User` and `Admin/Demote User` default their target id away from the seeded admin on
purpose. Demoting the seeded admin locks it out of every `AdminPlus` endpoint, and the only way back
is editing Postgres directly.
