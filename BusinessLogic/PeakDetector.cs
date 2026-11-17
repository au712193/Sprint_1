using System;
using System.Collections.Generic;
using System.Text;
using DataAccess;

namespace BusinessLogic
{
    public class PeakDetector
    {
        private long _prevTime;
        private double _prevVoltage;
        private bool _wasRising;
        private bool _hasFirstSample;

        public (long Time, double Voltage)? FindPeak(long time, double voltage)
        {
            if (!_hasFirstSample)
            {
                _prevTime = time;
                _prevVoltage = voltage;
                _hasFirstSample = true;
                return null;
            }

            (long Time, double Voltage)? detectedPeak = null;

            if (voltage > _prevVoltage)
            {
                _wasRising = true;
            }
            else if (voltage < _prevVoltage && _wasRising)
            {
                detectedPeak = (_prevTime, _prevVoltage);
                _wasRising = false;
            }

            _prevTime = time;
            _prevVoltage = voltage;

            return detectedPeak;
        }
    }
}