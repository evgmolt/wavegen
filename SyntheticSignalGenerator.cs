using System;
using System.Collections.Generic;
using System.Text;

namespace WaveGen
{
    public static class SyntheticSignalGenerator
    {
        public static void GenerateTestFile(string filePath, int durationSeconds = 5)
        {
            const int sampleRate = 125;
            const int soundMultiplier = 8; // Частота дискретизации звука: 125 * 8 = 1000 Гц
            int totalSamples = durationSeconds * sampleRate;

            var sb = new StringBuilder();
            var soundSb = new StringBuilder();
            var rnd = new Random(42);

            // 1. Шапка основного файла (метаданные пациента и замера)
            sb.AppendLine(DateTime.Now.ToString());
            sb.AppendLine("Length : \t" + totalSamples);
            sb.AppendLine("Sex : \tMale");
            sb.AppendLine("Age : \t44");
            sb.AppendLine("Height : \t180");
            sb.AppendLine("Weight : \t89");
            sb.AppendLine("ABP1 : \t128/78");
            sb.AppendLine("ABP2 : \t190/110");
            sb.AppendLine("ABP3 : \t115/69");
            sb.AppendLine("ABP4 : \t180/105");
            sb.AppendLine("Pulse : \t78");

            // Заголовок таблицы каналов основного файла (11 колонок)
            sb.AppendLine("Date/time\tECG1\tECG2\tReo 1\tReo 2\tSphigmo 1\tSphigmo 2\tSphigmo 3\tSphigmo 4\tPPG\tApex");

            const int rrPeriod = 100;
            const int armFootOffset = 18;
            const int legFootOffset = 33;

            for (int i = 0; i < totalSamples; i++)
            {
                long elapsedMicroseconds = i * 8;
                int phase = i % rrPeriod; // Позиция внутри текущего сердечного цикла (0..99)

                // 1. ЭКГ1: базовая линия ~233000 + комплекс QRS (R-пик на phase == 5) + зубец T (пик на phase == 34)
                int ecg1 = 233000 + rnd.Next(-150, 150);

                // Комплекс QRS (начало подъёма на phase == 3, R-пик на phase == 5, S-зубец на phase == 7)
                if (phase == 3) ecg1 -= 600;
                else if (phase == 4 || phase == 6) ecg1 += 7500;
                else if (phase == 5) ecg1 += 17500; // Пик ~250500
                else if (phase == 7) ecg1 -= 1200;

                // Зубец T: плавный подъём и спад в окне 18..50 отсчётов цикла (максимум на phase == 34)
                if (phase >= 18 && phase <= 50)
                {
                    double tWave = 3200.0 * Math.Exp(-Math.Pow((phase - 34.0) / 5.5, 2));
                    ecg1 += (int)tWave;
                }


                // 2. Сфигмограмма руки (Sphigmo 1 и Sphigmo 3): базовая линия ~190000, амплитуда ~8000
                double armWave = GeneratePulseWaveform(phase - armFootOffset, rrPeriod);
                int sphigmoArm1 = (int)(190000 + armWave * 8000 + rnd.Next(-40, 40));
                int sphigmoArm2 = (int)(250000 + armWave * 8000 + rnd.Next(-40, 40));

                // 3. Сфигмограмма ноги (Sphigmo 2 и Sphigmo 4): базовая линия ~0 и ~172000, амплитуда ~8500
                double legWave = GeneratePulseWaveform(phase - legFootOffset, rrPeriod);
                int sphigmoLeg1 = (int)(0 + legWave * 8500 + rnd.Next(-40, 40));
                int sphigmoLeg2 = (int)(172000 + legWave * 8500 + rnd.Next(-40, 40));

                // 4. Заглушки для неиспользуемых каналов (ECG2, Reo1, Reo2, PPG, Apex)
                int ecg2 = -156200 + rnd.Next(-100, 100);
                int reo1 = -1156290 + rnd.Next(-20, 20);
                int reo2 = 1386590 + rnd.Next(-20, 20);
                int ppg = -230400 + rnd.Next(-150, 150);
                int apex = -377500 + rnd.Next(-150, 150);

                sb.AppendLine(
                    $"{elapsedMicroseconds}\t{ecg1}\t{ecg2}\t{reo1}\t{reo2}\t" +
                    $"{sphigmoArm1}\t{sphigmoLeg1}\t{sphigmoArm2}\t{sphigmoLeg2}\t" +
                    $"{ppg}\t{apex}");

                // 5. Генерация 8 отсчётов звука с груди (ФКГ, 1000 Гц) для отдельного файла
                for (int j = 0; j < soundMultiplier; j++)
                {
                    int soundGlobalIdx = i * soundMultiplier + j;
                    int soundPhase = soundGlobalIdx % (rrPeriod * soundMultiplier); // 0..799
                    int pcgValue = GenerateChestPhonocardiogram(soundPhase, rnd);

                    soundSb.AppendLine($"{soundGlobalIdx}\t{pcgValue}");
                }
            }

            // Сохраняем основной файл
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);

