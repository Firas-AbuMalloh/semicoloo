using System;
using System.Collections.Generic;

namespace SemiColon.Models;

public partial class GiftCardPricesReloadlyApi
{
    public int Id { get; set; }

    public int GiftCardId { get; set; }

    public decimal? SenderAmount { get; set; }

    public decimal? RecipientAmount { get; set; }

    public virtual GiftCardsReloadlyApi GiftCard { get; set; } = null!;

    //public decimal? EstimatedFee { get; set; }
    //public DateTime? FeeLastCheckedOn { get; set; }
}
