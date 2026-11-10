using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public interface IAlarm
    {
        DateTime timestamp { get; set; }

        void send()
        {

        }
    }
}
