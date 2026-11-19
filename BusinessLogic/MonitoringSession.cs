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
        private string _status = "Normal";
        private const double SampleRateHz = 200;

        public event Action<bool>? ConnectionChanged;

        public MonitoringSession(double sampleRateHz = 500)
        {
            _socketServer = new SocketServer();
            _peakDetector = new PeakDetector(SampleRateHz);
            _referenceMeasurement = new ReferenceMeasurement(SampleRateHz);
            _prvAnalysis = new PRVAnalysis(SampleRateHz, 20);

            WireEvents();
            _socketServer.Connect();
        }

        public MonitoringSession(SocketServer socketServer, double sampleRateHz = 500)
        {
            _socketServer = socketServer;
            _peakDetector = new PeakDetector(SampleRateHz);
            _referenceMeasurement = new ReferenceMeasurement(SampleRateHz);
            _prvAnalysis = new PRVAnalysis(SampleRateHz, 20);

            WireEvents();
        }

        private void WireEvents()
        {
            _socketServer.DataReceived += HandleIncomingData;
            _socketServer.StatusChanged += HandleSocketStatusChanged;

            _referenceMeasurement.ReferenceCompleted += avgPeakDistanceMs =>
            {
                _prvAnalysis.SetReferenceBaseline(avgPeakDistanceMs);
            };
        }

        private void HandleSocketStatusChanged(string socketStatus)
        {
            if (socketStatus.Contains("Klient forbundet", StringComparison.OrdinalIgnoreCase))
            {
                if (!_referenceMeasurement.IsRecording && !_referenceMeasurement.IsCompleted)
                {
                    _referenceMeasurement.Start();
                }
                ConnectionChanged?.Invoke(true);
            }
            else if (socketStatus.Contains("Klient afbrød", StringComparison.OrdinalIgnoreCase))
            {
                ConnectionChanged?.Invoke(false);
            }
        }

        public void Attach(IObserver observer)
        {
            if (!_observers.Contains(observer))
            {
                _observers.Add(observer);
            }
        }

        public void Detach(IObserver observer)
        {
            _observers.Remove(observer);
        }

        public void HandleIncomingData(long sample, double amplitude)
        {
            if (!_referenceMeasurement.IsRecording && !_referenceMeasurement.IsCompleted)
            {
                _referenceMeasurement.Start();
            }

            long? peakSample = _peakDetector.FindPeak(sample, amplitude);
            _referenceMeasurement.AddSample(sample, peakSample);

            if (peakSample.HasValue)
            {
                double prv = _prvAnalysis.AddPeak(peakSample.Value, _referenceMeasurement.IsCompleted);

                if (prv > 0)
                {
                    _status = GetCurrentStatus();
                    Notify(_status, prv);
                }
            }
        }

        public void CheckThreshold(double prv)
        {
            _prvAnalysis.DetectDeviation(prv);
            _status = prv < _prvAnalysis.Threshold ? "Alarm" : "Normal";
            Notify(_status, prv);
        }

        public void ResetAlarm()
        {
            _prvAnalysis.ResetAlarm();
            _status = GetCurrentStatus();
            Notify(_status, _prvAnalysis.CurrentPRV);
        }

        private string GetCurrentStatus()
        {
            if (_prvAnalysis.IsAlarmTriggered) return "Alarm";
            if (_prvAnalysis.IsSnoozed) return "Snoozed";
            return "Normal";
        }

        private void Notify(string status, double prv)
        {
            foreach (var observer in _observers)
            {
                observer.Update(status, prv);
            }
        }
    }
}