using SystemMonitor;

namespace UI.Views; // Sørg for at der står UI.Views her!

public partial class MainPage : ContentPage
{
    private SystemMonitor.SocketServer _server;

    public MainPage()
    {
        InitializeComponent();

        SystemMonitor.SocketServer.OnDataReceived += (data) =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                DataLabel.Text = data;
            });
        };

        SystemMonitor.SocketServer.OnStatusChanged += (status) =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                StatusLabel.Text = status;
            });
        };
    }

    private void OnStartServerClicked(object sender, EventArgs e)
    {
        StartServerBtn.IsEnabled = false;
        StartServerBtn.Text = "Server kører på port 2000";

        _server = new SystemMonitor.SocketServer();
        _server.RunServer();
    }
}