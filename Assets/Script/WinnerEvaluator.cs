using System.Collections.Generic;

public static class WinnerEvaluator
{
    public static List<Player> DecideWinners(List<Player> players, List<CardData> board5)
    {
        var winners = new List<Player>();
        HandValue best = default;
        foreach (var player in players)
        {
            if (!player.canPlay || player.HoleCards.Count != 2) continue;

            var hand = HandEvaluator.EvaluateBestFromHoleAndBoard(player.HoleCards, board5);
            int comparison = winners.Count == 0 ? 1 : HandEvaluator.CompareHands(hand, best);
            if (comparison > 0)
            {
                winners.Clear();
                best = hand;
            }

            if (comparison >= 0)
                winners.Add(player);
        }

        return winners;
    }
}
