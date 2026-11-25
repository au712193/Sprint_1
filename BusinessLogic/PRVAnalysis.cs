using System;
using System.Collections.Generic;
using System.Linq;

namespace BusinessLogic
{
    public class PRVAnalysis
    {
        private const double SampleRateHz = 200.0;
        private const int MaximumIntervalCount = 30;

        private readonly object _lock = new();
        private readonly Queue<double> _ppIntervalsMs = new();
        private readonly double _samplePeriodMs;

        private long? _lastPeakSample;

        public double LatestPeakToPeakMs { get; private set; }

        public double CurrentPRV { get; private set; }

        public double CurrentMeanPP { get; private set; }

        public double CurrentHeartRate { get; private set; }

        public PRVAnalysis()
        {
            _samplePeriodMs = 1000.0 / SampleRateHz;
        }

        public void AddPeak(long peakSample) 
        {
            lock (_lock)
            {
                if (!_lastPeakSample.HasValue)
                {
                    _lastPeakSample = peakSample;
                    return;
                }

                double ppMs =
                    (peakSample - _lastPeakSample.Value) *
                    _samplePeriodMs;

                _lastPeakSample = peakSample;

                if (!IsValidPeakToPeak(ppMs))
                {
                    return;
                }

                LatestPeakToPeakMs = ppMs;
                _ppIntervalsMs.Enqueue(ppMs);

                while (_ppIntervalsMs.Count > MaximumIntervalCount)
                {
                    _ppIntervalsMs.Dequeue();
                }

                CurrentPRV = CalculatePRV(_ppIntervalsMs);
                CurrentMeanPP = _ppIntervalsMs.Average();
                CurrentHeartRate =
                    CalculateHeartRate(_ppIntervalsMs);
            }
        }

        private bool IsValidPeakToPeak(double ppMs)
        {
            if (ppMs < 400.0 || ppMs > 1500.0)
            {
                return false;
            }

            if (_ppIntervalsMs.Count >= 5)
            {
                List<double> sortedIntervals =
                    _ppIntervalsMs
                        .TakeLast(5)
                        .OrderBy(interval => interval)
                        .ToList();

                double median =
                    sortedIntervals[sortedIntervals.Count / 2];

                double relativeDifference =
                    Math.Abs(ppMs - median) / median;

                if (relativeDifference > 0.30)
                {
                    return false;
                }
            }

            return true;
        }

        public static double CalculatePRV(
            IEnumerable<double> ppIntervals)
        {
            List<double> intervals = ppIntervals.ToList();

            if (intervals.Count < 2)
            {
                return 0.0;
            }

            double sumSquaredDifferences = 0.0;

            for (int i = 1; i < intervals.Count; i++)
            {
                double difference =
                    intervals[i] - intervals[i - 1];

                sumSquaredDifferences +=
                    difference * difference;
            }

            return Math.Sqrt(
                sumSquaredDifferences /
                (intervals.Count - 1));
        }

        public static double CalculateHeartRate(
            IEnumerable<double> ppIntervalsMs)
        {
            List<double> validIntervals =
                ppIntervalsMs
                    .Where(interval => interval > 0)
                    .ToList();

            if (validIntervals.Count == 0)
            {
                return 0.0;
            }

            double meanPpIntervalMs =
                validIntervals.Average();

            return 60000.0 / meanPpIntervalMs;
        }
    }
}