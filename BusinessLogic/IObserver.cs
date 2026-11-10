using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic;

public interface IObserver
{
    void update(string status, double prv);
}