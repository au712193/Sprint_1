using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using SocketServer;

namespace UI.ViewModel
{
    public partial class MainViewModel : ObservableObject
    {
        [ObservableProperty]
        private string currentSignal = "Ingen data";

        public MainViewModel(SocketServer server)
        {
            server.DataReceived += data =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    CurrentSignal = data;
                });
            };

            _ = server.StartAsync();
        }
    }
}

