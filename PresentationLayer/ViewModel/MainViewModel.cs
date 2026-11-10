using BusinessLogic;
using Java.Util;
using Microsoft.Maui.ApplicationModel;
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using BusinessLogic;


namespace PresentationLayer.ViewModel
{

    public class MainViewModel : IObserver, INotifyPropertyChanged
    {
        private string _status = "Normal"; // Property to hold the current status
        private double _currentPRV = 0.0; // Property to hold the current PRV value
        private bool _isAlarmTriggered = false; // Property to indicate if an alarm is triggered

        public string status // Property to hold the current status
        {
            get => _status; // PropertyChanged event for status
            set { _status = value; OnPropertyChanged(); } // PropertyChanged event for status
        }

        public double currentPRV // Property to hold the current PRV value
        {
            get => _currentPRV; // PropertyChanged event for currentPRV
            set { _currentPRV = value; OnPropertyChanged(); } // PropertyChanged event for currentPRV
        }

        public bool isAlarmTriggered // Property to indicate if an alarm is triggered
        {
            get => _isAlarmTriggered; // PropertyChanged event for isAlarmTriggered
            set { _isAlarmTriggered = value; OnPropertyChanged(); } // PropertyChanged event for isAlarmTriggered
        }

        // Realisering af IObserver-kontrakten fra BusinessLogic
        public void update(string status, double prv) // Metode, der implementerer IObserver-interface og opdaterer ViewModel-egenskaber baseret på statusændringer fra MonitoringSession
        {
            // Da data modtages på en baggrundstråd, skal MAUI GUI opdateres via MainThread
            if (MainThread.IsMainThread) // Tjekker, om vi allerede er på hovedtråden, så vi kan opdatere UI'et direkte uden at bruge MainThread
            {
                SetValues(status, prv); // Hvis vi allerede er på hovedtråden, kan vi direkte opdatere ViewModel-egenskaberne
            }
            else // Hvis vi ikke er på hovedtråden, skal vi bruge MainThread til at opdatere UI'et
            {
                MainThread.BeginInvokeOnMainThread(() => // Sikrer, at UI-opdateringer sker på hovedtråden for at undgå trådproblemer
                {
                    SetValues(status, prv); // Opdaterer ViewModel-egenskaberne på hovedtråden for at sikre trådsikkerhed og korrekt opdatering af UI'et
                });
            }
        }

        private void SetValues(string newStatus, double newPrv) // Hjælpefunktion til at opdatere ViewModel-egenskaberne baseret på statusændringer fra MonitoringSession
        {
            status = newStatus; // Opdaterer status-egenskaben med den nye statusværdi
            currentPRV = newPrv; // Opdaterer currentPRV-egenskaben med den nye PRV-værdi
            isAlarmTriggered = (newStatus == "Alarm"); // Opdaterer isAlarmTriggered-egenskaben baseret på den nye statusværdi (true, hvis status er "Alarm", ellers false)
        }

        public event PropertyChangedEventHandler? PropertyChanged; // Event, der bruges til at informere UI'et om ændringer i ViewModel-egenskaberne, så UI'et kan opdateres korrekt
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) // Metode, der kaldes, når en ViewModel-egenskab ændres, og informerer UI'et om ændringen via PropertyChanged-eventet
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName)); // Udløser PropertyChanged-eventet med navnet på den ændrede egenskab, så UI'et kan opdatere den tilsvarende visning
        }
    }
}