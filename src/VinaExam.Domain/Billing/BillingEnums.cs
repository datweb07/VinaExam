namespace VinaExam.Domain.Billing;

public enum InvoiceStatus
{
    Issued = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Refunded = 4,
    Cancelled = 5,
    Overdue = 6,
}

public enum LedgerEntryType
{
    Charge = 1,
    Discount = 2,
    Payment = 3,
    Refund = 4,
}

public enum InstallmentStatus
{
    Pending = 1,
    Paid = 2,
    Overdue = 3,
}

public enum RefundRequestStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
}
