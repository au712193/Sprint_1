using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace PresentationLayer.ViewModel
{
    public class PatientRoomViewModel : INotifyPropertyChanged
    {
        private string _patientName = "Ledig stue";
        private bool _isConnected;
        private string _connectionDetails = string.Empty;
        private double _currentPrv;
        private bool _hasAlarm;
        private bool _isAcknowledged;
        private bool _isSnoozed;

        public event Action? AlarmStopped;

        public PatientRoomViewModel(int roomNumber)
        {
            RoomNumber = roomNumber;
            AlarmActionCommand = new Command(HandleAlarmAction);
        }

        public int RoomNumber { get; }

        public string PatientName
        {
            get => _patientName;
            set
            {
                if (_patientName == value) return;
                _patientName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasPatient));
                OnPropertyChanged(nameof(CurrentPrvText));
            }
        }

        public bool HasPatient =>
            !string.IsNullOrWhiteSpace(PatientName) &&
            PatientName != "Ledig stue";

        public double CurrentPrv
        {
            get => _currentPrv;
            set
            {
                if (_currentPrv == value) return;
                _currentPrv = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CurrentPrvText));
            }
        }

        public string CurrentPrvText =>
            HasPatient && CurrentPrv > 0
                ? $"{CurrentPrv:F1} ms"
                : string.Empty;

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

        public string ConnectionText
        {
            get
            {
                if (IsConnected) return "Aktiv";
                return string.IsNullOrWhiteSpace(ConnectionDetails)
                    ? "Inaktiv"
                    : $"Inaktiv ({ConnectionDetails})";
            }
        }

        public string ConnectionSymbol => IsConnected ? "●" : "✖";

        public Color ConnectionColor =>
            IsConnected
                ? Color.FromArgb("#2C923D")
                : Color.FromArgb("#3F444C");

        public bool HasAlarm
        {
            get => _hasAlarm;
            set
            {
                if (_hasAlarm == value) return;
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
                if (HasAlarm) return "⚠ Alarm";
                if (IsSnoozed) return "⏳ Patient stadig i stresstilstand";
                return "Ingen alarm";
            }
        }

        public string AcknowledgementText
        {
            get
            {
                if (!HasAlarm) return IsSnoozed ? "Snoozet" : "–";
                return IsAcknowledged ? "✓ Ja" : "Nej";
            }
        }

        public Color AcknowledgementColor =>
            HasAlarm && !IsAcknowledged
                ? Color.FromArgb("#B51F1F")
                : Color.FromArgb("#353A42");

        public bool ShowActionButton => HasAlarm;

        public string ActionButtonText =>
            IsAcknowledged ? "Stop Alarm" : "Kvittér";

        public Color ActionButtonColor =>
            IsAcknowledged
                ? Color.FromArgb("#595B5E")
                : Color.FromArgb("#BE2525");

        public Color RowBackgroundColor
        {
            get
            {
                if (HasAlarm)
                {
                    return IsAcknowledged
                        ? Color.FromArgb("#F4DDDD")
                        : Color.FromArgb("#DD9898");
                }

                if (IsSnoozed)
                {
                    return Color.FromArgb("#FFF9E6"); // Svag gul baggrund mens patienten stadig er i stresstilstand
                }

                return Colors.White;
            }
        }

        public ICommand AlarmActionCommand { get; }

        private void HandleAlarmAction()
        {
            if (!HasAlarm) return;

            if (!IsAcknowledged)
            {
                IsAcknowledged = true; // Trin 1: Kvittér -> knap bliver til "Stop Alarm"
            }
            else
            {
                // Trin 2: Stop Alarm -> sætter snooze og viser midlertidig stress-besked
                HasAlarm = false;
                IsAcknowledged = false;
                IsSnoozed = true;
                AlarmStopped?.Invoke();
            }
        }

        private void NotifyAlarmProperties()
        {
            OnPropertyChanged(nameof(HasAlarm));
            OnPropertyChanged(nameof(IsAcknowledged));
            OnPropertyChanged(nameof(IsSnoozed));
            OnPropertyChanged(nameof(AlarmText));
            OnPropertyChanged(nameof(AcknowledgementText));
            OnPropertyChanged(nameof(AcknowledgementColor));
            OnPropertyChanged(nameof(ShowActionButton));
            OnPropertyChanged(nameof(ActionButtonText));
            OnPropertyChanged(nameof(ActionButtonColor));
            OnPropertyChanged(nameof(RowBackgroundColor));
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}