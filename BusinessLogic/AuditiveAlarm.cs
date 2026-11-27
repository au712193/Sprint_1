using System;

namespace BusinessLogic
{
    public class AuditiveAlarm : IAlarm
    {
        public DateTime Timestamp { get; private set; }

        public string Message { get; private set; } = string.Empty;

        public int Volume { get; }

        public int RepeatIntervalMs { get; }

        public bool IsActive { get; private set; }

        public AlarmController.AlarmPriority Priority { get; private set; }

        public AuditiveAlarm(string message, int volume, int repeatIntervalMs)
        {
            Message = message;
            Volume = volume;
            RepeatIntervalMs = repeatIntervalMs;
        }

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