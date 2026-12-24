namespace AnchorPro.Data.Enums
{
    public enum ProjectStatus
    {
        Draft = 0,
        Active = 1,
        OnHold = 2,
        Completed = 3,
        Closed = 4,
        Cancelled = 5
    }

    public enum ProjectProgressMethod
    {
        PlannedHoursWeighted = 0,
        BudgetCostWeighted = 1,
        ManualPackageWeight = 2
    }

    public enum ProjectPhaseStatus
    {
        NotStarted = 0,
        InProgress = 1,
        OnHold = 2,
        Completed = 3,
        Cancelled = 4
    }

    public enum WorkPackageStatus
    {
        NotStarted = 0,
        InProgress = 1,
        OnHold = 2,
        Completed = 3,
        Cancelled = 4
    }

    public enum MilestoneStatus
    {
        Pending = 0,
        ReadyForVerification = 1,
        Achieved = 2,
        Missed = 3,
        Waived = 4
    }

    public enum ChangeRequestType
    {
        Scope = 0,
        Budget = 1,
        Schedule = 2,
        Combined = 3
    }

    public enum ChangeRequestStatus
    {
        Draft = 0,
        PendingApproval = 1,
        Approved = 2,
        Rejected = 3,
        Withdrawn = 4
    }

    public enum HoldInitiator
    {
        Client = 0,
        Internal = 1,
        SupplyChain = 2,
        RegulatorySafety = 3,
        ForceMajeure = 4
    }

    public enum RiskIssueType
    {
        Risk = 0,
        Issue = 1
    }

    public enum RiskProbability
    {
        Low = 1,
        Medium = 2,
        High = 3
    }

    public enum RiskImpact
    {
        Low = 1,
        Medium = 2,
        High = 3,
        Critical = 4
    }

    public enum RiskIssueStatus
    {
        Open = 0,
        Mitigating = 1,
        Escalated = 2,
        Resolved = 3,
        Closed = 4
    }

    public enum ProjectDocumentCategory
    {
        SOW = 0,
        EngineeringDrawing = 1,
        Specification = 2,
        ClientApproval = 3,
        ChangeOrder = 4,
        InspectionCertificate = 5,
        HandoverPack = 6,
        Other = 7
    }

    public enum ProjectDocumentApprovalStatus
    {
        Draft = 0,
        Submitted = 1,
        Approved = 2,
        Superseded = 3
    }
}
