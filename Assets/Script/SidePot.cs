using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Pot
{
    public int amount;                    // 이 팟의 총 금액
    public HashSet<Player> eligible;      // 이 팟을 딸 수 있는 플레이어(폴드 제외)
    public Player uncalledTo;
}

public sealed class PotSettlement
{
    internal readonly List<(string label, List<(string name, int chips)> awards, int amount)> Lines
        = new List<(string, List<(string, int)>, int)>();
    internal int PaidChips;

    public override string ToString() => Format(chips => chips.ToString("N0"));

    internal string Format(System.Func<int, string> amount)
    {
        var result = new System.Text.StringBuilder();
        foreach (var line in Lines)
        {
            result.Append(line.label);
            if (line.awards != null)
                result.Append(string.Join(", ", line.awards.Select(award => $"{award.name} +{amount(award.chips)}")));
            if (line.amount > 0)
                result.Append($" ({amount(line.amount)} total)");
            result.AppendLine();
        }
        result.AppendLine($"Total paid out: {amount(PaidChips)}");
        return result.ToString();
    }
}

public static class SidePot
{
    /// <summary>
    /// 모든 플레이어의 최종 기여액을 기반으로 사이드팟을 생성한다.
    /// - 금액 합산에는 폴드 플레이어도 포함 (이미 낸 돈은 팟에 남음)
    /// - 당첨 자격(eligible)은 canPlay==true 인 플레이어만
    /// </summary>
    public static List<Pot> BuildPots(List<Player> allPlayers, Player caller = null, int callCost = 0)
    {
        // 기여액 맵
        var contrib = new Dictionary<Player, int>();
        foreach (var p in allPlayers)
        {
            if (p == null) continue;
            int c = Mathf.Max(0, p.contributedThisHand);
            if (p == caller) c += callCost;
            if (c > 0) contrib[p] = c;
        }
        if (contrib.Count == 0) return new List<Pot>();

        // 레벨(기여액 구간) = 오름차순의 distinct 기여액
        var levels = contrib.Values.Distinct().OrderBy(v => v).ToList();

        var pots = new List<Pot>();
        int prev = 0;

        for (int i = 0; i < levels.Count; i++)
        {
            int level = levels[i];
            int delta = level - prev;
            if (delta <= 0) { prev = level; continue; }

            // 이 구간에 참여(돈이 걸린)한 모든 플레이어 수: contrib >= level
            var participantsForMoney = contrib.Where(kv => kv.Value >= level).Select(kv => kv.Key).ToList();
            int countMoney = participantsForMoney.Count;
            int potAmount = delta * countMoney;

            // 이 팟을 딸 자격(폴드 제외): canPlay==true AND contrib >= level
            var eligible = new HashSet<Player>(
                participantsForMoney.Where(p => p.canPlay)
            );

            Player uncalledTo = countMoney == 1 ? participantsForMoney[0] : null;
            var previous = pots.LastOrDefault();
            if (uncalledTo == null && previous != null && previous.uncalledTo == null
                && previous.eligible.SetEquals(eligible))
                previous.amount += potAmount;
            else
            {
                pots.Add(new Pot { amount = potAmount, eligible = eligible, uncalledTo = uncalledTo });
            }

            prev = level;
        }

        return pots;
    }

    /// <summary>
    /// 각 팟을 별도로 정산하고, 동점의 잔여 칩은 버튼 왼쪽부터 지급한다.
    /// </summary>
    public static PotSettlement DistributeAllPots(List<Pot> pots, List<CardData> board5,
        IReadOnlyList<Player> clockwiseFromButton, out List<Player> paidWinners)
    {
        paidWinners = new List<Player>();
        int potNumber = 0;
        var settlement = new PotSettlement();

        for (int i = 0; i < pots.Count; i++)
        {
            var pot = pots[i];
            if (pot.amount <= 0) continue;

            if (pot.uncalledTo != null)
            {
                pot.uncalledTo.playerChip += pot.amount;
                settlement.PaidChips += pot.amount;
                settlement.Lines.Add(("Uncalled: ", new List<(string, int)> { (pot.uncalledTo.name, pot.amount) }, 0));
                continue;
            }

            string label = potNumber == 0 ? "Main pot" : $"Side pot {potNumber}";
            potNumber++;
            var eligibles = clockwiseFromButton.Where(p => p != null && p.canPlay && pot.eligible.Contains(p)).ToList();
            if (eligibles.Count == 0)
            {
                settlement.Lines.Add(($"[Pot {i}] No eligible players", null, pot.amount));
                Debug.LogWarning($"[SidePot] pot#{i} eligible=0 → 하우스에 귀속. amount={pot.amount}");
                continue;
            }

            // 팟별 승자 판정
            var winners = WinnerEvaluator.DecideWinners(eligibles, board5);
            if (winners.Count == 0)
            {
                settlement.Lines.Add(($"[Pot {i}] No winners", null, pot.amount));
                Debug.LogWarning($"[SidePot] pot#{i} winners=0 → 규칙상 처리 필요. amount={pot.amount}");
                continue;
            }

            int share = pot.amount / winners.Count;
            int rem = pot.amount % winners.Count;

            var payouts = new List<(string, int)>();
            for (int winnerIndex = 0; winnerIndex < winners.Count; winnerIndex++)
            {
                var winner = winners[winnerIndex];
                int payout = share + (winnerIndex < rem ? 1 : 0);
                if (payout == 0) continue;

                winner.playerChip += payout;
                if (!paidWinners.Contains(winner))
                    paidWinners.Add(winner);
                payouts.Add((winner.name, payout));
            }

            settlement.PaidChips += pot.amount;
            settlement.Lines.Add(($"[{label}] ", payouts, pot.amount));
        }

        return settlement;
    }

}
