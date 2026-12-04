using System;

namespace BusinessLogic
{
    public class PeakDetector
    {
        private const double SampleRateHz = 200.0;
        private readonly long _minimumPeakDistanceSamples;

        private bool _hasFirstSample;
        private bool _wasRising;
        private long _prevSample;
        private double _prevAmplitude;
        private double _localMax;
        private double _localMin;
        private long _lastPeakSample = -1000000;

        public PeakDetector()
        {
            _minimumPeakDistanceSamples = (long)(SampleRateHz * 0.35);
        }

        public long? FindPeak(long sample, double amplitude)
        {
            if (!_hasFirstSample)
            {
                _prevAmplitude = amplitude;
                _localMax = amplitude;
                _localMin = amplitude;
                _prevSample = sample;
                _hasFirstSample = true;
                return null;
            }

            if (amplitude >= _localMax)
            {
                _localMax = amplitude;
            }
            else
            {
                _localMax = _localMax + (amplitude - _localMax) * 0.003;
            }

            if (amplitude <= _localMin)
            {
                _localMin = amplitude;
            }
            else
            {
                _localMin = _localMin + (amplitude - _localMin) * 0.003;
            }

            long? detectedPeakSample = null;

            if (amplitude >= _prevAmplitude)
            {
                _wasRising = true;
            }
            else if (amplitude < _prevAmplitude && _wasRising)
            {
                _wasRising = false;

                double range = _localMax - _localMin;
                double dynamicThreshold = _localMin + (range * 0.50);

                if (range > 0 &&
                    _prevAmplitude >= dynamicThreshold &&
                    (_prevSample - _lastPeakSample) >= _minimumPeakDistanceSamples)
                {
                    detectedPeakSample = _prevSample;
                    _lastPeakSample = _prevSample;
                }
            }

            _prevSample = sample;
            _prevAmplitude = amplitude;

            return detectedPeakSample;
        }
    }
}