using DataAccess;
using System.Collections.Generic;

namespace BusinessLogic
{
    public class MonitoringSession
    {
        private readonly List<IObserver> _observers = new();
        private readonly PeakDetector _peakDetector = new();
        private readonly PRVAnalysis _prvAnalysis;
        private readonly SocketServer _socketServer;
        private string _status = "Normal";

        // 1. Parameterløs constructor til PresentationLayer (3-lags arkitektur)
        public MonitoringSession()
        {
            _socketServer = new SocketServer();
            _prvAnalysis = new PRVAnalysis(20);
            _socketServer.DataReceived += HandleIncomingData;
            _socketServer.Connect(); // Starter baggrundstråden i DataAccess
        }

        public MonitoringSession(SocketServer socketServer)
        {
            _socketServer = socketServer;

            _prvAnalysis = new PRVAnalysis(20); //tager en threshold på 20

            _socketServer.DataReceived += HandleIncomingData;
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

        private void HandleIncomingData(long time, double voltage)
        {
            var peak = _peakDetector.FindPeak(time, voltage);

            if (peak.HasValue)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Peak fundet -> Tid: {peak.Value.Time}, Volt: {peak.Value.Voltage}");

                Notify("Peak fundet", peak.Value.Voltage);
            }
        }

        public void CheckThreshold(double prv)
        {
            _prvAnalysis.DetectDeviation(prv);

            if (prv < _prvAnalysis.Threshold)
            {
                _status = "Alarm";
            }
            else
            {
                _status = "Normal";
            }

            Notify(_status, prv);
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
