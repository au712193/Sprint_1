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
        private AlarmState _state = AlarmState.WaitingForReference;
        public AlarmPriority CurrentPriority { get; private set; } = AlarmPriority.None;
        private const double RmssdThresholdFactor = 0.60;
        private const double RmssdRecoveryFactor = 1.15;
        private const double HeartRateAlarmFactor = 1.20;
        private const double HeartRateRecoveryFactor = 1.15;
        private const double SampleRateHz = 200.0;
        private const double AlarmDelaySeconds = 30.0;
        private const int LowAlarmVolume = 70;
        private const int LowAlarmIntervalMs = 20000;
        private const int MediumAlarmVolume = 90;
        private const int MediumAlarmIntervalMs = 10000;
        private readonly object _lock = new();
        private readonly VisualAlarm _visualAlarm;
        private readonly long _requiredDeviationSamples;
        private long? _prvDeviationStartSample;
        private long? _heartRateDeviationStartSample;
        public double BaselineRMSSD { get; private set; }
        public double BaselineHeartRate { get; private set; }
        public double CurrentPRV { get; private set; }
        public double CurrentHeartRate { get; private set; }
        public double RmssdThreshold => BaselineRMSSD * RmssdThresholdFactor;
        public double RmssdRecoveryThreshold => RmssdThreshold * RmssdRecoveryFactor;
        public double HeartRateThreshold => BaselineHeartRate * HeartRateAlarmFactor;
        public double HeartRateRecoveryThreshold => BaselineHeartRate * HeartRateRecoveryFactor;
        public bool IsAlarmTriggered => _state == AlarmState.AlarmActive;
        public bool IsSnoozed => _state == AlarmState.Snoozed;
        public bool IsPrvThresholdExceeded => CurrentPRV > 0 && CurrentPRV < RmssdThreshold;
        public bool IsHeartRateThresholdExceeded => CurrentHeartRate > 0 && CurrentHeartRate >= HeartRateThreshold;

        public AlarmController()
        {
            _requiredDeviationSamples =
                (long)(SampleRateHz * AlarmDelaySeconds);

            _visualAlarm =
                new VisualAlarm(
                    "Ingen aktiv alarm",
                    100);
        }
        
        public void SetReferenceBaseline(double referenceRmssdMs, double referenceHeartRateBpm)
        {
            lock (_lock)
            {
                BaselineRMSSD = referenceRmssdMs;
                BaselineHeartRate = referenceHeartRateBpm;

                if (BaselineRMSSD > 0 &&
                    BaselineHeartRate > 0)
                {
                    _state = AlarmState.Monitoring;
                }

                Debug.WriteLine(
                    $"[REFERENCE FÆRDIG] " +
                    $"RMSSD: {BaselineRMSSD:F1} ms | " +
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
                        EvaluateSnoozedState();
                        break;
                }
            }
        }
        private void UpdateDeviationTimers(long currentSample, bool prvExceeded, bool heartRateExceeded)
        {
            // RMSSD-timer
            if (prvExceeded)
            {
                if (!_prvDeviationStartSample.HasValue)
                {
                    _prvDeviationStartSample = currentSample;
                }
            }
            else
            {
                // RMSSD er ikke længere under grænsen.
                // Tiden for RMSSD-afvigelsen nulstilles.
                _prvDeviationStartSample = null;
            }

            // Pulstimer
            if (heartRateExceeded)
            {
                if (!_heartRateDeviationStartSample.HasValue)
                {
                    _heartRateDeviationStartSample = currentSample;
                }
            }
            else
            {
                // Pulsen er ikke længere over grænsen.
                // Tiden for pulsafvigelsen nulstilles.
                _heartRateDeviationStartSample = null;
            }
        }
        private void EvaluateMonitoringState(long currentSample)
        {
            if (CurrentPRV <= 0 ||
                CurrentHeartRate <= 0)
            {
                return;
            }

            bool prvExceeded =
                IsPrvThresholdExceeded;

            bool heartRateExceeded =
                IsHeartRateThresholdExceeded;

            // Opdaterer de to timere uafhængigt af hinanden.
            UpdateDeviationTimers(
                currentSample,
                prvExceeded,
                heartRateExceeded);

            bool prvExceededLongEnough =
                HasPrvExceededForRequiredTime(
                    currentSample);

            bool heartRateExceededLongEnough =
                HasHeartRateExceededForRequiredTime(
                    currentSample);

            CurrentPriority = DeterminePriority(
                prvExceededLongEnough,
                heartRateExceededLongEnough);

            // Ingen af parametrene har endnu overskredet
            // deres grænse i 30 sekunder.
            if (CurrentPriority == AlarmPriority.None)
            {
                return;
            }

            _state = AlarmState.AlarmActive;

            TriggerAlarm();
        }

        private bool HasPrvExceededForRequiredTime(long currentSample)
        {
            if (!_prvDeviationStartSample.HasValue)
            {
                return false;
            }

            long duration =
                currentSample -
                _prvDeviationStartSample.Value;

            return duration >= _requiredDeviationSamples;
        }

        private bool HasHeartRateExceededForRequiredTime(long currentSample)
        {
            if (!_heartRateDeviationStartSample.HasValue)
            {
                return false;
            }

            long duration =
                currentSample -
                _heartRateDeviationStartSample.Value;

            return duration >= _requiredDeviationSamples;
        }

        private void EvaluateActiveAlarm(long currentSample)
        {
            bool prvExceeded =
                IsPrvThresholdExceeded;

            bool heartRateExceeded =
                IsHeartRateThresholdExceeded;

            // Timerne skal fortsat opdateres,
            // selvom en Low-alarm allerede er aktiv.
            UpdateDeviationTimers(
                currentSample,
                prvExceeded,
                heartRateExceeded);

            bool prvExceededLongEnough =
                HasPrvExceededForRequiredTime(
                    currentSample);

            bool heartRateExceededLongEnough =
                HasHeartRateExceededForRequiredTime(
                    currentSample);

            AlarmPriority newPriority =
                DeterminePriority(
                    prvExceededLongEnough,
                    heartRateExceededLongEnough);

            // Alarmen må kun opgraderes automatisk.
            // Den nedgraderes ikke fra Medium til Low.
            if (newPriority > CurrentPriority)
            {
                CurrentPriority = newPriority;
                TriggerAlarm();
            }
        }

        private void EvaluateSnoozedState()
        {
            if (!HasRecovered())
            {
                return;
            }

            _prvDeviationStartSample = null;
            _heartRateDeviationStartSample = null;

            CurrentPriority = AlarmPriority.None;
            _state = AlarmState.Monitoring;
        }

        private AlarmPriority DeterminePriority(
            bool prvExceeded,
            bool heartRateExceeded)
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
            bool prvRecovered =
                CurrentPRV > 0 &&
                CurrentPRV >= RmssdRecoveryThreshold;

            bool heartRateRecovered =
                CurrentHeartRate > 0 &&
                CurrentHeartRate <=
                HeartRateRecoveryThreshold;

            return prvRecovered && heartRateRecovered;
        }

        public void ResetAlarm()
        {
            lock (_lock)
            {
                _visualAlarm.Stop();

                _prvDeviationStartSample = null;
                _heartRateDeviationStartSample = null;

                CurrentPriority = AlarmPriority.None;

                if (HasRecovered())
                {
                    _state = AlarmState.Monitoring;
                }
                else
                {
                    _state = AlarmState.Snoozed;
                }
            }
        }

        public event Action<IAlarm>? AlarmTriggered;
        private void TriggerAlarm()
        {
            string message;

            if (CurrentPriority == AlarmPriority.Medium)
            {
                message =
                    "Både RMSSD og puls overskrider grænserne";

                AuditiveAlarm auditiveAlarm =
                   new AuditiveAlarm(
                        message,
                        MediumAlarmVolume,
                        MediumAlarmIntervalMs);

                auditiveAlarm.Send(
                    CurrentPriority,
                    message);

                AlarmTriggered?.Invoke(
                    auditiveAlarm);
            }
            else
            {
                message =
                    IsPrvThresholdExceeded
                    ? "RMSSD er under alarmgrænsen"
                    : "Pulsen er over alarmgrænsen";

                AuditiveAlarm auditiveAlarm =
                    new AuditiveAlarm(
                        message,
                        LowAlarmVolume,
                        LowAlarmIntervalMs);

                auditiveAlarm.Send(
                    CurrentPriority,
                    message);

                AlarmTriggered?.Invoke(
                    auditiveAlarm);
            }

            _visualAlarm.Send(
                CurrentPriority,
                message);

            AlarmTriggered?.Invoke(
                _visualAlarm);
        }
    }
}