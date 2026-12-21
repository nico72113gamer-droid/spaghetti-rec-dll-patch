# Spaghetti Rec BepInEx Redirect

A BepInEx 5 plugin project for the Rec Room PC 2023 client (target build: `20230414`). It provides configurable URL-host redirection to the Spaghetti Rec 2023 server.

**Configured target:** `https://spaghrec2023.nico72113gamer.workers.dev`

## Build

1. Open the **Actions** tab in this repository.
2. Select **Build BepInEx redirect DLL**.
3. Run **Run workflow** (or push a commit to `main`).
4. Open the completed workflow run and download the `SpaghettiRecRedirect` artifact.
5. Extract `SpaghettiRecRedirect.dll`.

## Install

1. Make sure the 2023 PC client is using a compatible BepInEx 5 Unity/Mono installation.
2. Copy `SpaghettiRecRedirect.dll` into the game's `BepInEx/plugins/` folder.
3. Launch the game once to generate `BepInEx/config/nico72gamer.spaghettirec.redirect.cfg`.
4. Edit the `SourceHosts` setting to include the actual original Rec Room backend hostnames used by your client, separated by semicolons.
5. Keep `TargetOrigin` set to the Spaghetti Rec server origin, unless your server uses a different public origin.

The plugin preserves URL paths and query strings while replacing only the hostname, scheme, and port. It currently intercepts UnityWebRequest URL assignment and .NET WebRequest.Create(string).

## Important compatibility note

This is the initial redirect layer, not proof that every 2023 client connection has been redirected. Rec Room may use additional networking stacks (for example Photon, native sockets, or another HTTP library) that these hooks do not intercept. The exact backend hostnames and transport paths must be confirmed from the 2023 client before the redirect can be considered complete. The Spaghetti Rec server must also implement the endpoints and protocols expected by that client; changing the destination URL alone cannot provide missing game services.

Use only with a server you operate or are authorized to use. This plugin does not bypass account authentication, entitlement checks, anti-cheat, or server-side access controls.
