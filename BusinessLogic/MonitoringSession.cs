using DataAccess;
using System;
using System.Collections.Generic;

namespace BusinessLogic
{
    public class MonitoringSession
    {
        private readonly List<IObserver> _observers = new();
        private readonly PeakDetector _peakDetector;
        private readonly ReferenceMeasurement _referenceMeasurement;
        private readonly PRVAnalysis _prvAnalysis;
        private readonly SocketServer _socketServer;
        private readonly AlarmController _alarmController;
        private readonly object _observerLock = new();

        public event Action<bool>? ConnectionChanged;
        public event Action<IAlarm>? AlarmTriggered;
        public event Action<int, ReferenceResult>? ReferenceCompleted;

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

        private void WireEvents()
        {
            _socketServer.DataReceived += HandleIncomingData;
            _socketServer.StatusChanged += HandleSocketStatusChanged;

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

        private void HandleSocketStatusChanged(string socketStatus)
        {
            if (socketStatus.Contains("Klient forbundet", StringComparison.OrdinalIgnoreCase))
            {
                ConnectionChanged?.Invoke(true);
            }
            else if (socketStatus.Contains("Klient afbrød", StringComparison.OrdinalIgnoreCase))
            {
                ConnectionChanged?.Invoke(false);
            }
        }

        public void Attach(IObserver observer)
        {
            lock (_observerLock)
            {
                if (!_observers.Contains(observer))
                {
                    _observers.Add(observer);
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
            if (!_referenceMeasurement.IsRecording && !_referenceMeasurement.IsCompleted)
            {
                _referenceMeasurement.Start();
            }

            long? peakSample = _peakDetector.FindPeak(sample, amplitude);
            _referenceMeasurement.AddSample(sample, peakSample);

            if (!peakSample.HasValue)
            {
                return;
            }

            _prvAnalysis.AddPeak(peakSample.Value);

            double prv = _prvAnalysis.CurrentPRV;
            double heartRate = _prvAnalysis.CurrentHeartRate;

            if (prv > 0 && heartRate > 0)
            {
                _alarmController.Evaluate(peakSample.Value, prv, heartRate);
                Notify();
            }
        }

        public void ResetAlarm()
        {
            _alarmController.ResetAlarm();
            Notify();
        }

        private string GetCurrentStatus()
        {
            if (_alarmController.CurrentPriority == AlarmController.AlarmPriority.Medium)
            {
                return "MediumAlarm";
            }

            if (_alarmController.CurrentPriority == AlarmController.AlarmPriority.Low)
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