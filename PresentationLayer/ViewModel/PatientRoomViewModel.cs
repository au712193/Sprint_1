using BusinessLogic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using AlarmPriority = BusinessLogic.AlarmController.AlarmPriority;

namespace PresentationLayer.ViewModel
{
    public class PatientRoomViewModel : INotifyPropertyChanged
    {
        private string _patientName = "Ledig stue";
        private bool _isConnected;
        private string _connectionDetails = string.Empty;
        private double _currentPrv;
        private double _currentHeartRate;
        private bool _hasAlarm;
        private bool _isAcknowledged;
        private bool _isSnoozed;
        private bool _isBlinkOn = true;
        private CancellationTokenSource? _blinkCts;
        private AlarmPriority _alarmPriority = AlarmPriority.None;
        private double _referencePrv;
        private double _referenceHeartRate;
        private string _referenceCompletedMessage = string.Empty;
        private bool _showReferenceCompletedBanner;
        private int _bannerToken;

        public event Action? AlarmStopped;
        public event PropertyChangedEventHandler? PropertyChanged;

        public int RoomNumber { get; }
        public ICommand AlarmActionCommand { get; }

        public bool HasPatient => !string.IsNullOrWhiteSpace(PatientName) && PatientName != "Ledig stue";
        public bool HasReferenceValues => HasPatient && _referencePrv > 0 && _referenceHeartRate > 0;
        public string CurrentPrvText => HasPatient && CurrentPrv > 0 ? $"PRV: {CurrentPrv:F1} ms" : string.Empty;
        public string CurrentHeartRateText => HasPatient && CurrentHeartRate > 0 ? $"Puls: {CurrentHeartRate:F0} BPM" : string.Empty;
        public string ReferencePrvText => HasPatient && _referencePrv > 0 ? $"Ref. PRV: {_referencePrv:F1} ms" : string.Empty;
        public string ReferenceHeartRateText => HasPatient && _referenceHeartRate > 0 ? $"Ref. Puls: {_referenceHeartRate:F0} BPM" : string.Empty;
        public string ConnectionSymbol => IsConnected ? "●" : "✖";
        public Color ConnectionColor => IsConnected ? Color.FromArgb("#2C923D") : Color.FromArgb("#3F444C");
        public bool ShowActionButton => HasAlarm;
        public string ActionButtonText => IsAcknowledged ? "Stop alarm" : "Kvittér";

        public string ReferenceCompletedMessage
        {
            get => _referenceCompletedMessage;
            private set
            {
                if (_referenceCompletedMessage == value) return;
                _referenceCompletedMessage = value;
                OnPropertyChanged();
            }
        }

        public bool ShowReferenceCompletedBanner
        {
            get => _showReferenceCompletedBanner;
            private set
            {
                if (_showReferenceCompletedBanner == value) return;
                _showReferenceCompletedBanner = value;
                OnPropertyChanged();
            }
        }

