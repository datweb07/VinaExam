namespace VinaExam.Application.Common.Interfaces;

/// <summary>Outcome of deleting the sample data.</summary>
/// <param name="Deleted">Number of records deleted.</param>
/// <param name="Blockers">Kinds of real records that still use the sample data. Nothing was deleted when there are any.</param>
public sealed record DemoRemovalResult(int Deleted, IReadOnlyList<string> Blockers);

/// <summary>Deletes the sample data of the current center for good, together with what was recorded on top of it.</summary>
public interface IDemoDataRemover
{
    Task<DemoRemovalResult> RemoveAsync(CancellationToken cancellationToken);
}
