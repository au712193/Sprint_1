using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic.Test
{
    public class UnitTest_PRV_analysis_AddPeak_NegativeScenario
    {
        [Test]
        public void AddPeak_IgnoresIntervalsBelow400ms()
        {
            var prv = new PRVAnalysis();

            prv.AddPeak(1000);

            // 60 samples * 5ms = 300 ms
            prv.AddPeak(1060);

            Assert.That(prv.CurrentPRV, Is.EqualTo(0));
            Assert.That(prv.CurrentHeartRate, Is.EqualTo(0));
            Assert.That(prv.LatestPeakToPeakMs, Is.EqualTo(0));
        }
    }
}
