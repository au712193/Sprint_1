using System;

namespace BusinessLogic
{
    public class AuditiveAlarm : IAlarm
    {
        public DateTime Timestamp { get; private set; }
        public string Message { get; private set; } = string.Empty;
        public bool IsActive { get; private set; }
        public AlarmController.AlarmPriority Priority { get; private set; }

        // Sætter automatisk 10 sekunder ved Medium, ellers 20 sekunder
        public int RepeatIntervalMs => Priority == AlarmController.AlarmPriority.Medium ? 10000 : 20000;

        public int Volume => 90;

        public void Send(AlarmController.AlarmPriority priority, string message)
        {
            Priority = priority;
            Message = message;
            Timestamp = DateTime.Now;
            IsActive = true;
        }

        public void Stop()
        {
            IsActive = false;
        }
    }
}