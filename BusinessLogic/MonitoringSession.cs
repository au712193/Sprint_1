using DataAccess;
using System;
using System.Collections.Generic;
using System.Diagnostics;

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
        public event Action<IAlarm>? AlarmTriggered;
        public event Action<int, ReferenceResult>? ReferenceCompleted;
        private readonly object _observerLock = new(); //obeject af Observer, for at kunne lave en Lock.
        private readonly AlarmController _alarmController;
        public int RoomNumber { get; }
        
        public MonitoringSession(int roomNumber, int port)
        {
            RoomNumber = roomNumber;
            _socketServer = new SocketServer(port);
            _peakDetector = new PeakDetector();
            _referenceMeasurement = new ReferenceMeasurement();
            _prvAnalysis = new PRVAnalysis();
            _alarmController = new AlarmController();

            WireEvents();
            _socketServer.Connect();
        }

        public MonitoringSession(SocketServer socketServer) //Konstructor til tests. Når TCP ikke bruges kan programmet stadig køres. ################### 0 refs?
        {
            _socketServer = socketServer;
            _peakDetector = new PeakDetector();
            _referenceMeasurement = new ReferenceMeasurement();
            _prvAnalysis = new PRVAnalysis();
            _alarmController = new AlarmController();

            WireEvents();
        }

        private void WireEvents() //Events håndtering
        {
            _socketServer.DataReceived += HandleIncomingData; //Når socketserver modtager data skal HandleIncomingData kaldes.
            _socketServer.StatusChanged += HandleSocketStatusChanged; //Hvis status'en ændres skal handleSocketStatusChanged kaldes.

            _referenceMeasurement.ReferenceCompleted += result =>
            {
                _alarmController.SetReferenceBaseline(result.RmssdMs, result.HeartRateBpm);
                ReferenceCompleted?.Invoke(RoomNumber, result);
            };

            _alarmController.AlarmTriggered += alarm =>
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

        private void Notify()
        {
            MonitoringData data = new MonitoringData
            {
                RoomNumber = RoomNumber,
                Status = GetCurrentStatus(),
                PrvMs = _prvAnalysis.CurrentPRV,
                HeartRateBpm = _prvAnalysis.CurrentHeartRate,
                Priority = _alarmController.CurrentPriority,
                IsSnoozed = _alarmController.IsSnoozed
            };

            lock (_observerLock)
            {
                foreach (IObserver observer in _observers)
                {
                    observer.Update(data);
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

            if (peakSample.HasValue)
            {
                _prvAnalysis.AddPeak(peakSample.Value);

                double prv =
                    _prvAnalysis.CurrentPRV;

                double heartRate =
                    _prvAnalysis.CurrentHeartRate;

                if (prv > 0 && heartRate > 0)
                {
                    _alarmController.Evaluate(
                        peakSample.Value,
                        prv,
                        heartRate);

                    _status = GetCurrentStatus();

                    Debug.WriteLine($"[SESSION] Stue {RoomNumber} | Sample={peakSample.Value} | PRV={prv:F1} | Puls={heartRate:F1} | Status={GetCurrentStatus()}");
                    
                    Notify();
                }
                if (sample % 200 == 0)
                {
                    Debug.WriteLine($"[SESSION R{RoomNumber}] sample={sample}, amp={amplitude:F2}, peak={peakSample?.ToString() ?? "-"}");
                }

                if (peakSample.HasValue)
                {
                    Debug.WriteLine($"[PEAK R{RoomNumber}] peakSample={peakSample.Value}, prv={_prvAnalysis.CurrentPRV:F1}, hr={_prvAnalysis.CurrentHeartRate:F1}");
                }
            }
        }

        public void ResetAlarm()
        {
            _alarmController.ResetAlarm();

            _status = GetCurrentStatus();

            Notify();
        }

        private string GetCurrentStatus() // Returnerer den aktuelle status baseret på PRVAnalysis' alarmtilstand.
        {
            if (_alarmController.CurrentPriority ==
                AlarmController.AlarmPriority.Medium)
            {
                return "MediumAlarm";
            }

            if (_alarmController.CurrentPriority ==
                AlarmController.AlarmPriority.Low)
            {
                return "LowAlarm";
            }

            if (_alarmController.IsSnoozed)
            {
                return "Snoozed";
            }

            return "Normal";
        }
    }
} 