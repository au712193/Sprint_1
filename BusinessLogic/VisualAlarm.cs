using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public class VisualAlarm : IAlarm
    {
        public DateTime Timestamp {  get; set; }
        public string Message { get; set; }
        public int Brightness { get; set; }
        public bool IsActive { get; set; }

        public VisualAlarm(string message, int brightness) 
        {
            Message = message;
            Brightness = brightness;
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
