using SemiColon.Models;
using SemiColon.Models.Models; // عشان GiftCardsReloadlyApi

namespace SemiColon.Application.Services.Pricing
{
    public interface IPricingService
    {
        decimal CalculateFinalPrice(GiftCardsReloadlyApi card,decimal faceValue,decimal? senderAmount);
    }
}
