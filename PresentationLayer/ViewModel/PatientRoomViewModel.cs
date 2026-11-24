using BusinessLogic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

using AlarmPriority =
    BusinessLogic.AlarmController.AlarmPriority;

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

        private AlarmPriority _alarmPriority =
            AlarmPriority.None;

        public event Action? AlarmStopped;

        public PatientRoomViewModel(int roomNumber)
        {
            RoomNumber = roomNumber;

            AlarmActionCommand =
                new Command(HandleAlarmAction);
        }

        public int RoomNumber { get; }

        public string PatientName
        {
            get => _patientName;

            set
            {
                if (_patientName == value)
                {
                    return;
                }

                _patientName = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(HasPatient));
                OnPropertyChanged(nameof(CurrentPrvText));
                OnPropertyChanged(nameof(CurrentHeartRateText));
            }
        }

        public bool HasPatient =>
            !string.IsNullOrWhiteSpace(PatientName) &&
            PatientName != "Ledig stue";

        // -------------------------------------------------
        // PRV
        // -------------------------------------------------

        public double CurrentPrv
        {
            get => _currentPrv;

            set
            {
                if (Math.Abs(_currentPrv - value) < 0.01)
                {
                    return;
                }

                _currentPrv = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(CurrentPrvText));
            }
        }

        public string CurrentPrvText =>
            HasPatient && CurrentPrv > 0
                ? $"PRV: {CurrentPrv:F1} ms"
                : string.Empty;

        // -------------------------------------------------
        // PULS
        // -------------------------------------------------

        public double CurrentHeartRate
        {
            get => _currentHeartRate;

            set
            {
                if (Math.Abs(_currentHeartRate - value) < 0.01)
                {
                    return;
                }

                _currentHeartRate = value;

                OnPropertyChanged();
                OnPropertyChanged(
                    nameof(CurrentHeartRateText));
            }
        }

        public string CurrentHeartRateText =>
            HasPatient && CurrentHeartRate > 0
                ? $"Puls: {CurrentHeartRate:F0} BPM"
                : string.Empty;

        // -------------------------------------------------
        // FORBINDELSE
        // -------------------------------------------------

        public bool IsConnected
        {
            get => _isConnected;

            set
            {
                if (_isConnected == value)
                {
                    return;
                }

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
                if (_connectionDetails == value)
                {
                    return;
                }

                _connectionDetails = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(ConnectionText));
            }
        }

        public string ConnectionText
        {
            get
            {
                if (IsConnected)
                {
                    return "Aktiv";
                }

                if (string.IsNullOrWhiteSpace(ConnectionDetails))
                {
                    return "Inaktiv";
                }

                return $"Inaktiv ({ConnectionDetails})";
            }
        }

        public string ConnectionSymbol =>
            IsConnected ? "●" : "✖";

        public Color ConnectionColor =>
            IsConnected
                ? Color.FromArgb("#2C923D")
                : Color.FromArgb("#3F444C");

        // -------------------------------------------------
        // ALARM
        // -------------------------------------------------

        public AlarmPriority AlarmPriority
        {
            get => _alarmPriority;

            set
            {
                if (_alarmPriority == value)
                {
                    return;
                }

                _alarmPriority = value;

                OnPropertyChanged();
                NotifyAlarmProperties();
            }
        }

        public bool HasAlarm
        {
            get => _hasAlarm;

            set
            {
                if (_hasAlarm == value)
                {
                    return;
                }

                _hasAlarm = value;

                if (!_hasAlarm)
                {
                    _isAcknowledged = false;
                }

                NotifyAlarmProperties();
            }
        }

        public bool IsAcknowledged
        {
            get => _isAcknowledged;

            set
            {
                if (_isAcknowledged == value)
                {
                    return;
                }

                _isAcknowledged = value;

                NotifyAlarmProperties();
            }
        }

        public bool IsSnoozed
        {
            get => _isSnoozed;

            set
            {
                if (_isSnoozed == value)
                {
                    return;
                }

                _isSnoozed = value;

                NotifyAlarmProperties();
            }
        }

        public string AlarmText
        {
            get
            {
                if (HasAlarm &&
                    AlarmPriority == AlarmPriority.Medium)
                {
                    return "MEDIUM ALARM";
                }

                if (HasAlarm &&
                    AlarmPriority == AlarmPriority.Low)
                {
                    return "LOW ALARM";
                }

                if (IsSnoozed)
                {
                    return "Alarm sat på pause";
                }

                return "Ingen alarm";
            }
        }

        public Color AlarmBackgroundColor
        {
            get
            {
                if (HasAlarm &&
                    AlarmPriority == AlarmPriority.Medium)
                {
                    // Medium priority: gul.
                    return Color.FromArgb("#F5C400");
                }

                if (HasAlarm &&
                    AlarmPriority == AlarmPriority.Low)
                {
                    // Low priority: cyan.
                    return Color.FromArgb("#00A6B2");
                }

                if (IsSnoozed)
                {
                    return Color.FromArgb("#E5B94F");
                }

                return Color.FromArgb("#E5E7EB");
            }
        }

        public Color AlarmTextColor
        {
            get
            {
                if (HasAlarm &&
                    AlarmPriority == AlarmPriority.Low)
                {
                    return Colors.White;
                }

                return Color.FromArgb("#202124");
            }
        }

        public string AcknowledgementText
        {
            get
            {
                if (!HasAlarm)
                {
                    return IsSnoozed
                        ? "Sat på pause"
                        : "–";
                }

                return IsAcknowledged
                    ? "✓ Ja"
                    : "Nej";
            }
        }

        public Color AcknowledgementColor =>
            HasAlarm && !IsAcknowledged
                ? Color.FromArgb("#B51F1F")
                : Color.FromArgb("#353A42");

        public bool ShowActionButton => HasAlarm;

        public string ActionButtonText =>
            IsAcknowledged
                ? "Stop alarm"
                : "Kvittér";

        public Color ActionButtonColor
        {
            get
            {
                if (IsAcknowledged)
                {
                    return Color.FromArgb("#595B5E");
                }

                if (AlarmPriority == AlarmPriority.Medium)
                {
                    return Color.FromArgb("#9A7600");
                }

                if (AlarmPriority == AlarmPriority.Low)
                {
                    return Color.FromArgb("#007985");
                }

                return Color.FromArgb("#595B5E");
            }
        }

        public Color RowBackgroundColor
        {
            get
            {
                if (HasAlarm &&
                    AlarmPriority == AlarmPriority.Medium)
                {
                    return IsAcknowledged
                        ? Color.FromArgb("#FFF5C2")
                        : Color.FromArgb("#FFEA7A");
                }

                if (HasAlarm &&
                    AlarmPriority == AlarmPriority.Low)
                {
                    return IsAcknowledged
                        ? Color.FromArgb("#D7F2F4")
                        : Color.FromArgb("#B8E7EA");
                }

                if (IsSnoozed)
                {
                    return Color.FromArgb("#FFF9E6");
                }

                return Colors.White;
            }
        }

        public ICommand AlarmActionCommand { get; }

        private void HandleAlarmAction()
        {
            if (!HasAlarm)
            {
                return;
            }

            if (!IsAcknowledged)
            {
                // Første tryk stopper kun alarmlyden.
                // Alarmen er stadig aktiv.
                IsAcknowledged = true;
            }
            else
            {
                // Andet tryk sender reset til BusinessLogic.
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
        }

        public event PropertyChangedEventHandler?
            PropertyChanged;

        protected void OnPropertyChanged(
            [CallerMemberName]
            string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }
}