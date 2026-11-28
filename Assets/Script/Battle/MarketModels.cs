using System.Collections.Generic;

namespace Chebyss.Battle
{
    public enum MarketOfferKind
    {
        Piece,
        Equipment
    }

    /// <summary>市場の品揃え1件。駒ならpieceType、装備ならitemを使う。</summary>
    public class MarketOffer
    {
        public MarketOfferKind kind;
        public PieceType pieceType;
        public EquipmentInstance item;
        public int price;
        public bool sold;
    }

    /// <summary>ある階の市場の品揃え。rerollCountは、その階で品揃えを入れ替えた回数。</summary>
    public class MarketState
    {
        public int floor;
        public int rerollCount;
        public List<MarketOffer> offers = new List<MarketOffer>();
    }

    public enum MarketBuyResult
    {
        Success,
        InvalidOffer,
        AlreadySold,
        NotEnoughCoins,
        RosterFull
    }
}
