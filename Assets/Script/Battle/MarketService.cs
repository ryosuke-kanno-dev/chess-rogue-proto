namespace Chebyss.Battle
{
    /// <summary>市場の品揃えの保持（RunState.Market）と、購入・入れ替えの処理。MonoBehaviourに依存しない。</summary>
    public static class MarketService
    {
        // 現在の階の品揃えを返す。無い、または階が違うときは作り直して保存する。
        public static MarketState EnsureStock(MarketSettings settings, int floor, int runSeed)
        {
            var current = RunState.Market;
            if (current != null && current.floor == floor) return current;

            var created = MarketGenerator.Generate(settings, floor, runSeed, 0);
            RunState.SetMarket(created);
            return created;
        }

        public static int GetRerollCost(MarketSettings settings)
        {
            settings ??= new MarketSettings();
            var market = RunState.Market;
            return settings.GetRerollCost(market != null ? market.rerollCount : 0);
        }

        // 品揃えを入れ替える。コストが0ならコインは使わずに成功。コイン不足なら失敗して変化なし。
        public static bool TryReroll(MarketSettings settings, int runSeed)
        {
            settings ??= new MarketSettings();
            var market = RunState.Market;
            if (market == null) return false;

            int cost = GetRerollCost(settings);
            if (cost > 0 && !RunState.TrySpendCoins(cost)) return false;

            var created = MarketGenerator.Generate(settings, market.floor, runSeed, market.rerollCount + 1);
            RunState.SetMarket(created);
            return true;
        }

        public static MarketBuyResult TryBuy(int offerIndex)
        {
            var market = RunState.Market;
            if (market == null || offerIndex < 0 || offerIndex >= market.offers.Count)
                return MarketBuyResult.InvalidOffer;

            var offer = market.offers[offerIndex];
            if (offer.sold) return MarketBuyResult.AlreadySold;

            bool isPiece = offer.kind == MarketOfferKind.Piece;
            if (isPiece && RunState.Roster.Count >= RunState.MaxRosterSize) return MarketBuyResult.RosterFull;
            if (RunState.Coins < offer.price) return MarketBuyResult.NotEnoughCoins;

            if (isPiece)
            {
                // 追加できなかったときは、コインを使わずに失敗する
                if (RunState.AddToRoster(offer.pieceType) == null) return MarketBuyResult.RosterFull;
                if (offer.price > 0) RunState.TrySpendCoins(offer.price);
            }
            else
            {
                if (offer.item == null) return MarketBuyResult.InvalidOffer;
                if (offer.price > 0) RunState.TrySpendCoins(offer.price);
                RunState.Inventory.Add(offer.item);
            }

            offer.sold = true;
            return MarketBuyResult.Success;
        }
    }
}
