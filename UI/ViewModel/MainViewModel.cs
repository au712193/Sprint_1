using System;
using System.Collections.Generic;
using System.Text;
using SystemMonitor;
using System.ComponentModel;
using Microsoft.Maui.Dispatching;

namespace SemesterProjekt.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private string _currentSignal = "Ingen data";

        public string CurrentSignal
        {
            get => _currentSignal;
            set
            {
                if (_currentSignal != value)
                {
                    _currentSignal = value;
                    OnPropertyChanged(nameof(CurrentSignal));
                }
            }
        }

        private readonly SocketServer _server;

        public MainViewModel(SocketServer server)
        {
            _server = server;

            SocketServer.OnDataReceived += data =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    CurrentSignal = data;
                });
            };

            _ = _server.RunServer();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }
}

