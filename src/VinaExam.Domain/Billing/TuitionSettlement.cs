using VinaExam.Domain.Common;

namespace VinaExam.Domain.Billing;

/// <summary>
/// Splits a course fee over its sessions. A positive <see cref="Balance"/> is money the student has paid for sessions
/// not used yet; a negative one is what the student still owes for sessions already taught. Amounts are whole VND.
/// </summary>
public sealed record TuitionSettlement(
    decimal Tuition,
    decimal Paid,
    int TotalSessions,
    int DeliveredSessions,
    int ExcusedSessions,
    int ChargedSessions,
    decimal PricePerSession,
    decimal UsedAmount,
    decimal Balance)
{
    public static TuitionSettlement Calculate(
        decimal tuition, decimal paid, int totalSessions, int deliveredSessions, int excusedSessions, bool chargeExcused)
    {
        if (totalSessions <= 0)
        {
            throw new DomainException("This class has no sessions yet, so the fee per session cannot be calculated.");
        }

        var charged = Math.Min(totalSessions, deliveredSessions - (chargeExcused ? 0 : excusedSessions));
        // Computed from the whole fee, not from the rounded price, so a finished course uses exactly the full fee.
        var used = Math.Round(tuition * charged / totalSessions, 0, MidpointRounding.AwayFromZero);
        return new TuitionSettlement(
            tuition, paid, totalSessions, deliveredSessions, excusedSessions, charged,
            Math.Round(tuition / totalSessions, 0, MidpointRounding.AwayFromZero), used, paid - used);
    }
}
