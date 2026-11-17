using System.Globalization;
using BusinessLogic;
using NUnit.Framework;

namespace BusinessLogic.Test
{
    [TestFixture]
    public class PeakDetectorTests
    {
        private PeakDetector _uut; // Unit-under-test[cite: 26]

        [SetUp]
        public void Setup()
        {
            _uut = new PeakDetector();
        }

        [Test]
        public void FindPeak_With500HzCsvData_DetectsValidPhysiologicalPeaks()
        {
            // Arrange
            string path = Path.Combine(
                TestContext.CurrentContext.TestDirectory,
                "500hz30sekhludenforstærkning.csv");

            Assert.That(File.Exists(path), Is.True, $"CSV-filen blev ikke fundet på stien: {path}");

            string[] lines = File.ReadAllLines(path);
            var detectedPeaks = new List<long>();

            // Act: Fodr alle samples fra filen ind i PeakDetector
            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                // Dansk Excel gemmer med ';', engelsk med ','
                string[] cols = line.Contains(';') ? line.Split(';') : line.Split(',');
                if (cols.Length < 2) continue;

                if (long.TryParse(cols[0].Trim(), out long sample) &&
                    double.TryParse(cols[1].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double amplitude))
                {
                    long? peakSample = _uut.FindPeak(sample, amplitude);
                    if (peakSample.HasValue)
                    {
                        detectedPeaks.Add(peakSample.Value);
                    }
                }
            }

            // Udskriv resultaterne til Test Explorer
            TestContext.Out.WriteLine($"Indlæste rækker: {lines.Length}");
            TestContext.Out.WriteLine($"Antal detekterede peaks på 30 sek.: {detectedPeaks.Count}");

            for (int i = 1; i < detectedPeaks.Count; i++)
            {
                double ppMs = (detectedPeaks[i] - detectedPeaks[i - 1]) * 2.0; // 500 Hz = 2 ms pr. sample
                TestContext.Out.WriteLine($"Peak {i}: Sample {detectedPeaks[i]} | PP-interval: {ppMs} ms");
            }

            // Assert: På 30 sekunder bør en hvilepuls (40-150 BPM) give mellem 20 og 75 peaks[cite: 25]
            Assert.That(detectedPeaks.Count, Is.InRange(20, 75));
        }
    }
}