using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public interface IAlarm
    {
        DateTime Timestamp { get; }

        string Message { get; }

        bool IsActive { get; }

        AlarmController.AlarmPriority Priority { get; }

        void Send(
            AlarmController.AlarmPriority priority,
            string message);

        void Stop();
    }
}
