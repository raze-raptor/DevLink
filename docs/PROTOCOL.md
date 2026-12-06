# Device Portal protocol notes

The Xbox Device Portal is the [Windows Device Portal](https://learn.microsoft.com/windows/uwp/debug-test-perf/device-portal-api-core) REST API, plus some Xbox-only extensions under `/ext/`. It's served over HTTPS on port **11443** with a self-signed certificate.

## Authentication

- HTTP Basic authentication with the username and password set in Dev Home.
- **CSRF:** the console sets a `CSRF-Token` cookie. Requests that change something (POST/PUT/DELETE) must send the same value in an `X-CSRF-Token` header. `DevicePortalClient.SendRawAsync` does this automatically.

## Endpoints used by DevLink

| Purpose | Method and path | Source | Status |
|---|---|---|---|
| OS info | `GET api/os/info` | Documented (WDP core) | Tested |
| Machine name | `GET api/os/machinename` | Documented | Tested |
| Installed packages | `GET api/app/packagemanager/packages` | Documented | Tested |
| Launch app | `POST api/taskmanager/app?appid=<b64 PRAID>&package=<b64 full name>` | Documented | Tested |
| Stop app | `DELETE api/taskmanager/app?package=<b64 full name>` | Documented | Experimental |
| Install package | `POST api/app/packagemanager/package?package=<file name>` (multipart) | Documented | Experimental |
| Install progress | `GET api/app/packagemanager/state` (204 while running) | Documented | Experimental |
| Uninstall | `DELETE api/app/packagemanager/package?package=<full name>` | Documented | Experimental |
| Restart | `POST api/control/restart` | Documented | Experimental |
| Shut down | `POST api/control/shutdown` | Documented | Experimental |
| Screenshot | `GET ext/screenshot?download=false` (PNG, 1920×1080 on Series S) | Xbox extension | Tested |
| Controller input | WebSocket `wss://host:11443/ext/remoteinput` | Reverse engineered | Tested |

"Tested" means verified on an Xbox Series S running OS build 26100.

## Remote input WebSocket (undocumented)

- Connect to `wss://<console>:11443/ext/remoteinput` with the same Basic `Authorization` header.
- Each event is a **3-byte binary frame**: `[0x01, <key>, <1 = down | 0 = up>]`.
- `<key>` is a Windows `VK_GAMEPAD_*` virtual-key code:

| Button | Code | Button | Code |
|---|---|---|---|
| A | 0xC3 | D-pad up | 0xCB |
| B | 0xC4 | D-pad down | 0xCC |
| X | 0xC5 | D-pad left | 0xCD |
| Y | 0xC6 | D-pad right | 0xCE |
| RB | 0xC7 | Menu | 0xCF |
| LB | 0xC8 | View | 0xD0 |
| LT | 0xC9 | Left stick press | 0xD1 |
| RT | 0xCA | Right stick press | 0xD2 |

Not yet known: whether the protocol supports analog sticks or triggers, the Guide/Nexus button, or keyboard text input. Contributions that work these out are very welcome. Please include packet captures or a reproducible test.

## Observed behaviour

- The screenshot endpoint normally answers in 5–20 ms, but about once a second a request stalls for around 250 ms. Parallel requests are served, so DevLink keeps several in flight.
- A press typically shows up on screen about 350 ms later. That figure includes the console's focus animation and one screenshot round trip.

## Adding an endpoint

See [EXTENDING.md](EXTENDING.md). Before you rely on an endpoint you haven't wrapped yet, try it with the MCP `device_portal_request` tool or `DevicePortalClient.SendRawAsync`.
