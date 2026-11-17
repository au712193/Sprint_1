using System;
using System.Collections.Generic;
using System.Text;
using DataAccess;

namespace BusinessLogic
{
    public class PeakDetector
    {
        private bool _hasFirstSample;
        private bool _wasRising;

        private long _prevSample;

        private double _filtered;
        private double _prevFiltered;

        private double _localMax;
        private double _localMin;

        private long _lastPeakSample = long.MinValue / 2;

        private readonly long _minimumPeakDistanceSamples;

        public PeakDetector(double sampleRateHz = 500)
        {
            // 350 ms mellem peaks
            _minimumPeakDistanceSamples =
                (long)(sampleRateHz * 0.35);
        }

        public long? FindPeak(long sample, double amplitude)
        {
            if (!_hasFirstSample)
            {
                _filtered = amplitude;
                _prevFiltered = amplitude;
                _localMax = amplitude;
                _localMin = amplitude;

                _prevSample = sample;
                _hasFirstSample = true;

                return null;
            }

            // Lavpasfilter
            _filtered = (0.05 * amplitude) + (0.95 * _filtered);

            // Adaptiv top/bund
            _localMax =
                _filtered >= _localMax
                    ? _filtered
                    : _localMax + (_filtered - _localMax) * 0.003;

            _localMin =
                _filtered <= _localMin
                    ? _filtered
                    : _localMin + (_filtered - _localMin) * 0.003;

            long? detectedPeakSample = null;

            if (_filtered >= _prevFiltered)
            {
                _wasRising = true;
            }
            else if (_filtered < _prevFiltered && _wasRising)
            {
                _wasRising = false;

                double range = _localMax - _localMin;
                double dynamicThreshold = _localMin + (range * 0.50);

                if (range > 0 &&
                    _prevFiltered >= dynamicThreshold &&
                    (_prevSample - _lastPeakSample) >= _minimumPeakDistanceSamples)
                {
                    detectedPeakSample = _prevSample;
                    _lastPeakSample = _prevSample;
                }
            }

            _prevSample = sample;
            _prevFiltered = _filtered;

            return detectedPeakSample;
        }
    }
}