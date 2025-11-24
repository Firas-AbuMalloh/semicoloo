
namespace SemiColon.Application.Dtos
{
    public class GiftCardDtos
    {
        public int ProductId { get; set; }
        public string? ProductName { get; set; }
        public string? Brand { get; set; }
        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string? LogoUrl { get; set; }
        public string? Category { get; set; }
        public string? RedeemInstruction { get; set; }
        public List<decimal> FixedRecipientDenominations { get; set; }
        public List<decimal> FixedSenderDenominations { get; set; }

        // ✅ خصائص جديدة لازم تضيفها
        public decimal? MinSenderDenomination { get; set; }
        public decimal? MaxSenderDenomination { get; set; }
        public decimal? MinRecipientDenomination { get; set; }
        public decimal? MaxRecipientDenomination { get; set; }
        public string DenominationType { get; set; }

        // ✅ السعر الحقيقي للبطاقة الثابتة (إن وجد)
        public decimal? FixedPrice { get; set; }
        public decimal? SelectedPrice { get; set; }
        public string Source { get; set; } = "Internal";

        public decimal? DisplayPrice { get; set; }
        public decimal? DiscountPercentage { get; set; }
        public decimal? SenderFee { get; set; }
        public decimal? SenderFeePercentage { get; set; }
        public string? RecipientCurrencyCode { get; set; } // <-- ✅ أضف هذا السطر

        public string CurrencyCode { get; set; }




    }

}
