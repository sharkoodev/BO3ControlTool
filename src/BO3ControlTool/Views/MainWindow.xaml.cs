using System.Net;
using System.Windows;
using System.Windows.Media;
using BO3ControlTool.Services;

namespace BO3ControlTool;

public partial class MainWindow : Window
{
    private readonly PS4ConnectionService _connectionService = new();

    public MainWindow()
    {
        InitializeComponent();
    }

    private void DashboardNavButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        DashboardContent.Visibility = Visibility.Visible;
        ModdingViewHost.Visibility = Visibility.Collapsed;

        DashboardNavButton.Background =
            new SolidColorBrush(Color.FromRgb(37, 42, 53));

        ModManagerNavButton.Background = Brushes.Transparent;
    }

    private void ModManagerNavButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        DashboardContent.Visibility = Visibility.Collapsed;
        ModdingViewHost.Visibility = Visibility.Visible;

        DashboardNavButton.Background = Brushes.Transparent;

        ModManagerNavButton.Background =
            new SolidColorBrush(Color.FromRgb(37, 42, 53));
    }

    private async void TestConnectionButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        string ipAddress = IpAddressTextBox.Text.Trim();

        if (!IPAddress.TryParse(ipAddress, out _))
        {
            MessageBox.Show(
                "Please enter a valid PS4 IP address.",
                "Invalid IP address",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
            return;
        }

        if (!int.TryParse(PortTextBox.Text, out int port) ||
            port < 1 || port > 65535)
        {
            MessageBox.Show(
                "Please enter a valid TCP port (1-65535).",
                "Invalid port",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
            return;
        }

        TestConnectionButton.IsEnabled = false;
        TestConnectionButton.Content = "TESTING...";

        PingStatusText.Text = "Testing network response...";
        PingStatusText.Foreground = Brushes.White;

        PortStatusText.Text = "Testing TCP port...";
        PortStatusText.Foreground = Brushes.White;

        try
        {
            bool pingSuccess =
                await _connectionService.IsConsoleReachableAsync(ipAddress);

            bool portSuccess =
                await _connectionService.IsPortOpenAsync(ipAddress, port);

            PingStatusText.Text = pingSuccess
                ? "ONLINE - Console responds to ping"
                : "NO RESPONSE - Ping failed";

            PingStatusText.Foreground = pingSuccess
                ? Brushes.LightGreen
                : Brushes.OrangeRed;

            PortStatusText.Text = portSuccess
                ? $"OPEN - TCP port {port} is accessible"
                : $"CLOSED / UNREACHABLE - TCP port {port}";

            PortStatusText.Foreground = portSuccess
                ? Brushes.LightGreen
                : Brushes.OrangeRed;
        }
        catch (Exception ex)
        {
            PingStatusText.Text = "Test failed";
            PortStatusText.Text = ex.Message;
        }
        finally
        {
            TestConnectionButton.IsEnabled = true;
            TestConnectionButton.Content = "TEST CONNECTION";
        }
    }
}
