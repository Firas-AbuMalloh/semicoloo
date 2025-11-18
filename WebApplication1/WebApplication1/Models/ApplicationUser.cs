using Microsoft.AspNetCore.Identity;
using System.Collections.Generic;

namespace SemiColon.Models; // تأكد من أنه نفس الـ namespace

public class ApplicationUser : IdentityUser<int> // 🔑 استخدمنا int لنجعل المفتاح الأساسي من نوع int
{
    // هذه الخصائص موجودة بالفعل في IdentityUser، لا داعي لتكرارها:
    // Id, UserName, Email, PhoneNumber, PasswordHash

    // --- ✅ أضف هنا باقي الخصائص من كلاس User القديم ---
    public byte[] PasswordSalt { get; set; } = null!; // سنحتاجه مؤقتًا لعملية الترحيل
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? ProfileImageUrl { get; set; }
    public DateTime? LastLogin { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? Country { get; set; }

    // Role سوف تتم إدارته عبر نظام Identity Roles لاحقًا
    // IsVerified يمكننا استخدام خاصية EmailConfirmed الموجودة في IdentityUser بدلاً عنه

    // --- علاقاتك مع الجداول الأخرى تبقى كما هي ---
    public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
    public virtual ICollection<Blog> Blogs { get; set; } = new List<Blog>();
    public virtual ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
    // ... أكمل باقي الـ ICollection بنفس الطريقة
}