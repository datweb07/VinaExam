using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Questions;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class AcademicTermConfiguration : IEntityTypeConfiguration<AcademicTerm>
{
    public void Configure(EntityTypeBuilder<AcademicTerm> builder)
    {
        builder.ToTable("AcademicTerms");
        builder.Property(x => x.SchoolYear).HasMaxLength(20);
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.HasIndex(x => new { x.TenantId, x.SchoolYear, x.Name }).IsUnique();
    }
}

internal sealed class GradeCategoryConfiguration : IEntityTypeConfiguration<GradeCategory>
{
    public void Configure(EntityTypeBuilder<GradeCategory> builder)
    {
        builder.ToTable("GradeCategories");
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.Weight).HasPrecision(5, 2);
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId });
        builder.HasOne<ClassGroup>().WithMany().HasForeignKey(x => x.ClassGroupId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ExamSectionConfiguration : IEntityTypeConfiguration<ExamSection>
{
    public void Configure(EntityTypeBuilder<ExamSection> builder)
    {
        builder.ToTable("ExamSections");
        builder.Property(x => x.Title).HasMaxLength(200);
        builder.Property(x => x.Instructions).HasMaxLength(2000);
        builder.HasIndex(x => new { x.TenantId, x.ExamId });
    }
}

internal sealed class ExamFixedQuestionConfiguration : IEntityTypeConfiguration<ExamFixedQuestion>
{
    public void Configure(EntityTypeBuilder<ExamFixedQuestion> builder)
    {
        builder.ToTable("ExamFixedQuestions");
        builder.Property(x => x.Points).HasPrecision(10, 2);
        builder.HasIndex(x => new { x.TenantId, x.ExamId });
        builder.HasIndex(x => new { x.TenantId, x.QuestionId });
        builder.HasOne<Question>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PlacementTestConfiguration : IEntityTypeConfiguration<PlacementTest>
{
    public void Configure(EntityTypeBuilder<PlacementTest> builder)
    {
        builder.ToTable("PlacementTests");
        builder.Property(x => x.TokenHash).HasMaxLength(64);
        builder.Property(x => x.Score).HasPrecision(10, 2);
        builder.Property(x => x.MaxScore).HasPrecision(10, 2);
        builder.Property(x => x.Version).IsRowVersion();
        builder.Ignore(x => x.Percent);
        builder.HasIndex(x => new { x.TenantId, x.TokenHash }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.LeadId });
        builder.HasOne<AdmissionLead>().WithMany().HasForeignKey(x => x.LeadId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Exam>().WithMany().HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PlacementBandConfiguration : IEntityTypeConfiguration<PlacementBand>
{
    public void Configure(EntityTypeBuilder<PlacementBand> builder)
    {
        builder.ToTable("PlacementBands");
        builder.HasIndex(x => new { x.TenantId, x.ExamId, x.MinPercent }).IsUnique();
        builder.HasOne<Exam>().WithMany().HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DemoDataItemConfiguration : IEntityTypeConfiguration<DemoDataItem>
{
    public void Configure(EntityTypeBuilder<DemoDataItem> builder)
    {
        builder.ToTable("DemoDataItems");
        builder.Property(x => x.EntityName).HasMaxLength(100);
        builder.HasIndex(x => new { x.TenantId, x.EntityId }).IsUnique();
    }
}
