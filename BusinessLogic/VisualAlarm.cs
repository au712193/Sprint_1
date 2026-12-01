using System;

namespace BusinessLogic
{
    public class VisualAlarm : IAlarm
    {
        public bool IsActive { get; private set; }
        public AlarmController.AlarmPriority Priority { get; private set; }

        public void Send(AlarmController.AlarmPriority priority)
        {
            Priority = priority;
            IsActive = true;
        }

        public void Stop()
        {
            IsActive = false;
        }
    }
}