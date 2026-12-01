using System;

namespace BusinessLogic
{
    public class VisualAlarm : IAlarm
    {
        public DateTime Timestamp { get; private set; }
        public string Message { get; private set; } = string.Empty;
        public bool IsActive { get; private set; }
        public AlarmController.AlarmPriority Priority { get; private set; }

        public VisualAlarm(string message)
        {
            Message = message;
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