using BusinessLogic;
using PresentationLayer.ViewModel;

namespace PresentationLayer.Views;

public partial class MainPage : ContentPage
{
    private readonly MonitoringSession _session;
    private readonly MainViewModel _viewModel;

    public MainPage()
    {
        InitializeComponent();

        _viewModel = new MainViewModel();
        _session = new MonitoringSession();

        _viewModel.SetSession(_session);
        _session.Attach(_viewModel);

        BindingContext = _viewModel;
    }
}

