using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public class AuditiveAlarm : IAlarm
    {
        public DateTime Timestamp { get; set; }
        
        public string Message { get; set; }

        public int Volume { get; set; }

        public string Sound {  get; set; }
        public bool IsActive { get; set; }

        public AuditiveAlarm(string message, int volume, string sound)
        {
            Message = message;
            Volume = volume;
            Sound = sound;
        } 

        public void Send()
        {
            Timestamp = DateTime.Now;
            IsActive = true;
        }

        public void Stop()
        {
            IsActive = false;
        }
    }
}
