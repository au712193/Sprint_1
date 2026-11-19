using BusinessLogic;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace BusinessLogic.Test
{
    [TestFixture]
    public class UnitTestReferenceMeasurement2
    {
        [Test]
        public void Person3StressCsv_ShouldCompleteReferenceMeasurement_AndCalculateRMSSD()
        {
            // Arrange
            var peakDetector = new PeakDetector();

            // 5 sekunders warmup + 24 sekunders måling
            var referenceMeasurement = new ReferenceMeasurement(
                warmupSeconds: 5,
                durationSeconds: 54);

            string path = Path.Combine(
                TestContext.CurrentContext.TestDirectory,
                "Person3Stress.csv");

            string[] lines = File.ReadAllLines(path);

            referenceMeasurement.Start();

            // Act
            foreach (string line in lines.Skip(1)) // Springer "Ch0" over
            {
                string[] parts = line.Split(';');

                long sample = long.Parse(parts[0]);

                double amplitude = double.Parse(
                    parts[1],
                    CultureInfo.InvariantCulture);

                long? peak = peakDetector.FindPeak(
                    sample,
                    amplitude);

                referenceMeasurement.AddSample(
                    sample,
                    peak);

                if (referenceMeasurement.IsCompleted)
                    break;
            }

            // Assert
            Assert.That(
                referenceMeasurement.IsCompleted,
                Is.True,
                "Reference-målingen blev ikke færdig.");

            Assert.That(
                referenceMeasurement.RmssdMs,
                Is.GreaterThan(0),
                "RMSSD burde være større end 0.");

            TestContext.WriteLine(
                $"RMSSD = {referenceMeasurement.RmssdMs:F2} ms");
        }
    }
}