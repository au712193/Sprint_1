using System;

namespace BusinessLogic
{
    public class AuditiveAlarm : IAlarm
    {
        public bool IsActive { get; private set; }
        public AlarmController.AlarmPriority Priority { get; private set; }

        public int RepeatIntervalMs => Priority == AlarmController.AlarmPriority.Medium ? 10000 : 20000;
        public int Volume => 90;

        public void Send(AlarmController.AlarmPriority priority)
        {
            Priority = priority;
            IsActive = true;
        }

        public void Stop() => IsActive = false;
    }
}