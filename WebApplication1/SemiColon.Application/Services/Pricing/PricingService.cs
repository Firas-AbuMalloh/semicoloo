using SemiColon.Models;
using System;

namespace SemiColon.Application.Services.Pricing
{
    public class PricingService : IPricingService
    {
        /// <summary>
        /// يحسب السعر النهائي للعميل بناءً على التكلفة الحقيقية وهامش الربح.
        /// </summary>
        /// <param name="card">كائن البطاقة الكامل، يحتوي على قواعد الربح والرسوم.</param>
        /// <param name="faceValue">قيمة البطاقة الاسمية التي يحصل عليها العميل (RecipientAmount).</param>
        /// <param name="senderAmount">التكلفة الفعلية عليك من المزود (SenderAmount).</param>
        /// <returns>السعر النهائي الذي يجب عرضه للعميل.</returns>
        // في ملف PricingService.cs

        // في ملف PricingService.cs

        public decimal CalculateFinalPrice(GiftCardsReloadlyApi card, decimal faceValue, decimal? senderAmount)
        {
            // لو ما إجا مبلغ أو كان أقل/يساوي صفر رجّع 0
            if (!senderAmount.HasValue || senderAmount.Value <= 0)
            {
                return 0m;
            }

            // 1. التكلفة الإجمالية عليك هي senderAmount، وهي تشمل ضمنيًا رسوم ريلودي.
            decimal yourTotalCost = senderAmount.Value;
            decimal finalPrice;

            // 2. تحقق من قواعد التسعير التي خزنتها أنت في قاعدة البيانات.
            if (!string.IsNullOrEmpty(card.MarkupType) && card.MarkupValue.HasValue && card.MarkupValue.Value > 0)
            {
                if (card.MarkupType.Equals("Percentage", StringComparison.OrdinalIgnoreCase))
                {
                    // --- حساب السعر النهائي لتحقيق هامش ربح معين ---
                    // مثال: تكلفتك 23.75$ وتريد هامش ربح 7%
                    decimal margin = card.MarkupValue.Value / 100m;
                    if (margin >= 1)
                    {
                        // لا يمكن أن يكون هامش الربح 100% أو أكثر
                        return yourTotalCost;
                    }
                    // المعادلة الصحيحة: 23.75 / (1 - 0.07) = 25.54$
                    finalPrice = yourTotalCost / (1 - margin);
                }
                else // يفترض أنه "Fixed"
                {
                    // --- إضافة مبلغ ربح ثابت فوق التكلفة ---
                    // مثال: تكلفتك 23.75$ وتريد ربح 2$
                    // السعر النهائي = 25.75$
                    finalPrice = yourTotalCost + card.MarkupValue.Value;
                }
            }
            else
            {
                // في حال لم تحدد أي قاعدة تسعير، قم بالبيع بسعر التكلفة
                finalPrice = yourTotalCost;
            }

            // 3. تقريب السعر النهائي ليكون جاهزًا للعرض.
            return Math.Round(finalPrice, 2, MidpointRounding.AwayFromZero);
        }
    }
} 