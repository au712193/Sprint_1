using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic.Test
{
    public class UnitTest_AlarmController_RecoveryThreshold
    {
        [Test]
        public void RmssdRecoveryThreshold_Is15PercentAboveThreshold()
        {
            var alarm = new AlarmController();

            alarm.SetReferenceBaseline(100, 60);

            Assert.That(
                alarm.RmssdRecoveryThreshold,
                Is.EqualTo(69));
        }
    }
}
