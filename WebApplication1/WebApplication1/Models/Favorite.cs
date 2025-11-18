using System;
using System.Collections.Generic;

namespace SemiColon.Models;

public partial class Favorite
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int? CardId { get; set; }
    public string CardSource { get; set; }


    public DateTime? CreatedAt { get; set; }

    public virtual Card? Card { get; set; }

    public virtual User? User { get; set; } = null!;
}