            // Сохраняем звуковой файл рядом с основным: <имя_файла_без_расширения>sound.txt
            string dir = Path.GetDirectoryName(filePath) ?? string.Empty;
            string nameWithoutExt = Path.GetFileNameWithoutExtension(filePath);
            string soundFilePath = Path.Combine(dir, $"{nameWithoutExt}_sound.txt");

            File.WriteAllText(soundFilePath, soundSb.ToString(), Encoding.UTF8);
        }

        /// <summary>
        /// Моделирует сигнал фонокардиограммы (I и II тоны сердца) с микрофона на груди (1000 Гц).
        /// R-пик ЭКГ находится на soundPhase == 40.
        /// </summary>
        private static int GenerateChestPhonocardiogram(int soundPhase, Random rnd)
        {
            const double sampleRateSound = 1000.0;
            double signal = rnd.Next(-120, 120); // Базовый шум микрофона

            // I тон сердца (S1, «луб»): начинается через ~25 мс после R-пика (на 65-м отсчёте звука)
            int s1Start = 65;
            if (soundPhase >= s1Start && soundPhase < s1Start + 90)
            {
                double t = (soundPhase - s1Start) / sampleRateSound;
                double envelope = Math.Exp(-t * 45.0) * Math.Sin(Math.PI * (soundPhase - s1Start) / 90.0);
                signal += 18000.0 * envelope * Math.Sin(2.0 * Math.PI * 42.0 * t);
            }

            // II тон сердца (S2, «дуб»): захлопывание аортального клапана через ~320 мс после R-пика (на 360-м отсчёте звука)
            int s2Start = 360;
            if (soundPhase >= s2Start && soundPhase < s2Start + 65)
            {
                double t = (soundPhase - s2Start) / sampleRateSound;
                double envelope = Math.Exp(-t * 60.0) * Math.Sin(Math.PI * (soundPhase - s2Start) / 65.0);
                signal += 14000.0 * envelope * Math.Sin(2.0 * Math.PI * 68.0 * t);
            }

            return (int)Math.Clamp(signal, short.MinValue, short.MaxValue);
        }

        /// <summary>
        /// Формирует реалистичную форму пульсовой волны (крутой подъём + дикротическая волна).
        /// </summary>
        private static double GeneratePulseWaveform(int t, int period)
        {
            if (t < 0) t += period;

            // Систолический пик (максимум через ~14 отсчётов / 112 мс от начала подъёма)
            double systolic = 0;
            if (t >= 0 && t < 45)
            {
                double x = t / 14.0;
                systolic = x * Math.Exp(1.0 - x);
            }

            // Дикротический зубец на спаде (через ~32 отсчёта от начала волны)
            double dicrotic = 0.28 * Math.Exp(-Math.Pow((t - 32.0) / 7.0, 2));

            // Плавный диастолический спад к концу цикла
            double baselineDecay = 0.15 * Math.Exp(-t / 35.0);

            return Math.Max(0, systolic + dicrotic + baselineDecay - 0.05);
        }
    }
}
