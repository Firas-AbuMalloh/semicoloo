namespace SemiColon.Models.ViewModel
{
    // هذا النموذج سيُستخدم الآن لإعادة البيانات الكاملة من السيرفر عبر AJAX
    public class temporaryFavorite
    {
        public int CardID { get; set; }
        public string CardName { get; set; }
        public string ImageUrl { get; set; }
        public string CardSource { get; set; }

        // --- البيانات الجديدة والأساسية للتسعير ---
        public string DenominationType { get; set; } // "FIXED" or "RANGE"
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
        public List<decimal> FixedPrices { get; set; } = new List<decimal>();
        public DateTime? CreatedAt { get; set; } // تاريخ الإضافة

    }
    // كلاس مساعد لاستقبال البيانات من الجافا سكريبت
    public class FavoriteIdInput
    {
        public int CardID { get; set; }
        public string CardSource { get; set; }
    }
}
