using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.Users;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Edubase.AcceptanceTests.UserPreferences
{
    [Binding]
    [Scope(Feature = "User Preferences")]
    internal sealed class UserPreferencesStepDefinitions
    {
        private static readonly int[] educationPhaseIds = { 3 };

        private readonly IUsers users;
        private readonly IGiasFrontEnd frontEnd;
        private readonly IUserPreferencesInPersistentStorage userPreferencesInPersistentStorage;
        private readonly IUserPreferencesInMigrationSource userPreferencesInMigrationSource;
        private readonly IUserPreferencesInMigrationTarget userPreferencesInMigrationTarget;
        private readonly IAcceptanceTestLogger acceptanceTestLogger;
        private User? user;
        private GiasEstablishmentSearchResultsPage? searchResultsPage;
        private string filterToken = "";
        private string savedSearchToken = "";
        private IReadOnlyList<int>? filteredUrns;
        private IReadOnlyList<int>? appliedUrns;

        public UserPreferencesStepDefinitions(
            IUsers users,
            IGiasFrontEnd frontEnd,
            IUserPreferencesInPersistentStorage userPreferencesInPersistentStorage,
            IUserPreferencesInMigrationSource userPreferencesInMigrationSource,
            IUserPreferencesInMigrationTarget userPreferencesInMigrationTarget,
            IAcceptanceTestLogger acceptanceTestLogger)
        {
            this.users = users;
            this.frontEnd = frontEnd;
            this.userPreferencesInPersistentStorage = userPreferencesInPersistentStorage;
            this.userPreferencesInMigrationSource = userPreferencesInMigrationSource;
            this.userPreferencesInMigrationTarget = userPreferencesInMigrationTarget;
            this.acceptanceTestLogger = acceptanceTestLogger;
        }

        private GiasEstablishmentSearchResultsPage SearchResultsPage => searchResultsPage
            ?? throw new InvalidOperationException("Filter the establishment search results before interacting with them.");

        [Given("the required data extracted from table storage")]
        public void GivenTheRequiredDataExtractedFromTableStorage()
        {
            // assume the data was extracted by the DBA
        }

        [When("the migration runs")]
        public void WhenTheMigrationRuns()
        {
            // assume the migration was run by the DBA
        }

        [Then("all the existing UserPreferencesRepository data extracted from the table storage should be migrated to the SQL table.")]
        public async Task ThenAllTheExistingUserPreferencesRepositoryDataExtractedFromTheTableStorageShouldBeMigratedToTheSQLTable_()
        {
            var sourceUserPreferences = (await userPreferencesInMigrationSource.GetAllUserPreferences()).ToList();
            var targetUserPreferences = (await userPreferencesInMigrationTarget.GetAllUserPreferences()).ToList();

            var targetPreferencesByUserId = targetUserPreferences
                .ToLookup(preference => preference.RowKey, StringComparer.Ordinal);

            var missingSourceUserIds = sourceUserPreferences
                .Where(sourcePreference => !targetPreferencesByUserId[sourcePreference.RowKey].Any())
                .Select(sourcePreference => sourcePreference.RowKey)
                .ToList();

            var tokenDifferences = sourceUserPreferences
                .Where(sourcePreference => targetPreferencesByUserId[sourcePreference.RowKey].Any())
                .SelectMany(sourcePreference => targetPreferencesByUserId[sourcePreference.RowKey]
                    .Where(targetPreference => !string.Equals(
                        sourcePreference.SavedSearchToken,
                        targetPreference.SavedSearchToken,
                        StringComparison.Ordinal))
                    .Select(targetPreference => new
                    {
                        sourcePreference.RowKey,
                        SourceToken = sourcePreference.SavedSearchToken,
                        TargetToken = targetPreference.SavedSearchToken
                    }))
                .ToList();

            var matchingCount = sourceUserPreferences.Count - missingSourceUserIds.Count;

            acceptanceTestLogger.LogInformation($"User preference migration: {sourceUserPreferences.Count} source rows.");
            acceptanceTestLogger.LogInformation($"User preference migration: {targetUserPreferences.Count} target rows.");
            acceptanceTestLogger.LogInformation($"User preference migration: {matchingCount} source users have a target row.");
            acceptanceTestLogger.LogInformation($"User preference migration: {missingSourceUserIds.Count} source users are missing from the target.");
            acceptanceTestLogger.LogInformation($"User preference migration: {tokenDifferences.Count} token values differ.");

            foreach (var missingUserId in missingSourceUserIds)
            {
                acceptanceTestLogger.LogInformation($"No target preference row exists for source user '{missingUserId}'.");
            }

            foreach (var difference in tokenDifferences)
            {
                acceptanceTestLogger.LogInformation(
                    $"Token differs for user '{difference.RowKey}': source='{difference.SourceToken ?? "<null>"}', " +
                    $"target='{difference.TargetToken ?? "<null>"}'.");
            }

            Assert.Empty(missingSourceUserIds);
            Assert.True(sourceUserPreferences.Count <= targetUserPreferences.Count);
        }

        [Given("I am a logged-in GIAS user")]
        public async Task GivenIAmALoggedInGIASUser()
        {
            user = await users.GetBackOfficeUser();

            await frontEnd.SignIn(user);
        }

        [When("I filter records on the establishment search results screen")]
        public async Task WhenIFilterRecordsOnTheEstablishmentSearchResultsScreen()
        {
            var searchPage = await frontEnd.OpenEstablishmentSearchPage();

            searchResultsPage = await searchPage.SearchAllEstablishments();
            filterToken = await searchResultsPage.FilterByEducationPhases(educationPhaseIds);
            filteredUrns = await searchResultsPage.ReadEstablishmentUrns();
        }

        [Then("I can save the filter set to create a saved filter")]
        public async Task ThenICanSaveTheFilterSetToCreateASavedFilter()
        {
            await SearchResultsPage.SaveFilterSet(filterToken);
            savedSearchToken = filterToken;

            Assert.NotNull(user);
            var persistedSearchToken = await userPreferencesInPersistentStorage.GetSavedSearchTokenForUser(user);

            Assert.Equal(savedSearchToken, persistedSearchToken);
        }

        [Given("I have a saved filter")]
        public async Task GivenIHaveASavedFilter()
        {
            await GivenIAmALoggedInGIASUser();
            await WhenIFilterRecordsOnTheEstablishmentSearchResultsScreen();
            await ThenICanSaveTheFilterSetToCreateASavedFilter();
        }

        [When("I select My saved filter set on the establishment search results screen")]
        public async Task WhenISelectMySavedFilterSetOnTheEstablishmentSearchResultsScreen()
        {
            await SearchResultsPage.ApplySavedFilterSet(savedSearchToken);
            appliedUrns = await SearchResultsPage.ReadEstablishmentUrns();
        }

        [Then("the saved filters are applied to the list of establishments")]
        public async Task ThenTheSavedFiltersAreAppliedToTheListOfEstablishments()
        {
            Assert.NotNull(filteredUrns);
            Assert.NotEmpty(filteredUrns);
            Assert.NotNull(appliedUrns);

            await Expect(SearchResultsPage.SavedFilterOption).ToBeCheckedAsync();
            await Expect(SearchResultsPage.TokenField).ToHaveValueAsync(savedSearchToken);
            await SearchResultsPage.ExpectEducationPhasesSelected(educationPhaseIds);

            Assert.Equal(filteredUrns.OrderBy(urn => urn), appliedUrns.OrderBy(urn => urn));
        }

        [When("I select the option My saved filter set")]
        public async Task WhenISelectTheOptionMySavedFilterSet()
        {
            await WhenISelectMySavedFilterSetOnTheEstablishmentSearchResultsScreen();
        }

        [Then("I can delete my saved filter")]
        public async Task ThenICanDeleteMySavedFilter()
        {
            await SearchResultsPage.DeleteSavedFilterSet(savedSearchToken);

            Assert.NotNull(user);
            var persistedSearchToken = await userPreferencesInPersistentStorage.GetSavedSearchTokenForUser(user);

            Assert.Null(persistedSearchToken);
        }

        [AfterScenario]
        public async Task CloseSession()
        {
            try
            {
                await frontEnd.DisposeAsync();
            }
            finally
            {
                if (user != null)
                {
                    await users.RemoveUser(user);
                }
            }
        }
    }
}
