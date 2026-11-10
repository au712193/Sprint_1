using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public class ViusualAlarm : IAlarm
    {
        public DateTime timestamp {  get; set; }
        public int Brightness { get; set; }
        
        public void send()
        {

        }
    }
}
