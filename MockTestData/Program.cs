using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace MockEsp32Test
{
    internal class Program
    {
        static void Main()
        {
            const string csvPath = @"C:\Users\johan\Downloads\subject6_test_scenario.csv"; // <-- Ret sti
            const string host = "127.0.0.1";
            const int port = 2000;
            const double sampleRateHz = 200.0;                 // 200 Hz
            const double msPerSample = 1000.0 / sampleRateHz;  // 5.0 ms

            var rows = File.ReadLines(csvPath)
                .Skip(1)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => l.Split(','))
                .Select(c => (
                    Rmssd: double.Parse(c[0], CultureInfo.InvariantCulture),
                    MeanHr: double.Parse(c[3], CultureInfo.InvariantCulture),
                    Phase: c[4].Trim()
                ))
                .ToList();

            double[] signal = Build200HzSignal(rows, sampleRateHz);

            using var client = new TcpClient(host, port);
            using var writer = new StreamWriter(client.GetStream(), Encoding.UTF8) { AutoFlush = false };

            Console.WriteLine("Forbundet til MAUI (Stue 2 er nu Aktiv)...");
            var sw = Stopwatch.StartNew();
            string lastPhase = "";

            for (long sample = 0; sample < signal.Length; sample++)
            {
                int sec = Math.Min((int)(sample / sampleRateHz), rows.Count - 1);
                if (rows[sec].Phase != lastPhase)
                {
                    lastPhase = rows[sec].Phase;
                    Console.WriteLine($"[{sec,3}s] Fase: {lastPhase} (RMSSD={rows[sec].Rmssd:F1} ms)");
                }

                writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{sample},{signal[sample]:F2}"));
                if (sample % 10 == 0) writer.Flush();

                double targetMs = (sample + 1) * msPerSample;
                while (sw.Elapsed.TotalMilliseconds < targetMs)
                {
                    if (targetMs - sw.Elapsed.TotalMilliseconds > 2.0) Thread.Sleep(1);
                }
            }

            writer.Flush();
            Console.WriteLine("Mocktest færdig!");
        }

        private static double[] Build200HzSignal(List<(double Rmssd, double MeanHr, string Phase)> rows, double fs)
        {
            double periodMs = 1000.0 / fs; // 5 ms
            var peaks = new List<int>();
            int curSample = 100;
            bool toggle = false;

            for (int sec = 0; sec < rows.Count; sec++)
            {
                int endSample = (int)((sec + 1) * fs);
                double basePpMs = Math.Clamp(60000.0 / rows[sec].MeanHr, 450.0, 1300.0);
                double halfDiffMs = Math.Min(rows[sec].Rmssd / 2.0, basePpMs * 0.11);

                while (curSample < endSample)
                {
                    peaks.Add(curSample);
                    double ppMs = basePpMs + (toggle ? halfDiffMs : -halfDiffMs);
                    toggle = !toggle;
                    curSample += Math.Max((int)Math.Round(ppMs / periodMs), 80);
                }
            }

            double[] signal = new double[(int)(rows.Count * fs)];
            Array.Fill(signal, 1500.0);

            foreach (int p in peaks)
            {
                for (int i = Math.Max(0, p - 24); i <= Math.Min(signal.Length - 1, p + 24); i++)
                {
                    double d = (i - p) / 8.0;
                    signal[i] += 1500.0 * Math.Exp(-(d * d));
                }
            }
            return signal;
        }
    }
}