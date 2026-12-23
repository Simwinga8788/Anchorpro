namespace AnchorPro.Data.Enums
{
    public enum JobProductionStage
    {
        Intake = 0,
        AwaitingApproval = 1,
        AwaitingMaterials = 2,
        ReadyForProduction = 3,
        InExecution = 4,
        AwaitingQualityInspection = 5,
        ReworkRequired = 6,
        QualityApproved = 7,
        ReadyForRelease = 8,
        Released = 9
    }

    public enum MaterialReadinessStatus
    {
        NotRequired = 0,
        FullyReady = 1,
        PartiallyReady = 2,
        AwaitingMaterials = 3,
        BlockedByProcurement = 4
    }

    public enum JobTaskStatus
    {
        Pending = 0,
        Ready = 1,
        InProgress = 2,
        Blocked = 3,
        Completed = 4
    }

    public enum QualityInspectionResult
    {
        Pending = 0,
        Passed = 1,
        FailedReworkRequired = 2,
        ConditionalPass = 3
    }

    public enum CommercialClearanceStatus
    {
        NotRequired = 0,
        Pending = 1,
        Cleared = 2,
        Waived = 3
    }

    public enum DowntimeResponsibilityArea
    {
        WorkshopOperations = 0,
        PartsAndProcurement = 1,
        CustomerApproval = 2,
        ExternalSubcontractor = 3,
        WorkforceAvailability = 4,
        SafetyAndCompliance = 5,
        EquipmentFailure = 6
    }
}
