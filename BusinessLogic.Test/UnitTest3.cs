using System.Globalization;
using BusinessLogic;
using NUnit.Framework;

namespace BusinessLogic.Test
{
    [TestFixture]
    public class PeakDetectorTests4
    {
        private PeakDetector _uut;

        private const double SampleRateHz = 200;

        [SetUp]
        public void Setup()
        {
            _uut = new PeakDetector(SampleRateHz);
        }

        [Test]
        public void FindPeak_WithPerson3Stress()
        {
            string path = Path.Combine(
                TestContext.CurrentContext.TestDirectory,
                "Person3Stress.csv");

            Assert.That(File.Exists(path), Is.True);

            string[] lines = File.ReadAllLines(path);

            var detectedPeaks = new List<long>();

            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                string[] cols =
                    line.Contains(';')
                        ? line.Split(';')
                        : line.Split(',');

                if (cols.Length < 2)
                    continue;

                if (long.TryParse(cols[0], out long sample) &&
                    double.TryParse(
                        cols[1],
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out double amplitude))
                {
                    long? peak =
                        _uut.FindPeak(sample, amplitude);

                    if (peak.HasValue)
                        detectedPeaks.Add(peak.Value);
                }
            }

            double durationSeconds =
                lines.Length / SampleRateHz;

            double samplePeriodMs =
                1000.0 / SampleRateHz;

            double bpm =
                detectedPeaks.Count * 60.0 /
                durationSeconds;

            TestContext.Out.WriteLine(
                $"Signalvarighed: {durationSeconds:F1} sek");

            TestContext.Out.WriteLine(
                $"Detekterede peaks: {detectedPeaks.Count}");

            TestContext.Out.WriteLine(
                $"Puls: {bpm:F1} BPM");

            for (int i = 1; i < detectedPeaks.Count; i++)
            {
                double ppMs =
                    (detectedPeaks[i] - detectedPeaks[i - 1])
                    * samplePeriodMs;

                TestContext.Out.WriteLine(
                    $"Peak {i}: Sample {detectedPeaks[i]} | PP-interval: {ppMs:F0} ms");
            }

            Assert.That(
                detectedPeaks.Count,
                Is.InRange(20, 150));
        }
    }
}