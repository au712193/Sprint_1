using System;

namespace BusinessLogic
{
    public interface IAlarm
    {
        bool IsActive { get; }
        AlarmController.AlarmPriority Priority { get; }

        void Send(AlarmController.AlarmPriority priority);
        void Stop();
    }
}