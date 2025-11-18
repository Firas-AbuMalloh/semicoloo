using System;
using System.Collections.Generic;

namespace SemiColon.Models;

public partial class GiftCardsReloadlyApi
{
    public int Id { get; set; }

    public string? ProductName { get; set; }

    public string? Brand { get; set; }

    public string? CountryCode { get; set; }
    public string? CountryName { get; set; }

    public string? LogoUrl { get; set; }

    public string? Category { get; set; }

    public string? RedeemInstruction { get; set; }

    public string? DenominationType { get; set; }

    public decimal? MinSenderDenomination { get; set; }

    public decimal? MaxSenderDenomination { get; set; }

    public decimal? MinRecipientDenomination { get; set; }

    public decimal? MaxRecipientDenomination { get; set; }

    public DateTime LastUpdated { get; set; }

    public virtual ICollection<GiftCardPricesReloadlyApi> GiftCardPricesReloadlyApis { get; set; } = new List<GiftCardPricesReloadlyApi>();
    
    
    public string? MarkupType { get; set; }
    public decimal? MarkupValue { get; set; }
    public decimal? EstimatedFee { get; set; }
    public decimal? DisplayPrice { get; set; }
    public DateTime? PriceLastCalculated { get; set; }

    public DateTime? FeeLastCheckedOn { get; set; }

    public decimal? DiscountPercentage { get; set; }
    public decimal? SenderFee { get; set; }
    public decimal? SenderFeePercentage { get; set; }

    public string? RecipientCurrencyCode { get; set; } 
}
