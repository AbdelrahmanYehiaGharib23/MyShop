using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyShop.DAL.Entities;

namespace MyShop.DAL.Presistence.Data.Configurations
{
    public class PaymobPaymentAttemptConfiguration : IEntityTypeConfiguration<PaymobPaymentAttempt>
    {
        public void Configure(EntityTypeBuilder<PaymobPaymentAttempt> builder)
        {
            builder.HasKey(attempt => attempt.Id);

            builder.Property(attempt => attempt.PaymobIntentionId)
                .HasMaxLength(128)
                .IsRequired();

            builder.Property(attempt => attempt.MerchantOrderId)
                .HasMaxLength(128)
                .IsRequired();

            builder.HasIndex(attempt => attempt.PaymobIntentionId)
                .IsUnique();

            builder.HasIndex(attempt => attempt.PaymobOrderId)
                .IsUnique();

            builder.HasIndex(attempt => attempt.MerchantOrderId)
                .IsUnique();

            builder.HasOne(attempt => attempt.Order)
                .WithMany(order => order.PaymobPaymentAttempts)
                .HasForeignKey(attempt => attempt.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
