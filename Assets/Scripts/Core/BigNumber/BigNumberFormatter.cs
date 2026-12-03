using System;
using System.Globalization;
using System.Text;

namespace BerserkIdle.Core
{
    public static class BigNumberFormatter
    {
        private static readonly string[] SmallSuffixes = { "", "K", "M", "B", "T" };
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        /// <summary>
        /// Formats a BigDouble into idle game notation (e.g. 1.25M, 345.67AA).
        /// </summary>
        public static string Format(BigDouble value, int decimals = 2)
        {
            if (value.IsZero)
            {
                return "0";
            }

            bool isNegative = value.IsNegative;
            double m = Math.Abs(value.Mantissa);
            long e = value.Exponent;

            // Numbers under 1,000
            if (e < 3)
            {
                double raw = m * Math.Pow(10.0, e);
                if (isNegative) raw = -raw;

                // If whole number, format without decimals
                if (Math.Abs(raw - Math.Round(raw)) < 0.0001)
                {
                    return raw.ToString("F0", Culture);
                }
                return raw.ToString($"F{decimals}", Culture);
            }

            // Exponent determines suffix group
            long group = e / 3;
            int rem = (int)(e % 3);

            // Rescale mantissa to 1.0 - 999.99
            double displayValue = m * Math.Pow(10.0, rem);
            if (isNegative) displayValue = -displayValue;

            string suffix = GetSuffix(group);
            string numberStr = displayValue.ToString($"F{decimals}", Culture);

            return $"{numberStr} {suffix}";
        }

        public static string Format(BigDouble value, string customFormat)
        {
            if (int.TryParse(customFormat, out int dec))
            {
                return Format(value, dec);
            }
            return Format(value);
        }

        private static string GetSuffix(long group)
        {
            if (group < SmallSuffixes.Length)
            {
                return SmallSuffixes[group];
            }

            // Group 5 is 10^15 ("AA")
            long alphaIndex = group - 5;

            // 2-letter combos: AA to ZZ (26 * 26 = 676 tiers, up to 10^2040)
            if (alphaIndex < 26 * 26)
            {
                char first = (char)('A' + (alphaIndex / 26));
                char second = (char)('A' + (alphaIndex % 26));
                return $"{first}{second}";
            }

            // 3-letter combos: AAA to ZZZ (up to 10^52650)
            alphaIndex -= 26 * 26;
            if (alphaIndex < 26 * 26 * 26)
            {
                char first = (char)('A' + (alphaIndex / (26 * 26)));
                char second = (char)('A' + ((alphaIndex / 26) % 26));
                char third = (char)('A' + (alphaIndex % 26));
                return $"{first}{second}{third}";
            }

            // Fallback for astronomical scale
            return $"e{group * 3}";
        }
    }
}
