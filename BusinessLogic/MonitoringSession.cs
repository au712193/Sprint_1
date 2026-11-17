using DataAccess;
using System.Collections.Generic;

namespace BusinessLogic
{
    public class MonitoringSession
    {
        private readonly List<IObserver> _observers = new();

        private readonly PeakDetector _peakDetector;

        private readonly PRVAnalysis _prvAnalysis;

        private readonly SocketServer _socketServer;

        private string _status = "Normal";

        public MonitoringSession(double sampleRateHz = 500)
        {
            _socketServer = new SocketServer();

            _peakDetector = new PeakDetector(sampleRateHz);

            _prvAnalysis =
                new PRVAnalysis(sampleRateHz, 20);

            _socketServer.DataReceived += HandleIncomingData;

            _socketServer.Connect();
        }

        public MonitoringSession(
            SocketServer socketServer,
            double sampleRateHz = 500)
        {
            _socketServer = socketServer;

            _peakDetector = new PeakDetector(sampleRateHz);

            _prvAnalysis =
                new PRVAnalysis(sampleRateHz, 20);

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

        public void HandleIncomingData(
            long sample,
            double amplitude)
        {
            long? peakSample =
                _peakDetector.FindPeak(
                    sample,
                    amplitude);

            if (peakSample.HasValue)
            {
                double prv =
                    _prvAnalysis.AddPeak(
                        peakSample.Value);

                if (prv > 0)
                {
                    CheckThreshold(prv);
                }
            }
        }

        public void CheckThreshold(double prv)
        {
            _prvAnalysis.DetectDeviation(prv);

            _status =
                prv < _prvAnalysis.Threshold
                    ? "Alarm"
                    : "Normal";

            Notify(_status, prv);
        }

        private void Notify(
            string status,
            double prv)
        {
            foreach (var observer in _observers)
            {
                observer.Update(status, prv);
            }
        }
    }
}
