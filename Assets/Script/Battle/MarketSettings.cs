using System;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// 市場（駒と装備をコインで買う画面）の調整値。BattleBootstrapperのInspectorから編集する（暫定値）。
    /// 全ての価格・重みは、負の値を0として扱う。MonoBehaviourに依存しない。
    /// </summary>
    [Serializable]
    public class MarketSettings
    {
        [Header("品揃えの数")]
        [Tooltip("品揃えに並ぶ駒の数（0〜5に丸める）")]
        public int pieceOfferCount = 3;

        [Tooltip("品揃えに並ぶ装備の数（0〜8に丸める）")]
        public int equipmentOfferCount = 4;

        [Header("駒の価格")]
        [Tooltip("ナイトの価格")]
        public int priceKnight = 50;
        [Tooltip("ルークの価格")]
        public int priceRook = 80;
        [Tooltip("ビショップの価格")]
        public int priceBishop = 50;
        [Tooltip("ポーンの価格")]
        public int pricePawn = 30;
        [Tooltip("クイーンの価格")]
        public int priceQueen = 150;

        [Header("駒が品揃えに出る確率の重み（0以下は出ない）")]
        [Tooltip("ナイトの重み")]
        public int weightKnight = 3;
        [Tooltip("ルークの重み")]
        public int weightRook = 2;
        [Tooltip("ビショップの重み")]
        public int weightBishop = 3;
        [Tooltip("ポーンの重み")]
        public int weightPawn = 3;
        [Tooltip("クイーンの重み")]
        public int weightQueen = 1;

        [Header("装備")]
        [Tooltip("品揃えの装備の品質Tier（1〜3。高いほどレアリティが上振れしやすい）")]
        public int equipmentQualityTier = 2;

        [Tooltip("Commonの装備の購入価格")]
        public int buyCommon = 8;
        [Tooltip("Rareの装備の購入価格")]
        public int buyRare = 20;
        [Tooltip("Epicの装備の購入価格")]
        public int buyEpic = 50;
        [Tooltip("Legendaryの装備の購入価格")]
        public int buyLegendary = 120;

        [Header("品揃えの入れ替え")]
        [Tooltip("入れ替えの基礎コスト")]
        public int rerollBaseCost = 10;
        [Tooltip("入れ替えるたびに増えるコスト（階ごとにリセット）")]
        public int rerollCostStep = 10;

        public int GetPieceOfferCount() => Math.Max(0, Math.Min(5, pieceOfferCount));

        public int GetEquipmentOfferCount() => Math.Max(0, Math.Min(8, equipmentOfferCount));

        public int GetEquipmentQualityTier() => Math.Max(1, Math.Min(3, equipmentQualityTier));

        // 駒の価格。対象外の駒種は0。
        public int GetPiecePrice(PieceType type)
        {
            switch (type)
            {
                case PieceType.Knight: return Math.Max(0, priceKnight);
                case PieceType.Rook:   return Math.Max(0, priceRook);
                case PieceType.Bishop: return Math.Max(0, priceBishop);
                case PieceType.Pawn:   return Math.Max(0, pricePawn);
                case PieceType.Queen:  return Math.Max(0, priceQueen);
                default:               return 0;
            }
        }

        // 駒が品揃えに出る確率の重み。対象外の駒種は0。
        public int GetPieceWeight(PieceType type)
        {
            switch (type)
            {
                case PieceType.Knight: return Math.Max(0, weightKnight);
                case PieceType.Rook:   return Math.Max(0, weightRook);
                case PieceType.Bishop: return Math.Max(0, weightBishop);
                case PieceType.Pawn:   return Math.Max(0, weightPawn);
                case PieceType.Queen:  return Math.Max(0, weightQueen);
                default:               return 0;
            }
        }

        // 装備の購入価格（レアリティで決まる）
        public int GetEquipmentPrice(EquipmentRarity rarity)
        {
            switch (rarity)
            {
                case EquipmentRarity.Common:    return Math.Max(0, buyCommon);
                case EquipmentRarity.Rare:      return Math.Max(0, buyRare);
                case EquipmentRarity.Epic:      return Math.Max(0, buyEpic);
                case EquipmentRarity.Legendary: return Math.Max(0, buyLegendary);
                default:                        return 0;
            }
        }

        // 品揃えの入れ替えのコスト = 基礎 + 増加 × これまでの入れ替え回数
        public int GetRerollCost(int rerollCount)
        {
            return Math.Max(0, rerollBaseCost) + Math.Max(0, rerollCostStep) * Math.Max(0, rerollCount);
        }
    }
}
