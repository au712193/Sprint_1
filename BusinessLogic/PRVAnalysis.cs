using System;
using System.Collections.Generic;
using System.Linq;

namespace BusinessLogic
{
    public class PRVAnalysis
    {
        private enum AlarmState
        {
            WaitingForReference, // Afventer at ReferenceMeasurement (60 sek.) er færdig
            Monitoring,          // Aktiv overvågning mod tærskelværdier
            AlarmActive,         // Alarm er aktiv i MAUI
            Snoozed              // Snooze efter "Stop Alarm" indtil RMSSD > Threshold * 1.15
        }

        private readonly AuditiveAlarm _audioAlarm;
        private readonly VisualAlarm _visualAlarm;

        private readonly Queue<double> _ppIntervalsMs = new();

        private readonly double _samplePeriodMs;

        private long? _lastPeakSample;

        public double Threshold { get; set; }
        public double RecoveryThreshold => Threshold * 1.15; // 15 % over tærskelværdien
        public double LatestPeakToPeakMs { get; private set; }

        public double CurrentPRV { get; private set; }

        public PRVAnalysis(double sampleRateHz, double threshold = 20.0)
        {
            _samplePeriodMs = 1000.0 / sampleRateHz;
            _requiredDeviationSamples = (long)(sampleRateHz * 30.0); // 30 sek. vedvarende afvigelse før alarm
            
            Threshold = threshold;

            _audioAlarm = new AuditiveAlarm("PRV under tærskelværdi", 80, "alarm.wav");
            _visualAlarm = new VisualAlarm("PRV under tærskelværdi", 100);
        }
        // Kaldes når ReferenceMeasurement er færdig med sine 60 sekunder
        public void SetReferenceBaseline(double averagePeakDistanceMs)
        {
            lock (_lock)
            {
                BaselineMeanPP = averagePeakDistanceMs;
                MeanPPThreshold = averagePeakDistanceMs > 0 ? averagePeakDistanceMs * 0.88 : 0;

                if (CurrentPRV > 0)
                {
                    Threshold = CurrentPRV * 0.60;
                }

                if (_state == AlarmState.WaitingForReference)
                {
                    _state = AlarmState.Monitoring;
                }
            }
        }
        public double AddPeak(long peakSample)
        {
            if (_lastPeakSample.HasValue)
            {
                double ppMs =
                    (peakSample - _lastPeakSample.Value)
                    * _samplePeriodMs;

                if (IsValidPeakToPeak(ppMs))
                {
                    LatestPeakToPeakMs = ppMs;

                    _ppIntervalsMs.Enqueue(ppMs);

                    while (_ppIntervalsMs.Count > 30)
                    {
                        _ppIntervalsMs.Dequeue();
                    }

                    CurrentPRV = CalculatePRV(_ppIntervalsMs);
                    CurrentMeanPP = _ppIntervalsMs.Average();

                    if (isReferenceCompleted)
                    {
                        if (_state == AlarmState.WaitingForReference)
                        {
                            _state = AlarmState.Monitoring;
                        }

                        EvaluateAlarmState(peakSample);
                    }
                }
            }

            _lastPeakSample = peakSample;

            return CurrentPRV;
        }
        private void EvaluateAlarmState(long currentSample)
        {
            switch (_state)
            {
                case AlarmState.Monitoring:
                    if (CurrentPRV <= 0) break;

                    bool prvLow = CurrentPRV < Threshold;
                    bool pulseElevated = MeanPPThreshold <= 0 || CurrentMeanPP < MeanPPThreshold;

                    if (prvLow && pulseElevated)
                    {
                        _deviationStartSample ??= currentSample;

                        // Udløs først alarm efter 30 sekunders sammenhængende afvigelse
                        if ((currentSample - _deviationStartSample.Value) >= _requiredDeviationSamples)
                        {
                            _state = AlarmState.AlarmActive;
                            _audioAlarm.Send();
                            _visualAlarm.Send();
                        }
                    }
                    else
                    {
                        _deviationStartSample = null;
                    }
                    break;

                case AlarmState.AlarmActive:
                    // Venter på at personalet trykker "Kvittér" -> "Stop Alarm" i MAUI
                    break;

                case AlarmState.Snoozed:
                    // Bliver i snooze (med midlertidig besked på MAUI), indtil RMSSD når over +15 % af tærsklen
                    if (CurrentPRV >= RecoveryThreshold)
                    {
                        _deviationStartSample = null;
                        _state = AlarmState.Monitoring;
                    }
                    break;
            }
        }

        // Kaldes når personalet trykker "Stop Alarm" i MAUI
        public void ResetAlarm()
        {
            lock (_lock)
            {
                _audioAlarm.IsActive = false;
                _visualAlarm.IsActive = false;
                _deviationStartSample = null;

                // Hvis RMSSD stadig er under +15 % grænsen, sættes alarmen i snooze
                _state = (CurrentPRV > 0 && CurrentPRV < RecoveryThreshold)
                    ? AlarmState.Snoozed
                    : AlarmState.Monitoring;
            }
        }

        private bool IsValidPeakToPeak(double ppMs)
        {
            if (ppMs < 400.0 || ppMs > 1500.0)
                return false;

            if (_ppIntervalsMs.Count >= 3)
            {
                var sorted =
                    _ppIntervalsMs
                        .TakeLast(5)
                        .OrderBy(x => x)
                        .ToList();

                double median =
                    sorted[sorted.Count / 2];

                if (Math.Abs(ppMs - median) / median > 0.30)
                    return false;
            }

            return true;
        }

        public static double CalculatePRV(IEnumerable<double> ppIntervals)
        {
            var list = ppIntervals.ToList();

            if (list.Count < 2)
                return 0.0;

            double sumSquaredDiffs = 0;

            for (int i = 1; i < list.Count; i++)
            {
                double diff =
                    list[i] - list[i - 1];

                sumSquaredDiffs += diff * diff;
            }

            return Math.Sqrt(
                sumSquaredDiffs /
                (list.Count - 1));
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