using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public interface IObserver
    {
        void Update(MonitoringData data);
    }
}