namespace Edubase.AcceptanceTests.GiasFrontEnd
{
    public sealed class EstablishmentSearchFilterState
    {
        public required string SavedToken { get; init; }
        public required bool IsSavedFilterSelected { get; init; }
        public required bool IsSavedFilterAvailable { get; init; }
        public required IReadOnlyList<int> EducationPhaseIds { get; init; }
        public required string ResultCount { get; init; }
    }
}
