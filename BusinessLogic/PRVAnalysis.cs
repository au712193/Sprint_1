using System;
using System.Collections.Generic;
using System.Diagnostics;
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

        private readonly object _lock = new();
        private readonly AuditiveAlarm _audioAlarm;
        private readonly VisualAlarm _visualAlarm;

        private readonly Queue<double> _ppIntervalsMs = new();
        private readonly double _samplePeriodMs;
        private readonly long _requiredDeviationSamples;

        private AlarmState _state = AlarmState.WaitingForReference;
        private long? _lastPeakSample;
        private long? _deviationStartSample;

        public double Threshold { get; set; }
        public double RecoveryThreshold => Threshold * 1.15; // 15 % over tærskelværdien
        public double BaselineRMSSD { get; private set; }
        public double LatestPeakToPeakMs { get; private set; }
        public double CurrentPRV { get; private set; }
        public double CurrentMeanPP { get; private set; }

        public bool IsAlarmTriggered => _state == AlarmState.AlarmActive;
        public bool IsSnoozed => _state == AlarmState.Snoozed;

        public PRVAnalysis(double sampleRateHz, double threshold = 20.0)
        {
            _samplePeriodMs = 1000.0 / sampleRateHz;
            _requiredDeviationSamples = (long)(sampleRateHz * 30.0); // 30 sek. vedvarende afvigelse før alarm

            Threshold = threshold;

            _audioAlarm = new AuditiveAlarm("PRV under tærskelværdi", 80, "alarm.wav");
            _visualAlarm = new VisualAlarm("PRV under tærskelværdi", 100);
        }

        // Kaldes når ReferenceMeasurement er færdig med sine 60 sekunder og returnerer reference-RMSSD
        public void SetReferenceBaseline(double referenceRmssdMs)
        {
            lock (_lock)
            {
                BaselineRMSSD = referenceRmssdMs;

                if (referenceRmssdMs > 0)
                {
                    Threshold = referenceRmssdMs * 0.60; // Alarm ved 40 % fald under personens hvile-RMSSD
                }

                if (_state == AlarmState.WaitingForReference)
                {
                    _state = AlarmState.Monitoring;
                }

                string msg = $"[BASELINE FÆRDIG] Hvile-RMSSD: {BaselineRMSSD:F1} ms | " +
                             $"Normalområde (over alarmgrænse): >= {Threshold:F1} ms | " +
                             $"Snooze-ophør (recovery): >= {RecoveryThreshold:F1} ms";
                Debug.WriteLine(msg);
                Console.WriteLine(msg);
            }
        }

        public double AddPeak(long peakSample, bool isReferenceCompleted = true)
        {
            lock (_lock)
            {
                if (_lastPeakSample.HasValue)
                {
                    double ppMs = (peakSample - _lastPeakSample.Value) * _samplePeriodMs;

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
        }

        private void EvaluateAlarmState(long currentSample)
        {
            switch (_state)
            {
                case AlarmState.Monitoring:
                    if (CurrentPRV <= 0) break;

                    if (CurrentPRV < Threshold)
                    {
                        _deviationStartSample ??= currentSample;

                        // Udløs først alarm efter 30 sekunders sammenhængende afvigelse
                        if ((currentSample - _deviationStartSample.Value) >= _requiredDeviationSamples)
                        {
                            _state = AlarmState.AlarmActive;
                            _audioAlarm.Send();
                            _visualAlarm.Send();

                            string msg = $"[ALARM UDLØST] Aktuel RMSSD: {CurrentPRV:F1} ms " +
                                         $"(har ligget under tærskelværdien på {Threshold:F1} ms i 30 sek. | " +
                                         $"Baseline: {BaselineRMSSD:F1} ms)";
                            Debug.WriteLine(msg);
                            Console.WriteLine(msg);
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

                        string msg = $"[SNOOZE STOPPET -> NORMAL] Aktuel RMSSD: {CurrentPRV:F1} ms " +
                                     $"(steget over recovery-grænsen på {RecoveryThreshold:F1} ms / +15 % over tærskel)";
                        Debug.WriteLine(msg);
                        Console.WriteLine(msg);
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
                var sorted = _ppIntervalsMs
                    .TakeLast(5)
                    .OrderBy(x => x)
                    .ToList();

                double median = sorted[sorted.Count / 2];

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