        public string PatientName
        {
            get => _patientName;
            set
            {
                if (_patientName == value) return;
                _patientName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasPatient));
                OnPropertyChanged(nameof(HasReferenceValues));
                OnPropertyChanged(nameof(CurrentPrvText));
                OnPropertyChanged(nameof(CurrentHeartRateText));
                OnPropertyChanged(nameof(ReferencePrvText));
                OnPropertyChanged(nameof(ReferenceHeartRateText));
            }
        }

        public double CurrentPrv
        {
            get => _currentPrv;
            set
            {
                if (Math.Abs(_currentPrv - value) < 0.01) return;
                _currentPrv = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CurrentPrvText));
            }
        }

        public double CurrentHeartRate
        {
            get => _currentHeartRate;
            set
            {
                if (Math.Abs(_currentHeartRate - value) < 0.01) return;
                _currentHeartRate = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CurrentHeartRateText));
            }
        }

        public bool IsConnected
        {
            get => _isConnected;
            set
            {
                if (_isConnected == value) return;
                _isConnected = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ConnectionText));
                OnPropertyChanged(nameof(ConnectionSymbol));
                OnPropertyChanged(nameof(ConnectionColor));
            }
        }

        public string ConnectionDetails
        {
            get => _connectionDetails;
            set
            {
                if (_connectionDetails == value) return;
                _connectionDetails = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ConnectionText));
            }
        }

        public string ConnectionText => IsConnected
            ? "Aktiv"
            : (string.IsNullOrWhiteSpace(ConnectionDetails) ? "Inaktiv" : $"Inaktiv ({ConnectionDetails})");

        public AlarmPriority AlarmPriority
        {
            get => _alarmPriority;
            set
            {
                if (_alarmPriority == value) return;
                _alarmPriority = value;
                NotifyAlarmProperties();
            }
        }

        public bool HasAlarm
        {
            get => _hasAlarm;
            set
            {
                if (_hasAlarm == value) return;
                _hasAlarm = value;
                if (!_hasAlarm) _isAcknowledged = false;
                NotifyAlarmProperties();
            }
        }

        public bool IsAcknowledged
        {
            get => _isAcknowledged;
            set
            {
                if (_isAcknowledged == value) return;
                _isAcknowledged = value;
                NotifyAlarmProperties();
            }
        }

        public bool IsSnoozed
        {
            get => _isSnoozed;
            set
            {
                if (_isSnoozed == value) return;
                _isSnoozed = value;
                NotifyAlarmProperties();
            }
        }

        public string AlarmText
        {
            get
            {
                if (HasAlarm && AlarmPriority == AlarmPriority.Medium) return "MEDIUM ALARM";
                if (HasAlarm && AlarmPriority == AlarmPriority.Low) return "LOW ALARM";
                return IsSnoozed ? "Alarm sat på pause" : "Ingen alarm";
            }
        }

        public Color AlarmBackgroundColor
        {
            get
            {
                if (HasAlarm && AlarmPriority == AlarmPriority.Medium)
                    return Color.FromArgb(_isBlinkOn ? "#F5C400" : "#FDE68A");

                if (HasAlarm && AlarmPriority == AlarmPriority.Low)
                    return Color.FromArgb("#00A6B2"); // Konstant blå

                return Color.FromArgb(IsSnoozed ? "#E5B94F" : "#E5E7EB");
            }
        }

        public Color AlarmTextColor =>
            HasAlarm && AlarmPriority == AlarmPriority.Low ? Colors.White : Color.FromArgb("#202124");

        public string AcknowledgementText => !HasAlarm
            ? (IsSnoozed ? "Sat på pause" : "–")
            : (IsAcknowledged ? "✓ Ja" : "Nej");

        public Color AcknowledgementColor =>
            Color.FromArgb(HasAlarm && !IsAcknowledged ? "#B51F1F" : "#353A42");

        public Color ActionButtonColor
        {
            get
            {
                if (IsAcknowledged) return Color.FromArgb("#595B5E");
                if (AlarmPriority == AlarmPriority.Medium) return Color.FromArgb("#9A7600");
                if (AlarmPriority == AlarmPriority.Low) return Color.FromArgb("#007985");
                return Color.FromArgb("#595B5E");
            }
        }

        public Color RowBackgroundColor
        {
            get
            {
                if (HasAlarm && AlarmPriority == AlarmPriority.Medium)
                {
                    if (IsAcknowledged) return Color.FromArgb("#FFF5C2");
                    return Color.FromArgb(_isBlinkOn ? "#FFEA7A" : "#FFF9DB");
                }

                if (HasAlarm && AlarmPriority == AlarmPriority.Low)
                {
                    if (IsAcknowledged) return Color.FromArgb("#D7F2F4");
                    return Color.FromArgb("#B8E7EA"); // Konstant lyseblå
                }

                return IsSnoozed ? Color.FromArgb("#FFF9E6") : Colors.White;
            }
        }

        public PatientRoomViewModel(int roomNumber)
        {
            RoomNumber = roomNumber;
            AlarmActionCommand = new Command(HandleAlarmAction);
        }

        public void SetReferenceValues(double rmssdMs, double heartRateBpm)
        {
            _referencePrv = rmssdMs;
            _referenceHeartRate = heartRateBpm;

            OnPropertyChanged(nameof(ReferencePrvText));
            OnPropertyChanged(nameof(ReferenceHeartRateText));
            OnPropertyChanged(nameof(HasReferenceValues));

            _ = ShowCompletedMessageAsync();
        }

        private async Task ShowCompletedMessageAsync()
        {
            int currentToken = ++_bannerToken;
            ReferenceCompletedMessage = $"Referencemåling færdig — Ref. PRV: {_referencePrv:F1} ms · Ref. Puls: {_referenceHeartRate:F0} BPM";
            ShowReferenceCompletedBanner = true;

            await Task.Delay(3500);

            if (currentToken == _bannerToken)
            {
                ShowReferenceCompletedBanner = false;
            }
        }

        private void HandleAlarmAction()
        {
            if (!HasAlarm) return;

            if (!IsAcknowledged)
            {
                IsAcknowledged = true;
            }
            else
            {
                HasAlarm = false;
                IsAcknowledged = false;
                IsSnoozed = true;
                AlarmStopped?.Invoke();
            }
        }

        private void NotifyAlarmProperties()
        {
            OnPropertyChanged(nameof(HasAlarm));
            OnPropertyChanged(nameof(AlarmPriority));
            OnPropertyChanged(nameof(IsAcknowledged));
            OnPropertyChanged(nameof(IsSnoozed));
            OnPropertyChanged(nameof(AlarmText));
            OnPropertyChanged(nameof(AlarmBackgroundColor));
            OnPropertyChanged(nameof(AlarmTextColor));
            OnPropertyChanged(nameof(AcknowledgementText));
            OnPropertyChanged(nameof(AcknowledgementColor));
            OnPropertyChanged(nameof(ShowActionButton));
            OnPropertyChanged(nameof(ActionButtonText));
            OnPropertyChanged(nameof(ActionButtonColor));
            OnPropertyChanged(nameof(RowBackgroundColor));
            UpdateBlinkingState();
        }

        private void UpdateBlinkingState()
        {
            // Blink kun hvis det er en aktiv, ukvitteret Medium alarm
            bool shouldBlink = HasAlarm && !IsAcknowledged && AlarmPriority == AlarmPriority.Medium;

            if (shouldBlink && _blinkCts == null)
            {
                _blinkCts = new CancellationTokenSource();
                _ = RunBlinkLoopAsync(_blinkCts.Token);
            }
            else if (!shouldBlink && _blinkCts != null)
            {
                _blinkCts.Cancel();
                _blinkCts.Dispose();
                _blinkCts = null;
                _isBlinkOn = true;
            }
        }

        private async Task RunBlinkLoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    _isBlinkOn = !_isBlinkOn;
                    OnPropertyChanged(nameof(AlarmBackgroundColor));
                    OnPropertyChanged(nameof(RowBackgroundColor));
                    await Task.Delay(500, token);
                }
            }
            catch (TaskCanceledException) { }
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}