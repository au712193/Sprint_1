using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic.Test
{
    public class UnitTest_PRV_Analysis_Threshold
    {
        [Test]
        public void SetReferenceBaseline_SetsThresholdTo60Percent()
        {
            var prv = new PRVAnalysis(200);

            prv.SetReferenceBaseline(100);

            Assert.That(prv.BaselineRMSSD, Is.EqualTo(100));
            Assert.That(prv.Threshold, Is.EqualTo(60));
        }
    }
}
