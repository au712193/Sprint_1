using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public class VisualAlarm : IAlarm
    {
        public DateTime Timestamp { get; private set; }

        public string Message { get; private set; } = string.Empty;

        public int Brightness { get; }

        public bool IsActive { get; private set; }

        public AlarmController.AlarmPriority Priority { get; private set; }

        public VisualAlarm(string message, int brightness)
        {
            Message = message;
            Brightness = brightness;
        }

        public void Send(
            AlarmController.AlarmPriority priority,
            string message)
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