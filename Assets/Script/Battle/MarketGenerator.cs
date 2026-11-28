using System.Collections.Generic;

namespace Chebyss.Battle
{
    /// <summary>
    /// 市場の品揃えを生成する。MonoBehaviourに依存しない。
    /// 同じ引数なら、必ず同じ品揃えになる（駒はSystem.Random(seed)、装備はUnityEngine.Randomを
    /// seedで初期化して生成し、終わったらUnityEngine.Randomの状態を元に戻す）。
    /// </summary>
    public static class MarketGenerator
    {
        private static readonly PieceType[] SellablePieces =
        {
            PieceType.Knight, PieceType.Rook, PieceType.Bishop, PieceType.Pawn, PieceType.Queen
        };

        public static MarketState Generate(MarketSettings settings, int floor, int runSeed, int rerollCount)
        {
            settings ??= new MarketSettings();

            int seed = unchecked(runSeed * 7919 + floor * 131 + rerollCount * 17 + 5);
            var state = new MarketState { floor = floor, rerollCount = rerollCount };

            // 駒：重みに応じて、重ならないように選ぶ
            var rng = new System.Random(seed);
            var candidates = new List<PieceType>();
            foreach (var type in SellablePieces)
            {
                if (settings.GetPieceWeight(type) >= 1) candidates.Add(type);
            }

            int pieceCount = settings.GetPieceOfferCount();
            for (int i = 0; i < pieceCount && candidates.Count > 0; i++)
            {
                int total = 0;
                foreach (var type in candidates) total += settings.GetPieceWeight(type);

                int roll = rng.Next(total);
                int pickedIndex = candidates.Count - 1;
                foreach (var type in candidates)
                {
                    int weight = settings.GetPieceWeight(type);
                    if (roll < weight)
                    {
                        pickedIndex = candidates.IndexOf(type);
                        break;
                    }
                    roll -= weight;
                }

                var picked = candidates[pickedIndex];
                candidates.RemoveAt(pickedIndex);

                state.offers.Add(new MarketOffer
                {
                    kind = MarketOfferKind.Piece,
                    pieceType = picked,
                    price = settings.GetPiecePrice(picked)
                });
            }

            // 装備：UnityEngine.Randomの状態を退避し、seedで初期化して生成してから復元する
            int equipmentCount = settings.GetEquipmentOfferCount();
            if (equipmentCount > 0)
            {
                var savedState = UnityEngine.Random.state;
                try
                {
                    UnityEngine.Random.InitState(unchecked(seed ^ 0x5A5A5A5A));
                    for (int i = 0; i < equipmentCount; i++)
                    {
                        var item = BattleEquipmentGenerator.GenerateRandomEquipment(settings.GetEquipmentQualityTier());
                        state.offers.Add(new MarketOffer
                        {
                            kind = MarketOfferKind.Equipment,
                            item = item,
                            price = settings.GetEquipmentPrice(item.rarity)
                        });
                    }
                }
                finally
                {
                    UnityEngine.Random.state = savedState;
                }
            }

            return state;
        }
    }
}
