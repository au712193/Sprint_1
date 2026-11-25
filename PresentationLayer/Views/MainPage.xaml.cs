using BusinessLogic;
using PresentationLayer.ViewModel;

namespace PresentationLayer.Views
{
    public partial class MainPage : ContentPage
    {
        
        private readonly MonitoringSession _room2Session;
        private readonly MonitoringSession _room3Session;
        private readonly MainViewModel _viewModel;

        public MainPage()
        {
            InitializeComponent();

            _viewModel = new MainViewModel(); // Opretter en instans af MainViewModel

            _room2Session = new MonitoringSession(roomNumber: 2, port: 2000); // Opretter en instans af MonitoringSession for rum 2
            _room3Session = new MonitoringSession(roomNumber: 3, port: 2001); // Opretter en instans af MonitoringSession for rum 3

            _viewModel.SetSession(2, _room2Session); // Sætter rum 2-sessionen i viewmodel
            _viewModel.SetSession(3, _room3Session); // Sætter rum 3-sessionen i viewmodel

            _room2Session.Attach(_viewModel); // Tilknytter viewmodelen til rum 2-sessionen
            _room3Session.Attach(_viewModel); // Tilknytter viewmodelen til rum 3-sessionen

            BindingContext = _viewModel; // Sætter BindingContext til viewmodelen, så UI kan binde til dens egenskaber
        }
    }
}
