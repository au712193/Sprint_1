using PresentationLayer.ViewModel;
using BusinessLogic;

namespace PresentationLayer.Views;

public partial class MainPage : ContentPage
{
    private readonly MonitoringSession _session;
    private readonly MainViewModel _viewModel;

    public MainPage()
    {
        InitializeComponent();

        // 1. Initialiser kun BusinessLogic og ViewModel
        _session = new MonitoringSession(); // MonitoringSession starter selv DataAccess op
        _viewModel = new MainViewModel();

        // 2. Observer Pattern: ViewModel tilmelder sig MonitoringSession
        _session.Attach(_viewModel);

        // 3. MVVM: MainPage binder til ViewModel
        BindingContext = _viewModel;
    }
}