using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic.Test
{
    public class UnitTest_PRV_Analysis_RecoveryThreshold
    {
        [Test]
        public void RecoveryThreshold_Is15PercentAboveThreshold()
        {
            var prv = new PRVAnalysis(200);

            prv.Threshold = 40;

            Assert.That(
                prv.RecoveryThreshold,
                Is.EqualTo(46));
        }
    }
}
