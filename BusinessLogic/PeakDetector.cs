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

        // Returnerer sample-indekset for et peak, når et pulsslag er detekteret
        public long? FindPeak(long sample, double amplitude)
        {
            if (!_hasFirstSample)
            {
                _filtered = _prevFiltered = _localMax = _localMin = amplitude;
                _prevSample = sample;
                _hasFirstSample = true;
                return null;
            }

            // 1. Udglatter hurtig ADC-støj uden at forsinke pulstoppen
            _filtered = (0.05 * amplitude) + (0.95 * _filtered);

            // 2. Følger signalets lokale top og bund (erstatter faste tærskelværdier)
            _localMax = _filtered >= _localMax ? _filtered : _localMax + (_filtered - _localMax) * 0.003;
            _localMin = _filtered <= _localMin ? _filtered : _localMin + (_filtered - _localMin) * 0.003;

            long? detectedPeakSample = null;

            // 3. Registrerer lokalt maksimum over midtpunktet af den lokale puls
            if (_filtered > _prevFiltered)
            {
                _wasRising = true;
            }
            else if (_filtered < _prevFiltered && _wasRising)
            {
                _wasRising = false;

                double range = _localMax - _localMin;
                double dynamicThreshold = _localMin + (range * 0.55);

                // Fysiologisk spærre: mindst 200 samples (400 ms ved 500 Hz) mellem to slag
                if (range > 0 && _prevFiltered >= dynamicThreshold && (_prevSample - _lastPeakSample) >= 200)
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