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

        private readonly List<long> _peakSamples = new(); //Liste med Peaks i samples
        private long? _firstSample; 

        public bool IsRecording { get; private set; }
        public bool IsCompleted { get; private set; }
        public double RmssdMs { get; private set; }
        private const double SampleRateHz = 200;

        // Kaldes når optagelsen er færdig - giver reference-RMSSD i ms
        public double HeartRateBpm { get; private set; }
        public event Action<ReferenceResult>? ReferenceCompleted;

        public ReferenceMeasurement(
            double warmupSeconds = 5,
            double durationSeconds = 60)
        {
            _samplePeriodMs = 1000.0 / SampleRateHz;                      // 5 ms ved 200 Hz
            _warmupSamples = (long)(warmupSeconds * SampleRateHz);        // 1000 ved 200 Hz
            _durationSamples = (long)(durationSeconds * SampleRateHz);    // 12000 ved 200 Hz
        }

        public void Start()
        {
            _peakSamples.Clear(); //Clearer listen med Peaks.
            _firstSample = null; 
            RmssdMs = 0;
            HeartRateBpm = 0;
            IsCompleted = false;
            IsRecording = true;
        }

        // Kaldes for HVER sample. peakSample er null, hvis der ikke blev fundet et peak.
        public void AddSample(long sample, long? peakSample)
        {
            if (!IsRecording) //Hvis der ikke optages samples, retunerer den ingenting.
                return;

            if (_firstSample == null) //Hvis første sample ikke er sat endnu, sættes den nu.
                _firstSample = sample;

            long recordStart = _firstSample.Value + _warmupSamples; //recordStart begyndes efter warmup perioden.
            long recordEnd = recordStart + _durationSamples; //recordEnd sluttes når de 12000 samples (60 sek) er færdige. 

            if (peakSample.HasValue && peakSample.Value >= recordStart) // Gem peaks efter opvarmningsperioden
                _peakSamples.Add(peakSample.Value);

            if (sample >= recordEnd) // Stop målingen når tiden er gået
                Finish();
        }

        private void Finish()
        {
            IsRecording = false;

            List<double> validIntervals = GetValidIntervalsMs();

            RmssdMs = PRVAnalysis.CalculatePRV(validIntervals);
            HeartRateBpm = PRVAnalysis.CalculateHeartRate(validIntervals);

            IsCompleted = true;

            ReferenceResult result = new ReferenceResult
                {
                    RmssdMs = RmssdMs,
                    HeartRateBpm = HeartRateBpm
                };

            ReferenceCompleted?.Invoke(result);
        }

        private List<double> GetValidIntervalsMs()
        {
            var intervals = new List<double>(); //Opretter tom liste til at gemme intervallerne

            for (int i = 1; i < _peakSamples.Count; i++) //For hvert peaksample skal dette loop køres.  
            {
                double ms = (_peakSamples[i] - _peakSamples[i - 1]) * _samplePeriodMs; //

                if (ms >= MinIntervalMs && ms <= MaxIntervalMs)   //Smider urealistiske afstande væk
                    intervals.Add(ms); //Tilføjer peak to peak værdierne til listen. 
            }

            return intervals; //Retunerer listen intervals. 
        }
    }
}
