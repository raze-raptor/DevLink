using System.Net.Http;
using System.Windows;
using DevLink.DevicePortal;

namespace DevLink.App;

public partial class ConnectDialog : Window
{
    public ConsoleProfile? Profile { get; private set; }
    string? _pendingThumb;

    public ConnectDialog(ConsoleProfile? existing)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => NativeTheme.UseDarkTitleBar(this);
        if (existing != null)
        {
            AddressBox.Text = existing.Address;
            UserBox.Text = existing.Username;
            try { PassBox.Password = existing.GetPassword(); } catch { /* profile from another account */ }
        }
    }

    async void Connect_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        if (string.IsNullOrWhiteSpace(AddressBox.Text)) { ShowError("Enter the console address."); return; }
        if (_pendingThumb != null && TrustBox.IsChecked != true) { ShowError("Tick the box to trust the certificate, or cancel."); return; }

        var p = new ConsoleProfile { Address = AddressBox.Text.Trim(), Username = UserBox.Text.Trim() };
        try { _ = p.BaseUri; }
        catch (UriFormatException) { ShowError("That address is not valid."); return; }
        p.SetPassword(PassBox.Password);
        p.TrustedThumbprint = TrustBox.IsChecked == true ? _pendingThumb : null;

        ConnectButton.IsEnabled = false;
        ConnectButton.Content = "Connecting...";
        try
        {
            using var c = p.CreateClient();
            try { await c.GetMachineNameAsync(); }
            catch (HttpRequestException) when (c.PresentedThumbprint != null && p.TrustedThumbprint == null)
            {
                _pendingThumb = c.PresentedThumbprint;
                ThumbBox.Text = "SHA-1 " + string.Join(" ", Enumerable.Range(0, _pendingThumb.Length / 4).Select(i => _pendingThumb.Substring(i * 4, 4)));
                CertPanel.Visibility = Visibility.Visible;
                return;
            }
            Profile = p;
            DialogResult = true;
        }
        catch (DevicePortalException ex) when (ex.Status == System.Net.HttpStatusCode.Unauthorized)
        {
            ShowError("The console rejected the username or password.");
        }
        catch (HttpRequestException ex) when (p.TrustedThumbprint != null && IsTlsFailure(ex))
        {
            ShowError("The console presented a different certificate than the one you trusted.");
        }
        catch (Exception ex)
        {
            Log.Write("connect failed: " + ex);
            ShowError("Could not reach the console. Check the address, that Device Portal is enabled in Dev Home, and that this PC is on the same network.\n\n" + Log.Redact(ex.Message));
        }
        finally
        {
            ConnectButton.IsEnabled = true;
            ConnectButton.Content = "Connect";
        }
    }

    static bool IsTlsFailure(HttpRequestException ex) => ex.InnerException is System.Security.Authentication.AuthenticationException;

    void ShowError(string msg)
    {
        ErrorText.Text = msg;
        ErrorText.Visibility = Visibility.Visible;
    }
}
