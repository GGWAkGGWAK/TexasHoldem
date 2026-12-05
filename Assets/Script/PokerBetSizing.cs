using System;
using System.Globalization;

internal static class PokerBetSizing
{
    private static readonly int[] BlindMultiples = { 2, 3, 4, 6 };
    private static readonly (int numerator, int denominator)[] PotFractions = { (1, 2), (1, 3), (2, 3), (1, 4) };
    internal const int PresetCount = 4;

    internal static (string label, int total) Preset(int index, bool preflop, int bigBlind, int pot, int toCall, int currentBet)
    {
        if (preflop)
        {
            int multiple = BlindMultiples[index];
            return ($"{multiple} BB", (int)Math.Min(int.MaxValue, (long)bigBlind * multiple));
        }

        var (numerator, denominator) = PotFractions[index];
        // Match the current wager first, then raise by the chosen fraction of that pot.
        long fraction = (((long)pot + toCall) * numerator + denominator / 2) / denominator;
        return ($"{numerator}/{denominator} POT", (int)Math.Min(int.MaxValue, currentBet + fraction));
    }

    internal static int SliderAmount(int min, int max, double fraction)
    {
        double normalized = Math.Max(0, Math.Min(1, fraction));
        return min + (int)Math.Round((max - (double)min) * normalized, MidpointRounding.AwayFromZero);
    }

    internal static float SliderPosition(int min, int max, int total)
        => max == min ? 0 : (float)((total - (double)min) / (max - (double)min));

    internal static string Format(int chips, int bigBlind, bool showBb, bool input = false)
    {
        if (!showBb || bigBlind <= 0)
            return chips.ToString(input ? "0" : "N0", CultureInfo.CurrentCulture);

        string value = ((decimal)chips / bigBlind).ToString(input ? "0.##########" : "0.##", CultureInfo.CurrentCulture);
        return input ? value : value + " BB";
    }

    internal static bool TryRead(string value, int bigBlind, bool showBb, int min, int max, out int total)
    {
        total = min;
        if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal amount))
            return false;

        decimal unit = showBb && bigBlind > 0 ? bigBlind : 1;
        // Clamp before multiplying to keep very large input from overflowing.
        amount = Math.Max(min / unit, Math.Min(max / unit, amount));
        total = (int)decimal.Round(amount * unit, 0, MidpointRounding.AwayFromZero);
        return true;
    }
}
