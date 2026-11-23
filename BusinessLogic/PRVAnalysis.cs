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
            WaitingForReference, // Venter til ReferenceMeasurement (60 sek.) er færdig
            Monitoring,          // Overvågning mod tærskelværdier
            AlarmActive,         // Alarm er aktiv i MAUI
            Snoozed              // Snooze efter "Stop Alarm" indtil RMSSD er tilbage over tærsklen på: Threshold * 1.15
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

        public double Threshold { get; private set; } = 20.0;
        public double RecoveryThreshold => Threshold * 1.15; // 15 % over tærskelværdien
        public double BaselineRMSSD { get; private set; }
        public double LatestPeakToPeakMs { get; private set; }
        public double CurrentPRV { get; private set; }
        public double CurrentMeanPP { get; private set; }

        public const double SampleRateHz = 200;
        public bool IsAlarmTriggered => _state == AlarmState.AlarmActive;
        public bool IsSnoozed => _state == AlarmState.Snoozed;

        public PRVAnalysis()
        {
            _samplePeriodMs = 1000.0 / SampleRateHz; //Beregning af sampleperioden i MS.
            _requiredDeviationSamples = (long)(SampleRateHz * 30.0); //Beregner antal sampels der svarer til 30 sekunder. 200*30 = 6000 samples 

            _audioAlarm = new AuditiveAlarm("PRV under tærskelværdi", 80, "BEEP_AND_KICK_k10.wav"); //Alarm klasserne bliver vidst aldrig brugt rigtigt. #################################
            _visualAlarm = new VisualAlarm("PRV under tærskelværdi", 100); 
        }

        public void SetReferenceBaseline(double referenceRmssdMs) // Kaldes når ReferenceMeasurement er færdig og modtager den beregnede reference-RMSSD-værdi.
        {
            lock (_lock) //Sikre at kun en tråd kan køre metoden ad gangen. 
            {
                BaselineRMSSD = referenceRmssdMs; //Sætter referenceværdien fra ReferenceMeasurementKlassen.

                if (referenceRmssdMs > 0) //Hvis referenceværdien er større end 0, sættes tærskelværdien til 60% af referenceværdien. 
                {
                    Threshold = referenceRmssdMs * 0.60; //Dvs. der kommer en alarm ved 40 % fald under personens hvile-RMSSD
                }

                if (_state == AlarmState.WaitingForReference) //Hvis alarmens state er WaitingForReference ændres staten til AlarmState.Monitoring.
                {
                    _state = AlarmState.Monitoring;
                }
                //Besked til consollen og debuggeren.
                string msg = $"[BASELINE FÆRDIG] Hvile-RMSSD: {BaselineRMSSD:F1} ms | " + $"Normalområde (over alarmgrænse): >= {Threshold:F1} ms | " + $"Snooze-ophør (recovery): >= {RecoveryThreshold:F1} ms";
                Debug.WriteLine(msg);
                Console.WriteLine(msg); //Unødvendigt? #######################
            }
        }

        public double AddPeak(long peakSample) //Tilføj peak metode
        {
            lock (_lock) //Sikre at kun en tråd kan køre metoden ad gangen. 
            {
                if (_lastPeakSample.HasValue) //Hvis der er et forrigt peak. Tillades næste step. 
                {
                    double ppMs = (peakSample - _lastPeakSample.Value) * _samplePeriodMs; //Beregning af peak to peak-intervallet i Ms.  

                    if (IsValidPeakToPeak(ppMs)) //Hvis peak to peak-intervallet er validt køres fortsættes næste trin. 
                    {
                        LatestPeakToPeakMs = ppMs; //Her defineres det seneste peak to peak interval.  

                        _ppIntervalsMs.Enqueue(ppMs); //Her tilføjes peak to peak intervalet til kø-listen _ppIntervalsMs, som den seneste værdi. 

                        while (_ppIntervalsMs.Count > 30) //Hvis listen er over 30 intervaller skal listen afgive den ældste peak to peak værdi.
                        {
                            _ppIntervalsMs.Dequeue(); 
                        }

                        CurrentPRV = CalculatePRV(_ppIntervalsMs); //Her bliver PRV-værdien beregnet vha. calculatePRV-metoden, som kommer senere.
                        CurrentMeanPP = _ppIntervalsMs.Average(); //Her bliver det gennemsnitlige peak to peak interval for listen udregnet. Irrelevant for det endelige system.
                                                                  //Men bruges til at tjekke om værdierne er troværdige.
                        EvaluateAlarmState(peakSample); //Hvis første værdien er under tærsklen for en alarm gemmes PeakSample nummeret, så den kan tælle 30 sekunder frem og give en alarm, hvis intervallet stadig ligger under tærsklen.
                    }
                }

                _lastPeakSample = peakSample; //Hvis der ikke er et forrigt peak sættes den første peaksample til _lastPeakSample. 

                return CurrentPRV; //Retunerer den beregnede PRV.
            }
        }

        private void EvaluateAlarmState(long currentSample) //EvaluateAlarmState metode. Evaluerer hvilken alarm state systemet skal være i.
        {
            switch (_state) 
            {
                case AlarmState.Monitoring: //Case 1 Monitoring
                    if (CurrentPRV <= 0) break; //Hvis PRV er 0 eller under, monitorer systemet ikke.

                    if (CurrentPRV < Threshold) //Hvis PRV'en er under Tærsklen køres dette:
                    {
                        if (!_deviationStartSample.HasValue) //Hvis 1. afvigelses-sample ikke har nogen værdi, sættes currentSample-værdien til den. 
                        {
                            _deviationStartSample = currentSample;
                        }

                        if ((currentSample - _deviationStartSample.Value) >= _requiredDeviationSamples) // Udløs først alarm efter 30 sekunders sammenhængende afvigelse
                        {
                            _state = AlarmState.AlarmActive; //Sæt alarmstaten til aktiv.
                            TriggerAlarm(); //Udløs alarmerne

                            string msg = $"[ALARM UDLØST] Aktuel RMSSD: {CurrentPRV:F1} ms " + //Besked til consollen og debuggeren. ####### Ligegyldigt?
                                         $"(har ligget under tærskelværdien på {Threshold:F1} ms i 30 sek. | " +
                                         $"Baseline: {BaselineRMSSD:F1} ms)";
                            Debug.WriteLine(msg);
                            Console.WriteLine(msg);
                        }
                    }
                    else //Hvis ikke PRV'en er under Tærskelværdien sættes deviationStartSample til null. 
                    {
                        _deviationStartSample = null;
                    }
                    break;

                case AlarmState.AlarmActive:
                    // Venter på at personalet trykker "Kvittér" -> "Stop Alarm" i MAUI
                    break;

                case AlarmState.Snoozed:
                    // Bliver i snooze (med midlertidig besked på MAUI), indtil RMSSD når over +15 % af tærsklen
                    if (CurrentPRV >= RecoveryThreshold) //Hvis PRV'en er over recoveryThreshold igen, så ændres staten. 
                    {
                        _deviationStartSample = null; //DeviationStartSample sættes til null.
                        _state = AlarmState.Monitoring; //Alarmstaten sættes til monitoring igen.

                        string msg = $"[SNOOZE STOPPET -> NORMAL] Aktuel RMSSD: {CurrentPRV:F1} ms " + //Besked til consollen og debuggeren. ####### Ligegyldigt?
                                     $"(steget over recovery-grænsen på {RecoveryThreshold:F1} ms / +15 % over tærskel)";
                        Debug.WriteLine(msg);
                        Console.WriteLine(msg);
                    }
                    break;
            }
        }
        public void ResetAlarm() // Kaldes når personalet trykker "Stop Alarm" i MAUI
        {
            lock (_lock) //Sikre at kun en tråd kan køre metoden ad gangen. 
            {
                _audioAlarm.IsActive = false; //Alarmerne sættes til at være inaktive.
                _visualAlarm.IsActive = false;
                _deviationStartSample = null; //Sættes til null
                _audioAlarm.Stop(); //Stopper alarmerne
                _visualAlarm.Stop();//Stopper alarmerne

                if (CurrentPRV > 0 && CurrentPRV < RecoveryThreshold) // Hvis RMSSD er under +15 % grænsen, sættes alarmen til snooze-state
                {
                    _state = AlarmState.Snoozed;
                }
                else //Hvis ikke sættes den til monitoring igen.
                {
                    _state = AlarmState.Monitoring;
                }
            }
        }

        private bool IsValidPeakToPeak(double ppMs) //Tjekker om PeakToPeak-værdien giver mening.
        {
            if (ppMs < 400.0 || ppMs > 1500.0) //hvis personens puls er over 150BPM eller under 40BPM, siger vi at peak to peak-værdien er falsk. For at forhindre dobbelt Peaks. 
                return false;

            if (_ppIntervalsMs.Count >= 5) //Hvis der er 5 eller flere peak to peak værdier køres dette.
            {
                var sorted = _ppIntervalsMs //Tager de 5 seneste værdier. Sorterer dem fra lavest til højest. 
                    .TakeLast(5)
                    .OrderBy(x => x)
                    .ToList();

                double median = sorted[sorted.Count / 2]; //Tager medianen af tallene. 

                if (Math.Abs(ppMs - median) / median > 0.30) //Hvis ppMs værdien er 30% større eller mindre end medianen, retuneres false. Og ppMs værdien medtages ikke. 
                    return false;
            }

            return true; //Ellers retuneres en true ppMs intervallet er reelt. 
        }

        public static double CalculatePRV(IEnumerable<double> ppIntervals) //RMMSD beregningen.
        {
            var list = ppIntervals.ToList(); //Omdanner PP-intervallerne til en liste, så værdierne kan tilgås via indeks.

            if (list.Count < 2) //Hvis listen er under 2 værdier, skal den bare retunere 0. Da man ikke kan finde intervallet kun med et punkt.
                return 0.0;

            double sumSquaredDiffs = 0; //Definerer sumSquaredDiffs som bruges senere.

            for (int i = 1; i < list.Count; i++) //i starter med at være 1. Da den så tager List[1] som det første. Den kører loopet for alle ppIntervaller i listen. 
            {
                double diff = list[i] - list[i - 1]; //Tager forskellen mellem de to intervaller.  
                sumSquaredDiffs += diff * diff; //Finder forskellen opløftet i 2'nden
            }

            return Math.Sqrt(sumSquaredDiffs / (list.Count - 1)); //Kvadrerer summen af forskellen opløftet i 2'nden delt med antallet af pp-intervaller i listen - 1. 
        }

        public event Action<IAlarm>? AlarmTriggered; //Event der kan bruges til at sende alarmen til MAUI.
        public void TriggerAlarm() //Alarm aktivering. ##################### I tvivl om man burde lave en fælles alarm aktivering eller bare bruge Send() metoden.
        {
            _audioAlarm.Send();
            _visualAlarm.Send();

            AlarmTriggered?.Invoke(_audioAlarm);
            AlarmTriggered?.Invoke(_visualAlarm);
        }
    }
}