using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic.Test
{
    public class UnitTest_AlarmController_Threshold
    {
        [Test]
        public void SetReferenceBaseline_SetsRmssdThresholdTo60Percent()
        {
            var alarm = new AlarmController();

            alarm.SetReferenceBaseline(100, 60);

            Assert.That(alarm.BaselineRMSSD, Is.EqualTo(100));
            Assert.That(alarm.RmssdThreshold, Is.EqualTo(60));
        }
    }
}
