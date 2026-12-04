using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BusinessLogic
{
    public class AlarmController
    {
        public enum AlarmPriority { None, Low, Medium }
        private enum AlarmState { WaitingForReference, Monitoring, AlarmActive, Snoozed }

        private const double RmssdThresholdFactor = 0.60;
        private const double RmssdRecoveryFactor = 1.15;
        private const double HeartRateAlarmFactor = 1.20;
        private const double HeartRateRecoveryFactor = 1.15;
        private const double SampleRateHz = 200.0;
        private const double AlarmDelaySeconds = 30.0;

        private readonly object _lock = new();
        private readonly List<IAlarm> _alarms;
        private readonly long _requiredDeviationSamples;

        private AlarmState _state = AlarmState.WaitingForReference;
        private long? _prvDeviationStartSample;
        private long? _heartRateDeviationStartSample;

        private double _baselineRmssd;
        private double _baselineHeartRate;
        private double _currentPrv;
        private double _currentHeartRate;

        public event Action<IAlarm>? AlarmTriggered;

        public AlarmPriority CurrentPriority { get; private set; } = AlarmPriority.None;
        public bool IsSnoozed => _state == AlarmState.Snoozed;

        private double RmssdThreshold => _baselineRmssd * RmssdThresholdFactor;
        private double RmssdRecoveryThreshold => RmssdThreshold * RmssdRecoveryFactor;
        private double HeartRateThreshold => _baselineHeartRate * HeartRateAlarmFactor;
        private double HeartRateRecoveryThreshold => _baselineHeartRate * HeartRateRecoveryFactor;
        private bool IsPrvThresholdExceeded => _currentPrv > 0 && _currentPrv < RmssdThreshold;
        private bool IsHeartRateThresholdExceeded => _currentHeartRate > 0 && _currentHeartRate >= HeartRateThreshold;

        public AlarmController() : this(new IAlarm[] { new AuditiveAlarm(), new VisualAlarm() })
        {
        }

        public AlarmController(IEnumerable<IAlarm> alarms)
        {
            _requiredDeviationSamples = (long)(SampleRateHz * AlarmDelaySeconds);
            _alarms = alarms?.ToList() ?? new List<IAlarm>();
        }

        public void SetReferenceBaseline(double referenceRmssdMs, double referenceHeartRateBpm)
        {
            lock (_lock)
            {
                _baselineRmssd = referenceRmssdMs;
                _baselineHeartRate = referenceHeartRateBpm;

                if (_baselineRmssd > 0 && _baselineHeartRate > 0)
                {
                    _state = AlarmState.Monitoring;
                }
            }
        }

        public void Evaluate(long currentSample, double currentPrv, double currentHeartRate)
        {
            lock (_lock)
            {
                _currentPrv = currentPrv;
                _currentHeartRate = currentHeartRate;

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
                foreach (IAlarm alarm in _alarms)
                {
                    alarm.Stop();
                    AlarmTriggered?.Invoke(alarm);
                }

                ClearTimersAndPriority();
                _state = HasRecovered() ? AlarmState.Monitoring : AlarmState.Snoozed;
            }
        }

        private void EvaluateMonitoringState(long currentSample)
        {
            if (_currentPrv <= 0 || _currentHeartRate <= 0)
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

        private static long? UpdateTimer(long? startSample, long currentSample, bool isExceeded) =>
            isExceeded ? (startSample ?? currentSample) : null;

        private bool HasExceededForRequiredTime(long? deviationStartSample, long currentSample) =>
            deviationStartSample.HasValue && (currentSample - deviationStartSample.Value) >= _requiredDeviationSamples;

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

        private bool HasRecovered() =>
            _currentPrv > 0 &&
            _currentPrv >= RmssdRecoveryThreshold &&
            _currentHeartRate > 0 &&
            _currentHeartRate <= HeartRateRecoveryThreshold;

        private void ClearTimersAndPriority()
        {
            _prvDeviationStartSample = null;
            _heartRateDeviationStartSample = null;
            CurrentPriority = AlarmPriority.None;
        }

        private void TriggerAlarm()
        {
            Debug.WriteLine($"[ALARM UDLØST] Priority={CurrentPriority} | PRV={_currentPrv:F1} | Puls={_currentHeartRate:F1}");

            foreach (IAlarm alarm in _alarms)
            {
                alarm.Send(CurrentPriority);
                AlarmTriggered?.Invoke(alarm);
            }
        }
    }
}