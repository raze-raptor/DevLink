// DevLink MCP server (stdio). Gives an AI agent the same control over the console that the desktop app has.
// Uses the connection saved by the DevLink app (%APPDATA%\DevLink\console.json, password DPAPI-encrypted).
// Override with DEVLINK_PROFILE=<path to console.json>.
using DevLink.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);
// stdout carries the MCP protocol; all logging goes to stderr.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton<ConsoleSession>();
builder.Services.AddMcpServer(o => o.ServerInfo = new() { Name = "devlink", Version = "0.1.0" })
    .WithStdioServerTransport()
    .WithToolsFromAssembly();
await builder.Build().RunAsync();
