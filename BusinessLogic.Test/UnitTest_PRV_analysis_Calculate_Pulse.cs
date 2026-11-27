using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic.Test
{
    public class UnitTest_PRV_analysis_Calculate_Pulse
    {
        [Test]
        public void CalculateHeartRate_With1000msIntervals_Returns60Bpm()
        {
            var intervals = new List<double>
        {
            1000,
            1000,
            1000
        };

            double bpm = PRVAnalysis.CalculateHeartRate(intervals);

            Assert.That(bpm, Is.EqualTo(60).Within(0.01));
        }

        [Test]
        public void AddPeak_UpdatesHeartRate()
        {
            var prv = new PRVAnalysis();

            prv.AddPeak(0);
            prv.AddPeak(200);

            Assert.That(
                prv.CurrentHeartRate,
                Is.EqualTo(60).Within(0.1));
        }

        [Test]
        public void AddPeak_UpdatesLatestPeakToPeak()
        {
            var prv = new PRVAnalysis();

            prv.AddPeak(0);
            prv.AddPeak(200);

            Assert.That(
                prv.LatestPeakToPeakMs,
                Is.EqualTo(1000).Within(0.1));
        }
    }
}

