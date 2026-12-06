# Troubleshooting

The log is at `%LOCALAPPDATA%\DevLink\devlink.log`. IP addresses and credentials are blanked out, so you can attach it to an issue.

## Cannot connect

- **Check Device Portal is on.** On the console, open Dev Home and turn on Remote Access. Open `https://<console-ip>:11443` in a browser on the PC. If that doesn't load either, it's a network problem, not a DevLink one.
- **Check the network.** The PC and the console must be on the same network. Guest Wi-Fi and "AP isolation" usually block this.
- **Check the address.** Use the IP shown in Dev Home. DevLink adds `:11443` if you leave the port out.
- **"The console rejected the username or password":** reset the credentials in Dev Home under Remote Access settings.

## Certificate warnings

- On first connection, DevLink asks you to trust the console's certificate. This is expected, because Xbox consoles use self-signed certificates.
- **"The console presented a different certificate":** this happens if the console was reset, or Dev Mode was reinstalled, or a different device is now using that address. If you're sure it's your console, open **File → Connect to Console** and trust the new certificate.

## Console view is black or frozen

- Some apps and system screens (protected media, some games) return black screenshots. This is the console's behaviour.
- The view only streams while the **Console** tab is open and the window isn't minimised.
- If the status bar says "Lost the screen feed", DevLink retries automatically with back-off.

## Input does nothing

- Click the console view first, so it has keyboard focus.
- If the status bar shows **Input unavailable**, the remote input WebSocket couldn't connect. Reconnect. If it still fails, please file a [hardware report](https://github.com/raze-raptor/DevLink/issues/new?template=hardware_report.yml) with your console model and OS build.
- Controller forwarding works only with XInput controllers (Xbox controllers), only while DevLink is the active window, and only with **Console → Forward Gamepad** ticked.

## Windows SmartScreen

Releases aren't code-signed yet. Check the file's SHA-256 against `SHA256SUMS.txt` on the release page, then choose **More info → Run anyway**. Don't turn SmartScreen off.

## MCP server

- **"No console is configured":** connect once in the DevLink app first.
- The MCP server can only read the saved password when it runs as the same Windows user that saved it.
