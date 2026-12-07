using System;

// A-K-Q-J-T-9-...-2 on both axes: pairs on the diagonal,
// suited above it, offsuit below it. Transcribed from the supplied OR 40–100BB charts.
// The letters encode each PDF's legend; white (.) is outside the opening range.
internal static class PreflopCharts
{
    private const string Button =
        "VRGYYYYYYYYYY" + "RVYYYYYLLFFFF" + "GYRYYYYFFFFFF" + "YYIRYYYFFFFFF" +
        "YFFFCYYFFFF.." + "IFFFFGYYFFF.." + "FF....GYYFF.." + "F......GYYFF." +
        "F.......GYYF." + "F........GYF." + "F.........GF." + "F..........G." + "F...........G";
    private const string Cutoff =
        "VRGYYYYBBTTTT" + "RVYYYYPPFF..." + "GYRYYYFF....." + "YFFRYYFF....." +
        "BFFFHYYF....." + "F....GYY....." + "F.....GYI...." + ".......GYF..." +
        "........CY..." + "F........CF.." + "F.........C.." + "F..........L." + "F...........L";
    private const string Hijack =
        "VRCYYYTFFTTTT" + "RVYYYFF......" + "CIRYYFF......" + "IFFBYFF......" +
        "FFFFGYF......" + "F....GIF....." + "......GC....." + ".......GC...." +
        "........CF..." + ".........LF.." + "..........L.." + "...........L." + "............L";
    private const string MiddlePosition =
        "VRGYYYFFFTTTT" + "BVYYFF......." + "GFRYFF......." + "FF.BYF......." +
        "F...GI......." + ".....GC......" + "......YL....." + ".......CL...." +
        "........C...." + ".........C..." + "..........L.." + "...........L." + "............L";
    private const string Utg =
        "VRGYYF...TTTF" + "RVYYF........" + "G.RCF........" + "F..RC........" +
        "....GL......." + ".....GF......" + "......C......" + ".......C....." +
        "............." + "............." + "............." + "............." + ".............";
    private const string Utg1 =
        "VRGYYFF..TTTF" + "RVYYF........" + "GFRCF........" + "F..RC........" +
        "....GL......." + ".....GF......" + "......CF....." + ".......C....." +
        "............." + "............." + "............." + "............." + ".............";
    private const string Utg2 =
        "VRGYYFFFFTTTF" + "RVYYF........" + "GFRCF........" + "F..RCF......." +
        "....GL......." + ".....GF......" + "......CF....." + ".......C....." +
        "........F...." + ".........F..." + "............." + "............." + ".............";

    private static readonly string[] FromButton = { Button, Cutoff, Hijack, MiddlePosition, Utg2, Utg1, Utg };
    internal static int PositionCount => FromButton.Length;

    internal static char HandAt(int position, CardData first, CardData second)
    {
        int high = 14 - Math.Max(first.cardNumber, second.cardNumber);
        int low = 14 - Math.Min(first.cardNumber, second.cardNumber);
        int index = first.cardShape == second.cardShape ? high * 13 + low : low * 13 + high;
        return FromButton[position][index];
    }

    internal static ActionType? AgainstThreeBet(int position, char cell, double depth, bool inPosition,
        bool againstButton, bool smallThreeBet)
    {
        switch (cell)
        {
            case '.':
            case 'F': return ActionType.Fold;
            case 'Y':
            case 'G': return ActionType.Call;
            case 'V': return ActionType.Raise;
            case 'R': return depth < (position >= 4 ? 40 : 50) ? ActionType.Raise : (ActionType?)null;
            case 'I':
                if (position == 0) return depth < 50 ? ActionType.Raise : ActionType.Fold;
                return inPosition ? ActionType.Call : ActionType.Fold;
            case 'L':
                if (position == 0) return inPosition ? ActionType.Raise : ActionType.Fold;
                if (position == 3)
                    return depth >= 50 && (inPosition || smallThreeBet) ? ActionType.Call : ActionType.Fold;
                return depth >= (inPosition ? 50 : position <= 2 ? 60 : double.PositiveInfinity)
                    ? ActionType.Call : ActionType.Fold;
            case 'C':
                if (position == 0) return depth < 40 ? ActionType.Raise : (ActionType?)null;
                return depth >= (inPosition ? 40 : position <= 2 ? 50 : double.PositiveInfinity)
                    ? ActionType.Call : ActionType.Fold;
            case 'T':
                if (position != 1 || againstButton) return ActionType.Raise;
                return inPosition ? ActionType.Call : ActionType.Fold;
            case 'B':
                if (position != 1) return depth < 40 ? ActionType.Raise : (ActionType?)null;
                if (inPosition) return ActionType.Call;
                return depth < 50 ? ActionType.Raise : ActionType.Fold;
            case 'P': return depth < 50 ? ActionType.Raise : ActionType.Fold;
            case 'H': return depth < 40 ? ActionType.Raise : (ActionType?)null;
            default: return null;
        }
    }
}

