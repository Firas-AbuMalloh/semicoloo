using SemiColon.Application.Dtos;

namespace SemiColon.Models.ViewModel
{
    public class PagedGiftCardsViewModel
    {
        public List<GiftCardDtos> Cards { get; set; }
        public int CurrentPage { get; set; }
        public int TotalPages { get; set; }

        public string SelectedCategory { get; set; }

        public List<CategoryCountDtos> CategoriesWithCount { get; set; }

        // ✅ جديد لعرض عدد النتائج:
        public int TotalCount { get; set; }    // إجمالي عدد البطاقات
        public int DisplayedCount { get; set; } // ✅ جديدة

                                                // ✅ الخاصيات المطلوبة للفلاتر حسب الدولة
        public string SelectedCountry { get; set; }
        public List<CountryDtos> AvailableCountries { get; set; }
        public List<string> AvailableBrands { get; set; } // 🆕
        public string SelectedBrand { get; set; } // ✅ الفلتر الحالي

        public string? SearchTerm { get; set; }


    }

}
