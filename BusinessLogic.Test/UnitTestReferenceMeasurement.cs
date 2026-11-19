using BusinessLogic;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace BusinessLogic.Test
{
    [TestFixture]
    public class UnitTestReferenceMeasurement
    {
        [Test]
        public void Person2Csv_ShouldCompleteReferenceMeasurement_AndCalculateRMSSD()
        {
            // Arrange
            var peakDetector = new PeakDetector();
            var referenceMeasurement = new ReferenceMeasurement();

            string path = Path.Combine(
                TestContext.CurrentContext.TestDirectory,
                "subject6_test_scenario.csv");

            string[] lines = File.ReadAllLines(path);

            // Start målingen
            referenceMeasurement.Start();

            // Act
            foreach (string line in lines.Skip(1)) // spring "Ch0" over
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
            referenceMeasurement.RmssdMs,
            Is.GreaterThan(0));

            TestContext.WriteLine($"RMSSD = {referenceMeasurement.RmssdMs:F2} ms");
        }
    }
}