namespace AnchorPro.Data.Enums
{
    public enum InvoiceType
    {
        Standard = 0,
        Deposit = 1,
        Progress = 2,
        Final = 3
    }

    public enum QuotationLineCategory
    {
        Labour = 0,
        SpareParts = 1,
        Consumables = 2,
        OutsourcedService = 3,
        Machining = 4,
        Other = 5
    }

    public enum CreditNoteStatus
    {
        Draft = 0,
        Issued = 1,
        Applied = 2,
        Voided = 3
    }
}
