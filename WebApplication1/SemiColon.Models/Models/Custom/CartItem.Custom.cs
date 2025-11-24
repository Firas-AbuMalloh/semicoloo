using System.ComponentModel.DataAnnotations.Schema;

namespace SemiColon.Models;

public partial class CartItem
{
    public CartItem()
    {
        if (string.IsNullOrEmpty(CardSource))
            CardSource = "Internal";
    }

    [NotMapped]
    public string CardName { get; set; } = string.Empty;

    [NotMapped]
    public string ImageUrl { get; set; } = string.Empty;
}
