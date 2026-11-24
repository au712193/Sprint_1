using BusinessLogic;
using PresentationLayer.ViewModel;

namespace PresentationLayer.Views
{
    public partial class MainPage : ContentPage
    {
        private readonly MonitoringSession _session;
        private readonly MainViewModel _viewModel;

        public MainPage()
        {
            InitializeComponent();

            // Opretter ViewModel, som indeholder de data,
            // der vises på MainPage.
            _viewModel = new MainViewModel();

            // Opretter overvågningssessionen.
            // MonitoringSession forbinder PeakDetector,
            // ReferenceMeasurement, PRVAnalysis og
            // AlarmController.
            _session = new MonitoringSession();

            // Giver MainViewModel adgang til sessionen,
            // så UI'et blandt andet kan nulstille alarmen.
            _viewModel.SetSession(_session);

            // Registrerer MainViewModel som observer.
            // MainViewModel modtager herefter MonitoringData,
            // når PRV, puls eller alarmtilstand opdateres.
            _session.Attach(_viewModel);

            // Forbinder MainViewModel med XAML-siden.
            BindingContext = _viewModel;
        }
    }
}
