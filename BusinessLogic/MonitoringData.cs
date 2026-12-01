using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public class MonitoringData
    {
        public int RoomNumber { get; set; }
        public double PrvMs { get; set; }
        public double HeartRateBpm { get; set; }
        public AlarmController.AlarmPriority Priority {  get; set; }
        public bool IsSnoozed { get; set; }
    }
}
