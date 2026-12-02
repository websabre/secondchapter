using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Verification;

namespace SecondChapter.Infrastructure.Persistence.Configurations;

internal sealed class VerificationCaseConfiguration : IEntityTypeConfiguration<VerificationCase>
{
    public void Configure(EntityTypeBuilder<VerificationCase> b)
    {
        b.ToTable("verification_cases");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.MemberId).IsUnique(); // one current case per member
        b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.Claim).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.IdentityCheck).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.IdentitySessionId).HasMaxLength(100);
        b.Property(x => x.ReasonCode).HasMaxLength(40);
        b.Property(x => x.MessageToMember).HasMaxLength(VerificationCase.MaxNoteLength);
        b.Property(x => x.AppealNote).HasMaxLength(VerificationCase.MaxNoteLength);
        b.Property(x => x.Version).IsRowVersion(); // Postgres xmin: concurrent decisions fail instead of overwriting
        b.HasIndex(x => new { x.Status, x.SubmittedAt });
        b.Ignore(x => x.LiveDocuments);
        b.Ignore(x => x.IsClearToMatch);
        b.Ignore(x => x.MemberCanEdit);
        b.HasMany(x => x.Documents).WithOne().HasForeignKey(d => d.CaseId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Documents).HasField("_documents").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class VerificationDocumentConfiguration : IEntityTypeConfiguration<VerificationDocument>
{
    public void Configure(EntityTypeBuilder<VerificationDocument> b)
    {
        b.ToTable("verification_documents");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasMaxLength(30);
        b.Property(x => x.StorageKey).HasMaxLength(100);
        b.HasIndex(x => x.StorageKey).IsUnique();
        b.Property(x => x.ContentType).HasMaxLength(40);
        b.HasIndex(x => new { x.DeleteRequestedAt, x.DeletedAt });
        b.Ignore(x => x.PendingDeletion);
    }
}
