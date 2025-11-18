namespace SemiColon.Models.ViewModel
{
    public class SingleDetailsViewModel
    {
        public SingleDetailsViewModel() { }
        public GiftCardsReloadlyApi singleCard { get; set; }
        public IEnumerable<GiftCardsReloadlyApi> cards { get; set; }
        public decimal? SelectedPrice { get; set; }


    }
}
