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

        public MonitoringSession()
        {
            _socketServer = new SocketServer();
            _prvAnalysis = new PRVAnalysis(20);
            _socketServer.DataReceived += HandleIncomingData;
            _socketServer.Connect();
        }

        public MonitoringSession(SocketServer socketServer)
        {
            _socketServer = socketServer;
            _prvAnalysis = new PRVAnalysis(20);
            _socketServer.DataReceived += HandleIncomingData;
        }

        public void Attach(IObserver observer)
        {
            if (!_observers.Contains(observer))
                _observers.Add(observer);
        }

        public void Detach(IObserver observer) => _observers.Remove(observer);

        public void HandleIncomingData(long sample, double amplitude)
        {
            // 1. Find peak ud fra indkommende sample og amplitude
            long? peakSample = _peakDetector.FindPeak(sample, amplitude);

            // 2. Når et peak er fundet: beregn peak-to-peak og opdater PRV (RMSSD)
            if (peakSample.HasValue)
            {
                double prv = _prvAnalysis.AddPeak(peakSample.Value);

                // Kræver mindst 3 peaks (2 PP-intervaller) før første RMSSD-værdi kan vises
                if (prv > 0)
                {
                    CheckThreshold(prv);
                }
            }
        }

        public void CheckThreshold(double prv)
        {
            _prvAnalysis.DetectDeviation(prv);
            _status = prv < _prvAnalysis.Threshold ? "Alarm" : "Normal";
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
