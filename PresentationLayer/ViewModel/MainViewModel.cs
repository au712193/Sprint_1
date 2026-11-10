using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Dispatching;
using BusinessLogic;

namespace SemesterProjekt.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly SocketServer _server;
        private string _currentSignal = "Ingen data";
        private string _serverStatus = "Server starter...";

        public string CurrentSignal
        {
            get => _currentSignal;
            set
            {
                if (_currentSignal != value)
                {
                    _currentSignal = value;
                    OnPropertyChanged();
                }
            }
        }

        public string ServerStatus
        {
            get => _serverStatus;
            set
            {
                if (_serverStatus != value)
                {
                    _serverStatus = value;
                    OnPropertyChanged();
                }
            }
        }

        public MainViewModel(SocketServer server)
        {
            _server = server;

            // Lyt på serverens events og opdater UI via MainThread
            _server.OnDataReceived += (data) =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    CurrentSignal = data;
                });
            };

            _server.OnStatusChanged += (status) =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    ServerStatus = status;
                });
            };

            // Start socket serveren
            _server.RunServer();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}