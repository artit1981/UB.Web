using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class FileAttachmentConfiguration
    : IEntityTypeConfiguration<FileAttachment>
{
    public void Configure(EntityTypeBuilder<FileAttachment> builder)
    {
        builder.ToTable("AttachFile");

        builder.HasKey(x => x.FileId);

        builder.Property(x => x.FileId).HasColumnName("FileID");
        builder.Property(x => x.RefId).HasColumnName("RefID");
        builder.Property(x => x.RefTable).HasColumnName("RefTable").HasMaxLength(50);
        builder.Property(x => x.FileName).HasColumnName("FileName").HasMaxLength(100);
        builder.Property(x => x.FileType).HasColumnName("FileType").HasMaxLength(50);
        builder.Property(x => x.FileSize).HasColumnName("FileSize").HasPrecision(18, 2);
        builder.Property(x => x.FilePath).HasColumnName("FilePath").HasMaxLength(100);
        builder.Property(x => x.FileData).HasColumnName("FileData");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
    }
}