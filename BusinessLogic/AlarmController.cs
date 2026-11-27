using System;
using System.Diagnostics;

namespace BusinessLogic
{
    public class AlarmController
    {
        public enum AlarmPriority
        {
            None,
            Low,
            Medium
        }

        private enum AlarmState
        {
            WaitingForReference,
            Monitoring,
            AlarmActive,
            Snoozed
        }

        private const double RmssdThresholdFactor = 0.60;
        private const double RmssdRecoveryFactor = 1.15;
        private const double HeartRateAlarmFactor = 1.20;
        private const double HeartRateRecoveryFactor = 1.15;
        private const double SampleRateHz = 200.0;
        private const double AlarmDelaySeconds = 1.0;

        private const int LowAlarmVolume = 90;
        private const int LowAlarmIntervalMs = 2000;
        private const int MediumAlarmVolume = 90;
        private const int MediumAlarmIntervalMs = 10000;

        private readonly object _lock = new();
        private readonly VisualAlarm _visualAlarm;
        private readonly long _requiredDeviationSamples;

        private AlarmState _state = AlarmState.WaitingForReference;
        private long? _prvDeviationStartSample;
        private long? _heartRateDeviationStartSample;

        public event Action<IAlarm>? AlarmTriggered;

        public AlarmPriority CurrentPriority { get; private set; } = AlarmPriority.None;
        public double BaselineRMSSD { get; private set; }
        public double BaselineHeartRate { get; private set; }
        public double CurrentPRV { get; private set; }
        public double CurrentHeartRate { get; private set; }

        public double RmssdThreshold => BaselineRMSSD * RmssdThresholdFactor;
        public double RmssdRecoveryThreshold => RmssdThreshold * RmssdRecoveryFactor;
        public double HeartRateThreshold => BaselineHeartRate * HeartRateAlarmFactor;
        public double HeartRateRecoveryThreshold => BaselineHeartRate * HeartRateRecoveryFactor;
        public bool IsSnoozed => _state == AlarmState.Snoozed;
        public bool IsPrvThresholdExceeded => CurrentPRV > 0 && CurrentPRV < RmssdThreshold;
        public bool IsHeartRateThresholdExceeded => CurrentHeartRate > 0 && CurrentHeartRate >= HeartRateThreshold;

        public AlarmController()
        {
            _requiredDeviationSamples = (long)(SampleRateHz * AlarmDelaySeconds);
            _visualAlarm = new VisualAlarm("Ingen aktiv alarm", 100);
        }

        public void SetReferenceBaseline(double referenceRmssdMs, double referenceHeartRateBpm)
        {
            lock (_lock)
            {
                BaselineRMSSD = referenceRmssdMs;
                BaselineHeartRate = referenceHeartRateBpm;

                if (BaselineRMSSD > 0 && BaselineHeartRate > 0)
                {
                    _state = AlarmState.Monitoring;
                }

                Debug.WriteLine(
                    $"[REFERENCE FÆRDIG] RMSSD: {BaselineRMSSD:F1} ms | " +
                    $"RMSSD-grænse: {RmssdThreshold:F1} ms | " +
                    $"Puls: {BaselineHeartRate:F1} BPM | " +
                    $"Pulsgrænse: {HeartRateThreshold:F1} BPM");
            }
        }

        public void Evaluate(long currentSample, double currentPrv, double currentHeartRate)
        {
            lock (_lock)
            {
                CurrentPRV = currentPrv;
                CurrentHeartRate = currentHeartRate;

                switch (_state)
                {
                    case AlarmState.WaitingForReference:
                        return;

                    case AlarmState.Monitoring:
                        EvaluateMonitoringState(currentSample);
                        break;

                    case AlarmState.AlarmActive:
                        EvaluateActiveAlarm(currentSample);
                        break;

                    case AlarmState.Snoozed:
                        if (HasRecovered())
                        {
                            ClearTimersAndPriority();
                            _state = AlarmState.Monitoring;
                        }
                        break;
                }
            }
        }

        public void ResetAlarm()
        {
            lock (_lock)
            {
                _visualAlarm.Stop();
                ClearTimersAndPriority();

                _state = HasRecovered() ? AlarmState.Monitoring : AlarmState.Snoozed;
            }
        }

