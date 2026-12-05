namespace VinaExam.Domain.Billing;

public enum InvoiceStatus
{
    Issued = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Refunded = 4,
    Cancelled = 5,
}

public enum LedgerEntryType
{
    Charge = 1,
    Discount = 2,
    Payment = 3,
    Refund = 4,
}
