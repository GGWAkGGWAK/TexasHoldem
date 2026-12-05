using System;
using System.Globalization;
using System.Linq;
using System.Text;

public static class PokerAiBenchmark
{
    private const int StartingDepthBb = 100;

    public static Result Run(GameManager game, int pairCount, int seed)
    {
        if (pairCount < 2) throw new ArgumentOutOfRangeException(nameof(pairCount));
        if (game.bigBlind <= 0)
            throw new InvalidOperationException("The benchmark requires a positive big blind.");

        game.BuildSeatOrder();
        var players = game.seatOrder.Select(seat => seat.GetComponentInChildren<Player>())
            .Where(player => player != null).ToArray();
        if (players.Length != 2 || players.Any(player => player.playerChip <= 0))
            throw new InvalidOperationException("The benchmark requires exactly two funded seats.");

        var first = players[0].GetComponent<AIPlayer>();
        var second = players[1].GetComponent<AIPlayer>();
        if (first == null || second == null)
            throw new InvalidOperationException("Both benchmark seats must have AI players.");

        bool firstSetting = first.useActionRanges;
        bool secondSetting = second.useActionRanges;
        int firstStack = players[0].playerChip;
        int secondStack = players[1].playerChip;
        int benchmarkStack = checked(game.bigBlind * StartingDepthBb);
        try
        {
            players[0].playerChip = players[1].playerChip = benchmarkStack;
            first.useActionRanges = true;
            second.useActionRanges = false;
            var forward = game.SimulateHands(pairCount, seed, true);

            first.useActionRanges = false;
            second.useActionRanges = true;
            var swapped = game.SimulateHands(pairCount, seed, true);

            var result = new Result(pairCount, seed, forward[0]);
            double mean = 0;
            double sumSquaredDeviation = 0;
            for (int i = 0; i < pairCount; i++)
            {
                var a = forward[i];
                var b = swapped[i];
                if (a.deckSeed != b.deckSeed || a.strategySeed != b.strategySeed || a.buttonSeat != b.buttonSeat
                    || a.smallBlind != b.smallBlind || a.bigBlind != b.bigBlind
                    || a.seats[0].seat != b.seats[0].seat || a.seats[1].seat != b.seats[1].seat
                    || a.seats[0].initialChips != b.seats[0].initialChips || a.seats[1].initialChips != b.seats[1].initialChips)
                    throw new InvalidOperationException($"Deal pair {i + 1} does not share the same starting conditions.");

                // Each pair contributes one sample, averaging its two seat assignments.
                double net = (NetChips(a.seats[0]) + NetChips(b.seats[1])) / (2.0 * a.bigBlind);
                double difference = net - mean;
                mean += difference / (i + 1);
                sumSquaredDeviation += difference * (net - mean);

                result.range.Add(a, a.seats[0].seat);
                result.range.Add(b, b.seats[1].seat);
                result.baseline.Add(a, a.seats[1].seat);
                result.baseline.Add(b, b.seats[0].seat);
            }

            double variance = sumSquaredDeviation / (pairCount - 1);
            double margin = 1.96 * Math.Sqrt(variance / pairCount);
            result.RangeBbPer100 = 100 * mean;
            result.Lower95 = 100 * (mean - margin);
            result.Upper95 = 100 * (mean + margin);
            return result;
        }
        finally
        {
            first.useActionRanges = firstSetting;
            second.useActionRanges = secondSetting;
            players[0].playerChip = firstStack;
            players[1].playerChip = secondStack;
        }
    }

    private static long NetChips(PokerSeatRecord seat) => (long)seat.finalChips - seat.initialChips;

    public sealed class Result
    {
        public int PairCount { get; }
        public int Seed { get; }
        public double StartingStackBb => (double)firstStack / bigBlind;
        public double RangeBbPer100 { get; internal set; }
        public double Lower95 { get; internal set; }
        public double Upper95 { get; internal set; }

        internal readonly ActionCounts range = new ActionCounts();
        internal readonly ActionCounts baseline = new ActionCounts();
        private readonly int smallBlind, bigBlind, firstStack, secondStack;

        internal Result(int pairCount, int seed, PokerHandRecord firstHand)
        {
            PairCount = pairCount;
            Seed = seed;
            smallBlind = firstHand.smallBlind;
            bigBlind = firstHand.bigBlind;
            firstStack = firstHand.seats[0].initialChips;
            secondStack = firstHand.seats[1].initialChips;
        }

        public override string ToString()
        {
            var report = new StringBuilder();
            report.AppendLine(FormattableString.Invariant($"Heads-up NLHE | {PairCount} deal pairs, {2L * PairCount} hands | seed {Seed}"));
            report.AppendLine(FormattableString.Invariant(
                $"Starting depth {StartingStackBb:0.##} BB | chips {firstStack}/{secondStack} | blinds {smallBlind}/{bigBlind}"));
            report.AppendLine(FormattableString.Invariant(
                $"Action ranges: {RangeBbPer100:F2} BB/100 | paired 95% CI [{Lower95:F2}, {Upper95:F2}]"));
            report.AppendLine(FormattableString.Invariant($"Baseline: {-RangeBbPer100:F2} BB/100"));
            report.AppendLine("Frequencies are shares of recorded actions. All-ins are reported separately.");
            report.AppendLine("Group | Scope | Actions | Fold | Check | Call | Bet | Raise | All-in");
            range.AppendTo(report, "Action ranges");
            baseline.AppendTo(report, "Baseline");
            return report.ToString();
        }
    }

    internal sealed class ActionCounts
    {
        private readonly int[] all = new int[6];
        private readonly int[] postflop = new int[6];

        public void Add(PokerHandRecord hand, int seat)
        {
            foreach (var action in hand.actions)
            {
                if (action.seat != seat) continue;
                all[(int)action.action]++;
                if (action.street != Street.Preflop) postflop[(int)action.action]++;
            }
        }

        public void AppendTo(StringBuilder report, string label)
        {
            AppendRow(report, label, "All streets", all);
            AppendRow(report, label, "Postflop", postflop);
        }

        private static void AppendRow(StringBuilder report, string label, string scope, int[] counts)
        {
            int total = counts.Sum();
            report.Append(FormattableString.Invariant($"{label} | {scope} | {total}"));
            foreach (int count in counts)
            {
                double percent = total == 0 ? 0 : 100.0 * count / total;
                report.AppendFormat(CultureInfo.InvariantCulture, " | {0:F2}% ({1})", percent, count);
            }
            report.AppendLine();
        }
    }
}

