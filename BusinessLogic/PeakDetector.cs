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
        private double _prevAmplitude;
        private double _localMax;
        private double _localMin;

        // Sættes langt tilbage så første peak altid accepteres. Sørger egentligt bare for at det allerførste peak ikke bliver sorteret væk.
        private long _lastPeakSample = -1000000;
        private const double SampleRateHz = 200;
        private readonly long _minimumPeakDistanceSamples;

        public PeakDetector()
        {
            // 350 ms mellem peaks
            _minimumPeakDistanceSamples =
                (long)(SampleRateHz * 0.35); //Dvs. den sikrer at der er 350 ms mellem hver peak. Meningen er, ikke at detektere doublet peaks. 350ms giver en puls på 170BPM.
        }

        public long? FindPeak(long sample, double amplitude) //omskriv navn
        {
            if (!_hasFirstSample)
            {
                _prevAmplitude = amplitude;

                _localMax = amplitude;
                _localMin = amplitude;

                _prevSample = sample;
                _hasFirstSample = true;

                return null;
            } //Tager den første værdi og gemmer den i variablerne prevAmplitude, localMax og min, samt prevSample. 

            // Adaptiv top/bund for at korrigere for, hvis amplituden i kurven springer op og ned. Kunne undlades, hvis signalet er helt stabilt f.eks. altid ligger mellem 1000 og 3000V
            if (amplitude >= _localMax) //Hvis amplituden er større eller lig med localMax. Sættes localMax til amplituden. 
            {
                _localMax = amplitude;
            }
            else //Ellers så sættes localMax til differensen mellem amplituden og LocalMax ganget med 0,003. Da den skal falde langsomt. 
            {
                _localMax = _localMax + (amplitude - _localMax) * 0.003;
            }

            if (amplitude <= _localMin) //Hvis amplituden er mindre eller lig med localMin. Sættes localMin til amplituden. 
            {
                _localMin = amplitude;
            }
            else //Ellers så sættes localMin til differenesen mellem amplituden og Localmin ganget med 0,003. Da den så skal stige langsomt. 
            {
                _localMin = _localMin + (amplitude - _localMin) * 0.003;
            }

            long? detectedPeakSample = null; //Indeholder ikke noget tal endnu

            if (amplitude >= _prevAmplitude) //Hvis amplituden stiger ift. den gamle amplitude sættes wasRising til true. 
            {
                _wasRising = true;
            }

            else if (amplitude < _prevAmplitude && _wasRising) //Hvis ikke amplituden stiger ift. den gamle amplitude, sættes wasRising til false.
            {
                _wasRising = false;

                double range = _localMax - _localMin; //Beregner amplitudens størrelse, ved at tage den laveste amplitude og dele den med den højeste amplitude. 
                double dynamicThreshold = _localMin + (range * 0.50); //Definerer en dynamiskthreshold, som ligger i midten af signalet. Dette kunnne også have været en bestemt værdi hele tiden. F.eks. 1000.

                if (range > 0 && //Hvis rangen er mindre end 0, findes der ikke et peak
                    _prevAmplitude >= dynamicThreshold && //Hvis den forrige amplitude ikke er større end vores threshold findes der ikke et peak.
                    (_prevSample - _lastPeakSample) >= _minimumPeakDistanceSamples) //Hvis det forrige sample ligger for tæt på den forrige PeakSampleVærdi, findes der ikke et peak. Altså der er ikke gået 350ms fra sidste peak.
                {
                    detectedPeakSample = _prevSample; //detectedPeakSample sættes til _prevSample værdien.
                    _lastPeakSample = _prevSample; //lastPeakSample sættes til 
                }
            }

            _prevSample = sample; //Det nye sample gøres til det gamle sample. 
            _prevAmplitude = amplitude; //Den nye amplitude gøres til den gamle amplitude.

            return detectedPeakSample; //Retunerer peak. 
        }
    }
}