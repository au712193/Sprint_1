namespace UI.Views;

public partial class MainPage : ContentPage
{
    private SystemMonitor.SocketServer _server;

    public MainPage()
    {
        InitializeComponent();

        // 1. Modtag rå måledata fra C++ og vis dem i DataLabel
        SystemMonitor.SocketServer.OnDataReceived += (data) =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                DataLabel.Text = data;
            });
        };

        // 2. Modtag statusopdateringer og vis dem i StatusLabel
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
