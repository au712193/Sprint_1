using BusinessLogic.BusinessLogic;
using DataAccess;
using System.Collections.Generic;

namespace BusinessLogic
{
    public class MonitoringSession
    {
        private readonly List<IObserver> _observers = new();

        private readonly PRVAnalysis _prvAnalysis;

        private readonly SocketServer _socketServer;

        private string _status = "Normal";

        public MonitoringSession(SocketServer socketServer)
        {
            _socketServer = socketServer;

            _prvAnalysis = new PRVAnalysis(20);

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

        private void HandleIncomingData(double prv)
        {
            CheckThreshold(prv);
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
