using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic.Test
{
    public class UnitTest_PRV_analysis_Calculate_PRV
    {
        [Test]
        public void CalculatePRV_WithKnownIntervals_ReturnsExpectedRMSSD()
        {
            var intervals = new List<double>
            {
            1000,
            1100,
            };

            double rmssd = PRVAnalysis.CalculatePRV(intervals);

            Assert.That(rmssd, Is.EqualTo(100).Within(0.01));
        }
    }
}
