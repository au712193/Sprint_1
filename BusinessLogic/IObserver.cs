using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic;

public interface IObserver
{
    void Update(string status, double prv, IAlarm? alarm = null);
}