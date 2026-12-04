using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public interface IObserver
    {
        void Update(
            int roomNumber,
            double prvMs,
            double heartRateBpm,
            AlarmController.AlarmPriority priority,
            bool isSnoozed);
    }
}