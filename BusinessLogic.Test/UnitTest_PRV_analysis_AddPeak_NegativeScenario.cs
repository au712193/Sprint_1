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
            var prv = new PRVAnalysis(200);

            prv.AddPeak(1000);
            double rmssd = prv.AddPeak(1060); // 300 ms

            Assert.That(rmssd, Is.EqualTo(0));
        }
    }
}
