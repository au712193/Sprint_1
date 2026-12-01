using BusinessLogic;
using PresentationLayer.ViewModel;

namespace PresentationLayer.Views
{
    public partial class MainPage : ContentPage
    {
        private readonly List<MonitoringSession> _sessions = new();
        private readonly MainViewModel _viewModel;

        public MainPage()
        {
            InitializeComponent();

            _viewModel = new MainViewModel();

            RegisterRoomSession(roomNumber: 2, port: 2000);
            RegisterRoomSession(roomNumber: 3, port: 2001);

            BindingContext = _viewModel;
        }

        private void RegisterRoomSession(int roomNumber, int port)
        {
            var session = new MonitoringSession(roomNumber, port);
            _viewModel.SetSession(roomNumber, session);
            session.Attach(_viewModel);
            _sessions.Add(session);
        }
    }
}