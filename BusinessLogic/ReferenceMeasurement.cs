using System;
using System.Collections.Generic;

namespace BusinessLogic
{
    public class ReferenceMeasurement
    {
        private const double MinIntervalMs = 400.0;
        private const double MaxIntervalMs = 1500.0;
        private const double SampleRateHz = 200.0;

        private readonly long _warmupSamples;
        private readonly long _durationSamples;
        private readonly double _samplePeriodMs;
        private readonly List<long> _peakSamples = new();

        private long? _firstSample;

        public bool IsRecording { get; private set; }
        public bool IsCompleted { get; private set; }
        public double RmssdMs { get; private set; }
        public double HeartRateBpm { get; private set; }

        public event Action<double, double>? ReferenceCompleted;

        public ReferenceMeasurement(double warmupSeconds = 5, double durationSeconds = 60)
        {
            _samplePeriodMs = 1000.0 / SampleRateHz;
            _warmupSamples = (long)(warmupSeconds * SampleRateHz);
            _durationSamples = (long)(durationSeconds * SampleRateHz);
        }

        public void Start()
        {
            _peakSamples.Clear();
            _firstSample = null;
            RmssdMs = 0;
            HeartRateBpm = 0;
            IsCompleted = false;
            IsRecording = true;
        }

        public void AddSample(long sample, long? peakSample)
        {
            if (!IsRecording)
            {
                return;
            }

            if (_firstSample == null)
            {
                _firstSample = sample;
            }

            long recordStart = _firstSample.Value + _warmupSamples;
            long recordEnd = recordStart + _durationSamples;

            if (peakSample.HasValue && peakSample.Value >= recordStart)
            {
                _peakSamples.Add(peakSample.Value);
            }

            if (sample >= recordEnd)
            {
                Finish();
            }
        }

        private List<double> GetValidIntervalsMs()
        {
            var intervals = new List<double>();

            for (int i = 1; i < _peakSamples.Count; i++)
            {
                double ms = (_peakSamples[i] - _peakSamples[i - 1]) * _samplePeriodMs;

                if (ms >= MinIntervalMs && ms <= MaxIntervalMs)
                {
                    intervals.Add(ms);
                }
            }

            return intervals;
        }

        private void Finish()
        {
            IsRecording = false;

            List<double> validIntervals = GetValidIntervalsMs();

            RmssdMs = PRVAnalysis.CalculatePRV(validIntervals);
            HeartRateBpm = PRVAnalysis.CalculateHeartRate(validIntervals);
            IsCompleted = true;

            ReferenceCompleted?.Invoke(RmssdMs, HeartRateBpm);
        }
    }
}
