namespace LastOne.Domain;

/// <summary>Identifies an order by the marketplace that took it and that marketplace's order number.</summary>
public readonly record struct OrderRef(MarketplaceId Marketplace, int Number)
{
    public override string ToString() => $"{Marketplace}#{Number}";
}
