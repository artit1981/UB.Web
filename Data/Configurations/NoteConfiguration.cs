using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class NoteConfiguration : IEntityTypeConfiguration<Note>
{
    public void Configure(EntityTypeBuilder<Note> builder)
    {
        builder.ToTable("Note");
        builder.HasKey(x => x.NoteId);

        builder.Property(x => x.NoteId)
            .HasColumnName("NoteID")
            .ValueGeneratedNever();

        builder.Property(x => x.RefId).HasColumnName("RefID");
        builder.Property(x => x.RefTable).HasColumnName("RefTable").HasMaxLength(50);
        builder.Property(x => x.Description).HasColumnName("Description").HasMaxLength(500);
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.Seq).HasColumnName("SEQ");

        // CreateByName is populated by the service from Admin_User and is not a DB column.
        builder.Ignore(x => x.CreateByName);
    }
}
