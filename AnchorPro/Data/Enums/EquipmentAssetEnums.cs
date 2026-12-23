namespace AnchorPro.Data.Enums
{
    public enum EquipmentCategory
    {
        Other = 0,
        ArticulatedDumpTruck = 1,
        Excavator = 2,
        WheelLoader = 3,
        Bulldozer = 4,
        MotorGrader = 5,
        DrillingEquipment = 6,
        Crane = 7,
        Forklift = 8,
        Generator = 9,
        Compressor = 10,
        ServiceTruck = 11
    }

    public enum EquipmentStatus
    {
        Operational = 0,
        InWorkshop = 1,
        AwaitingParts = 2,
        UnderOverhaul = 3,
        OutOfService = 4,
        Decommissioned = 5
    }

    public enum ComponentSystemType
    {
        Engine = 0,
        Transmission = 1,
        HydraulicSystem = 2,
        ElectricalSystem = 3,
        BrakingSystem = 4,
        SteeringSystem = 5,
        Suspension = 6,
        Differential = 7,
        FinalDrive = 8,
        Undercarriage = 9,
        BoomAndAttachment = 10,
        CoolingSystem = 11,
        Other = 12
    }

    public enum ComponentPositionStatus
    {
        Active = 0,
        NeedsInspection = 1,
        Degraded = 2,
        UnderRebuild = 3,
        Empty = 4
    }

    public enum ComponentUnitCondition
    {
        New = 0,
        Rebuilt = 1,
        InService = 2,
        RemovedForRebuild = 3,
        CoreReturn = 4,
        Scrapped = 5
    }

    public enum ComponentEventType
    {
        Installed = 0,
        Inspected = 1,
        Serviced = 2,
        Repaired = 3,
        Overhauled = 4,
        Replaced = 5,
        Removed = 6,
        OilSampleAnalysis = 7
    }

    public enum MeterReadingSource
    {
        ManualEntry = 0,
        JobCardIntake = 1,
        JobCardCompletion = 2,
        Inspection = 3,
        MeterReplacement = 4,
        MeterRollover = 5,
        Correction = 6
    }

    public enum MaintenanceTriggerType
    {
        OperatingHours = 0,
        CalendarDays = 1,
        DualWhicheverFirst = 2
    }

    public enum PmBaselineBasis
    {
        VerifiedMeterReading = 0,
        EstimatedConfirmed = 1
    }

    public enum JobTypeCategory
    {
        General = 0,
        PreventiveMaintenance = 1,
        BreakdownRepair = 2,
        CorrectiveMaintenance = 3,
        Inspection = 4,
        ComponentOverhaul = 5,
        FabricationAndWelding = 6,
        Commissioning = 7
    }
}
