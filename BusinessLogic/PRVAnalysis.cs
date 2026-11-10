using System;
using System.Collections.Generic;
using System.Text;

namespace BusinessLogic
{
    namespace BusinessLogic
    {
        public class PRVAnalysis
        {
            private readonly AuditiveAlarm _audioAlarm;
            private readonly VisualAlarm _visualAlarm;

            public double Threshold { get; set; }

            public PRVAnalysis(double threshold)
            {
                Threshold = threshold;

                _audioAlarm = new AuditiveAlarm(
                    "PRV under tærskelværdi",
                    80,
                    "alarm.wav");

                _visualAlarm = new VisualAlarm(
                    "PRV under tærskelværdi",
                    100
                );
            }

            public double CalculatePRV(List<int> rrIntervals)
            {
                // midlertidig placeholder
                return 0;
            }

            public void DetectDeviation(double prv)
            {
                if (prv < Threshold)
                {
                    _audioAlarm.Send();
                    _visualAlarm.Send();
                }
            }
        }
    }
}
