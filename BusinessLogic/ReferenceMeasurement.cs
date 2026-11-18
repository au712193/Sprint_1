using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    public class ReferenceMeasurement
    {
        private const double MinIntervalMs = 400.0;   // samme grænser som PRVAnalysis
        private const double MaxIntervalMs = 1500.0;

        private readonly long _warmupSamples;     // samples der ignoreres i starten
        private readonly long _durationSamples;   // samples der optages
        private readonly double _samplePeriodMs;  // tid mellem samples i ms

        private readonly List<long> _peakSamples = new();
        private long? _firstSample;

        public bool IsRecording { get; private set; }
        public bool IsCompleted { get; private set; }
        public double AveragePeakDistanceMs { get; private set; }

        // Kaldes når optagelsen er færdig - giver gennemsnitlig peak-afstand i ms
        public event Action<double>? ReferenceCompleted;

        public ReferenceMeasurement(
            double sampleRateHz = 200,
            double warmupSeconds = 5,
            double durationSeconds = 60)
        {
            _samplePeriodMs = 1000.0 / sampleRateHz;                       // 5 ms ved 200 Hz
            _warmupSamples = (long)(warmupSeconds * sampleRateHz);        // 1000 ved 200 Hz
            _durationSamples = (long)(durationSeconds * sampleRateHz);      // 12000 ved 200 Hz
        }

        public void Start()
        {
            _peakSamples.Clear();
            _firstSample = null;
            AveragePeakDistanceMs = 0;
            IsCompleted = false;
            IsRecording = true;
        }

        // Kaldes for HVER sample. peakSample er null, hvis der ikke blev fundet et peak.
        public void AddSample(long sample, long? peakSample)
        {
            if (!IsRecording) return;

            _firstSample ??= sample;   // første sample efter Start() er udgangspunktet

            long recordStart = _firstSample.Value + _warmupSamples;
            long recordEnd = recordStart + _durationSamples;

            // Gem kun peaks inden for optagevinduet - opvarmningen ignoreres
            if (peakSample.HasValue && peakSample.Value >= recordStart)
                _peakSamples.Add(peakSample.Value);

            if (sample >= recordEnd)
                Finish();
        }

        private void Finish()
        {
            IsRecording = false;
            AveragePeakDistanceMs = CalculateAverageDistanceMs();
            IsCompleted = true;
            ReferenceCompleted?.Invoke(AveragePeakDistanceMs);
        }

        private double CalculateAverageDistanceMs()
        {
            var intervals = new List<double>();

            for (int i = 1; i < _peakSamples.Count; i++)
            {
                double ms = (_peakSamples[i] - _peakSamples[i - 1]) * _samplePeriodMs;

                if (ms >= MinIntervalMs && ms <= MaxIntervalMs)   // smid urealistiske afstande væk
                    intervals.Add(ms);
            }

            return intervals.Count > 0 ? intervals.Average() : 0.0;
        }
    }
}
