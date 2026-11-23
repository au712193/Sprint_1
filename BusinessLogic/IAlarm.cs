using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public interface IAlarm
    {
        DateTime Timestamp { get; set; }
        string Message { get; set; }
        bool IsActive { get; }
        void Send();
        void Stop();

    }
}
