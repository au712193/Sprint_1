using DataAccess;
using System;
using System.Collections.Generic;

namespace BusinessLogic
{
    public class MonitoringSession
    {
        private readonly List<IObserver> _observers = new(); //GoF observer oprettes
        private readonly PeakDetector _peakDetector;
        private readonly ReferenceMeasurement _referenceMeasurement;
        private readonly PRVAnalysis _prvAnalysis;
        private readonly SocketServer _socketServer;
        private string _status = "Normal"; //Status sættes til "normal"
        public event Action<bool>? ConnectionChanged; //Event ConnectionChanged til socketserveren.
        private readonly object _observerLock = new(); //obeject af Observer, for at kunne lave en Lock.

        public MonitoringSession() //Parameterløs konstructor
        {
            _socketServer = new SocketServer();
            _peakDetector = new PeakDetector();
            _referenceMeasurement = new ReferenceMeasurement();
            _prvAnalysis = new PRVAnalysis(); 

            WireEvents();
            _socketServer.Connect();
        }

        public MonitoringSession(SocketServer socketServer) //Konstructor til tests. Når TCP ikke bruges kan programmet stadig køres. ################### 0 refs?
        {
            _socketServer = socketServer;
            _peakDetector = new PeakDetector();
            _referenceMeasurement = new ReferenceMeasurement();
            _prvAnalysis = new PRVAnalysis();

            WireEvents();
        }
        public event Action<IAlarm>? AlarmTriggered;

        private void WireEvents() //Events håndtering
        {
            _socketServer.DataReceived += HandleIncomingData; //Når socketserver modtager data skal HandleIncomingData kaldes.
            _socketServer.StatusChanged += HandleSocketStatusChanged; //Hvis status'en ændres skal handleSocketStatusChanged kaldes.

            _referenceMeasurement.ReferenceCompleted += referenceRmssd => //Når ReferenceMeasureMent er færdig sendes referenceværdien til prvAnalysis. 
            {
                _prvAnalysis.SetReferenceBaseline(referenceRmssd);
            };
            _prvAnalysis.AlarmTriggered += alarm => //Når en alarm udløses, skal den sendes til MAUI.
            {
                AlarmTriggered?.Invoke(alarm);
            };
        }

        private void HandleSocketStatusChanged(string socketStatus) //Håndterer socketStatus. 
        {
            if (socketStatus.Contains("Klient forbundet", StringComparison.OrdinalIgnoreCase)) //hvis socketServer indeholder "klient forbundet. sættes connectionChanged til invoke(true). Ignorer hvis det er forskelligt ift. store eller små bogstaver.
            {
                ConnectionChanged?.Invoke(true);
            }
            else if (socketStatus.Contains("Klient afbrød", StringComparison.OrdinalIgnoreCase)) //hvis socketServer indeholder "klient afbrød. sættes connectionChanged til invoke(false). Ignorer hvis det er forskelligt ift. store eller små bogstaver.
            { 
                ConnectionChanged?.Invoke(false);
            }
        }

        public void Attach(IObserver observer)
        {
            lock (_observerLock) // Sørger for at kun én tråd ad gangen kan ændre observer-listen.
            {
                if (!_observers.Contains(observer)) //Hvis ikke oberserverlisten er registreret 
                {
                    _observers.Add(observer); //Tilføjes observeren til listen over observerer. 
                }
            }
        }

        public void Detach(IObserver observer) //################# 0 refs
        {
            lock (_observerLock) //Sørger for at kun én tråd ad gangen kan ændre observer-listen.
            {
                _observers.Remove(observer); //Fjerner observer fra observerlisten.
            }
        }

        private void Notify(string status, double prv)
        {
            lock (_observerLock) //Sørger for at kun én tråd ad gangen kan ændre observer-listen.
            {
                foreach (var observer in _observers) //For hver observer i observerlisten.
                {
                    observer.Update(status, prv);  //Skal observeren opdateres med status og prv. 
                }
            }
        }

        public void HandleIncomingData(long sample, double amplitude) 
        {
            if (!_referenceMeasurement.IsRecording && !_referenceMeasurement.IsCompleted) //Når der kommer data startes referencemålingen, hvis ikke referencemålingen allerede er i gang eller at den er færdig.
            {
                _referenceMeasurement.Start(); 
            }

            long? peakSample = _peakDetector.FindPeak(sample, amplitude); //Undersøger om samplet indeholder et peak.
            _referenceMeasurement.AddSample(sample, peakSample);  //Sender sample og eventuelt peak videre til referencemålingen.

            if (peakSample.HasValue) //Hvis der blev fundet et peak fortsættes PRV-beregningen
            {
                double prv = _prvAnalysis.AddPeak(peakSample.Value);  //Tilføjer det nye peak til PRV-analysen.

                if (prv > 0) //Hvis prv'en bliver beregnet og er over 0, så GetCurrentStatus sættes til status.  
                {
                    _status = GetCurrentStatus();
                    Notify(_status, prv); //Fortæller til observers den nye status og prv.
                }
            }
        }

        public void CheckThreshold(double prv) //########################### 0 refs
        {
            _prvAnalysis.TriggerAlarm();
            _status = GetCurrentStatus();
            Notify(_status, prv);
        }

        public void ResetAlarm()
        {
            _prvAnalysis.ResetAlarm(); //Kvitterer/nulstiller alarmtilstanden.
            _status = GetCurrentStatus(); //Henter den nye status efter nulstillingen.
            Notify(_status, _prvAnalysis.CurrentPRV); //Opdaterer observers med den nye status.
        }

        private string GetCurrentStatus() // Returnerer den aktuelle status baseret på PRVAnalysis' alarmtilstand.
        {
            if (_prvAnalysis.IsAlarmTriggered)
            {
                return "Alarm";
            }
            else if (_prvAnalysis.IsSnoozed)
            {
                return "Snoozed";
            }
            else
            {
                return "Normal";
            }
        }
    }
} 