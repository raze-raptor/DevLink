# DevLink MCP server

`DevLink.Mcp.exe` is a [Model Context Protocol](https://modelcontextprotocol.io) server that communicates over stdio. It gives an AI agent everything a person can do in the DevLink app.

## Setup

1. Connect to your console once in the DevLink app. The MCP server reuses that saved connection, including the encrypted password and the trusted certificate.
2. Register the server with your agent. In the app, **Help → Connect an AI Agent (MCP)** shows the exact path and copies a config.

**Claude Code**

```
claude mcp add devlink -- "%LOCALAPPDATA%\Programs\DevLink\DevLink.Mcp.exe"
```

**Claude Desktop, Cursor, VS Code and other clients** (JSON config):

```json
{
  "mcpServers": {
    "devlink": { "command": "C:\\Users\\<you>\\AppData\\Local\\Programs\\DevLink\\DevLink.Mcp.exe" }
  }
}
```

Use the path where you installed or unzipped DevLink. To point at a different saved connection, set the environment variable `DEVLINK_PROFILE` to the path of a `console.json`.

## Tools

| Tool | What it does | Changes state |
|---|---|---|
| `console_info` | Console name, platform, OS build | No |
| `list_apps` | Installed apps (optional filter) | No |
| `screenshot` | Console screen as PNG (`max_width`, default 1280) | No |
| `press_buttons` | Press a sequence of buttons, e.g. `["DPadDown","A"]` | Yes |
| `set_button` | Hold or release a single button | Yes |
| `launch_app` / `stop_app` | Start or stop an app by name or package | Yes |
| `install_package` | Install an `.appx`/`.msix` from a path on the PC | Yes |
| `uninstall_app` | Remove an app and its data | Destructive |
| `restart_console` / `shutdown_console` | Power control | Destructive |
| `device_portal_request` | Any Device Portal REST call (`method`, `path`, `body`) | Possibly destructive |

Buttons: `A B X Y DPadUp DPadDown DPadLeft DPadRight Menu View LeftShoulder RightShoulder LeftTrigger RightTrigger LeftThumbButton RightThumbButton`.

A typical agent loop is: `screenshot` → decide → `press_buttons` → `screenshot` to check the result.

## Safety

The server has full control of the console. Agents can uninstall apps, shut the console down (it can't be turned back on remotely) and call any Device Portal endpoint. Tools that change state are marked as destructive in MCP, so clients that support it will ask before running them. Keep that confirmation turned on unless you're happy for the agent to act on its own.

The server only talks to the console you configured. It makes no other network connections and has no listening port; it communicates with the agent over stdin/stdout only.
