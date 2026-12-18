using System;
using System.Text;

namespace KrCoop.Helpers
{
    /// <summary>
    /// Converts a decimal Philippine Peso amount into formal words (pesos and centavos).
    /// </summary>
    public static class AmountToWordsConverter
    {
        private static readonly string[] Ones =
        {
            "", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE",
            "TEN", "ELEVEN", "TWELVE", "THIRTEEN", "FOURTEEN", "FIFTEEN", "SIXTEEN",
            "SEVENTEEN", "EIGHTEEN", "NINETEEN"
        };

        private static readonly string[] Tens =
        {
            "", "", "TWENTY", "THIRTY", "FORTY", "FIFTY", "SIXTY", "SEVENTY", "EIGHTY", "NINETY"
        };

        public static string Convert(decimal amount)
        {
            if (amount < 0) return "ZERO PESOS ONLY";

            long whole = (long)Math.Floor(amount);
            int centavos = (int)Math.Round((amount - whole) * 100m, 0, MidpointRounding.AwayFromZero);
            if (centavos == 100)
            {
                whole += 1;
                centavos = 0;
            }

            string pesoWords = whole == 0 ? "ZERO" : WholeNumberToWords(whole);
            string pesoUnit = whole == 1 ? "PESO" : "PESOS";

            if (centavos > 0)
                return $"{pesoWords} {pesoUnit} AND {centavos:D2}/100 ONLY";

            return $"{pesoWords} {pesoUnit} ONLY";
        }

        private static string WholeNumberToWords(long number)
        {
            if (number == 0) return "";
            var sb = new StringBuilder();

            if (number >= 1_000_000_000)
            {
                sb.Append(WholeNumberToWords(number / 1_000_000_000)).Append(" BILLION ");
                number %= 1_000_000_000;
            }
            if (number >= 1_000_000)
            {
                sb.Append(WholeNumberToWords(number / 1_000_000)).Append(" MILLION ");
                number %= 1_000_000;
            }
            if (number >= 1_000)
            {
                sb.Append(WholeNumberToWords(number / 1_000)).Append(" THOUSAND ");
                number %= 1_000;
            }
            if (number >= 100)
            {
                sb.Append(Ones[number / 100]).Append(" HUNDRED ");
                number %= 100;
            }
            if (number > 0)
            {
                if (number < 20)
                    sb.Append(Ones[number]);
                else
                {
                    sb.Append(Tens[number / 10]);
                    if (number % 10 > 0)
                        sb.Append('-').Append(Ones[number % 10]);
                }
            }

            return sb.ToString().Trim();
        }
    }
}
