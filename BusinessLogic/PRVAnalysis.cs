using System;
using System.Collections.Generic;
using System.Linq;

namespace BusinessLogic
{
    public class PRVAnalysis
    {
        private readonly AuditiveAlarm _audioAlarm;
        private readonly VisualAlarm _visualAlarm;
        private readonly Queue<double> _ppIntervalsMs = new();
        private long? _lastPeakSample;

        public double Threshold { get; set; }
        public double LatestPeakToPeakMs { get; private set; }
        public double CurrentPRV { get; private set; }

        public PRVAnalysis(double threshold = 20.0)
        {
            Threshold = threshold;
            _audioAlarm = new AuditiveAlarm("PRV under tærskelværdi", 80, "alarm.wav");
            _visualAlarm = new VisualAlarm("PRV under tærskelværdi", 100);
        }

        // Beregner peak-to-peak (ms) ud fra to peaks og opdaterer PRV (RMSSD)
        public double AddPeak(long peakSample)
        {
            if (_lastPeakSample.HasValue)
            {
                // 500 Hz -> 2.0 ms pr. sample
                double ppMs = (peakSample - _lastPeakSample.Value) * 2.0;

                if (IsValidPeakToPeak(ppMs))
                {
                    LatestPeakToPeakMs = ppMs;
                    _ppIntervalsMs.Enqueue(ppMs);

                    // Glidende vindue på de seneste 30 hjerteslag
                    while (_ppIntervalsMs.Count > 30)
                        _ppIntervalsMs.Dequeue();

                    CurrentPRV = CalculatePRV(_ppIntervalsMs);
                }
            }

            _lastPeakSample = peakSample;
            return CurrentPRV;
        }

        private bool IsValidPeakToPeak(double ppMs)
        {
            // Fysiologisk pulsinterval (400 ms = 150 BPM til 1500 ms = 40 BPM)
            if (ppMs < 400.0 || ppMs > 1500.0) return false;

            // Frasorterer pludselige artefakt-spring (> 30 % ift. medianen af seneste slag)
            if (_ppIntervalsMs.Count >= 3)
            {
                var sorted = _ppIntervalsMs.TakeLast(5).OrderBy(x => x).ToList();
                double median = sorted[sorted.Count / 2];
                if (Math.Abs(ppMs - median) / median > 0.30) return false;
            }

            return true;
        }

        public double CalculatePRV(IEnumerable<double> ppIntervals)
        {
            var list = ppIntervals.ToList();
            if (list.Count < 2) return 0.0;

            double sumSquaredDiffs = 0.0;
            for (int i = 1; i < list.Count; i++)
            {
                double diff = list[i] - list[i - 1];
                sumSquaredDiffs += diff * diff;
            }

            return Math.Sqrt(sumSquaredDiffs / (list.Count - 1));
        }

        public void DetectDeviation(double prv)
        {
            if (prv < Threshold)
            {
                _audioAlarm.Send();
                _visualAlarm.Send();
            }
            else
            {
                _audioAlarm.IsActive = false;
                _visualAlarm.IsActive = false;
            }
        }
    }
}