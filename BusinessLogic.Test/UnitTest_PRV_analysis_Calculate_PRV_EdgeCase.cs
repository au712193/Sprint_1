using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic.Test
{
    public class UnitTest_PRV_analysis_Calculate_PRV_EdgeCase
    {
        [Test]
        public void CalculatePRV_WithSingleInterval_ReturnsZero()
        {
            var intervals = new List<double>
        {
            1000,
            1000
        };

            double rmssd = PRVAnalysis.CalculatePRV(intervals);

            Assert.That(rmssd, Is.EqualTo(0));
        }
    }
}