        private void EvaluateMonitoringState(long currentSample)
        {
            if (CurrentPRV <= 0 || CurrentHeartRate <= 0)
            {
                return;
            }

            var (prvLongEnough, hrLongEnough) = EvaluateTimers(currentSample);
            CurrentPriority = DeterminePriority(prvLongEnough, hrLongEnough);

            if (CurrentPriority == AlarmPriority.None)
            {
                return;
            }

            _state = AlarmState.AlarmActive;
            TriggerAlarm();
        }

        private void EvaluateActiveAlarm(long currentSample)
        {
            var (prvLongEnough, hrLongEnough) = EvaluateTimers(currentSample);
            AlarmPriority newPriority = DeterminePriority(prvLongEnough, hrLongEnough);

            // Alarmen må kun opgraderes automatisk (ikke nedgraderes fra Medium til Low)
            if (newPriority > CurrentPriority)
            {
                CurrentPriority = newPriority;
                TriggerAlarm();
            }
        }

        private (bool prvLongEnough, bool hrLongEnough) EvaluateTimers(long currentSample)
        {
            _prvDeviationStartSample = UpdateTimer(_prvDeviationStartSample, currentSample, IsPrvThresholdExceeded);
            _heartRateDeviationStartSample = UpdateTimer(_heartRateDeviationStartSample, currentSample, IsHeartRateThresholdExceeded);

            return (
                HasExceededForRequiredTime(_prvDeviationStartSample, currentSample),
                HasExceededForRequiredTime(_heartRateDeviationStartSample, currentSample)
            );
        }

        private static long? UpdateTimer(long? startSample, long currentSample, bool isExceeded)
        {
            if (isExceeded)
            {
                if (startSample.HasValue)
                {
                    return startSample.Value;
                }
                else
                {
                    return currentSample;
                }
            }
            else
            {
                return null;
            }
        }

        private bool HasExceededForRequiredTime(long? deviationStartSample, long currentSample)
        {
            if (deviationStartSample.HasValue &&
                (currentSample - deviationStartSample.Value) >= _requiredDeviationSamples)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        private static AlarmPriority DeterminePriority(bool prvExceeded, bool heartRateExceeded)
        {
            if (prvExceeded && heartRateExceeded)
            {
                return AlarmPriority.Medium;
            }

            if (prvExceeded || heartRateExceeded)
            {
                return AlarmPriority.Low;
            }

            return AlarmPriority.None;
        }

        private bool HasRecovered()
        {
            if (CurrentPRV > 0 &&
                CurrentPRV >= RmssdRecoveryThreshold &&
                CurrentHeartRate > 0 &&
                CurrentHeartRate <= HeartRateRecoveryThreshold)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        private void ClearTimersAndPriority()
        {
            _prvDeviationStartSample = null;
            _heartRateDeviationStartSample = null;
            CurrentPriority = AlarmPriority.None;
        }

        private void TriggerAlarm()
        {
            string message;
            AuditiveAlarm auditiveAlarm;

            if (CurrentPriority == AlarmPriority.Medium)
            {
                message = "Både RMSSD og puls overskrider grænserne";
                auditiveAlarm = new AuditiveAlarm(message, MediumAlarmVolume, MediumAlarmIntervalMs);
            }
            else
            {
                message = IsPrvThresholdExceeded ? "RMSSD er under alarmgrænsen" : "Pulsen er over alarmgrænsen";
                auditiveAlarm = new AuditiveAlarm(message, LowAlarmVolume, LowAlarmIntervalMs);
            }

            auditiveAlarm.Send(CurrentPriority, message);
            _visualAlarm.Send(CurrentPriority, message);
            Debug.WriteLine(
    $"[ALARM UDLØST] Priority={CurrentPriority} | " +
    $"PRV={CurrentPRV:F1}/{RmssdThreshold:F1} (exceeded={IsPrvThresholdExceeded}) | " +
    $"Puls={CurrentHeartRate:F1}/{HeartRateThreshold:F1} (exceeded={IsHeartRateThresholdExceeded})");
            
            AlarmTriggered?.Invoke(auditiveAlarm);
            AlarmTriggered?.Invoke(_visualAlarm);
        }
    }
}