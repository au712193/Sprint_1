using SystemMonitor;
using SemesterProjekt.ViewModels;

namespace UI.Views;

public partial class MainPage : ContentPage
{
    // Denne parameterløse constructor kræves af MAUI Shell ved opstart
    public MainPage()
    {
        InitializeComponent();

        // Opret serveren og forbind den til ViewModel
        var server = new SocketServer();
        BindingContext = new MainViewModel(server);
    }

    // Bevar denne til fremtidig brug / DI
    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}