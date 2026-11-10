using SystemMonitor;
using SemesterProjekt.ViewModels;
using PresentationLayer.ViewModel;
using BusinessLogic;

namespace PresentationLayer.Views;

public partial class MainPage : ContentPage
{
    private readonly SocketServer _serverSocket;
    private readonly MonitoringSession _session;
    private readonly MonitoringViewModel _viewModel;

    public MainPage()
    {
        InitializeComponent();

        // 1. Initialisering af DataAccess og BusinessLogic
        _serverSocket = new SocketServer();
        _session = new MonitoringSession(_serverSocket);

        // 2. Initialisering af ViewModel
        _viewModel = new MonitoringViewModel();

        // 3. Observer-mønster: ViewModel tilmelder sig MonitoringSession
        _session.Attach(_viewModel);

        // 4. MVVM: MainPage binder til ViewModel
        BindingContext = _viewModel;

        // 5. Start modtagelse over TCP på baggrundstråden
        _serverSocket.RunServer();
    }
}