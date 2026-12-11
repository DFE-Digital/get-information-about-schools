using Edubase.AcceptanceTests.Establishments;
using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.Users;
using Reqnroll;
using Xunit;

namespace Edubase.AcceptanceTests
{
    [Binding]
    [Scope(Feature = "Tokens")]
    internal class TokensStepDefinitions
    {
        private readonly IUsers users;
        private readonly IGiasFrontEnd giasFrontEnd;
        private readonly EstablishmentSearchFilter filter = new() { EducationPhaseIds = new[] { 3 } };
        private User user = null!;
        private string savedToken = "";
        private string resultCount = "";

        public TokensStepDefinitions(IUsers users, IGiasFrontEnd giasFrontEnd)
        {
            this.users = users;
            this.giasFrontEnd = giasFrontEnd;
        }

        [Given("that I am a logged-in GIAS user")]
        public async Task GivenThatIAmALogged_InGIASUser()
        {
            user = await users.GetBackOfficeUser();
            await giasFrontEnd.SignIn(user);
        }

        [Given("I have applied one or more filters within GIAS")]
        public async Task GivenIHaveAppliedOneOrMoreFiltersWithinGIAS()
        {
            savedToken = await giasFrontEnd.TokenizeEstablishmentSearchFilter(filter);
            resultCount = (await giasFrontEnd.GetEstablishmentSearchFilterState()).ResultCount;
        }

        [When("I save the selected filters as a filter set")]
        public async Task WhenISaveTheSelectedFiltersAsAFilterSet()
        {
            await giasFrontEnd.SaveEstablishmentSearchFilter(savedToken);
        }

        [When("I log out of GIAS")]
        public async Task WhenILogOutOfGIAS()
        {
            await giasFrontEnd.SignOut(user);
        }

        [When("I subsequently log back into GIAS using the same user account")]
        public async Task WhenISubsequentlyLogBackIntoGIASUsingTheSameUserAccount()
        {
            await giasFrontEnd.SignIn(user);
        }

        [Then("the system should remember my previously saved filter set")]
        public async Task ThenTheSystemShouldRememberMyPreviouslySavedFilterSet()
        {
            var state = await giasFrontEnd.GetEstablishmentSearchFilterState();
            Assert.Equal(savedToken, state.SavedToken);
            Assert.True(state.IsSavedFilterSelected);
        }

        [Then("my saved filter set should be available for me to select and apply")]
        public async Task ThenMySavedFilterSetShouldBeAvailableForMeToSelectAndApply()
        {
            var state = await giasFrontEnd.GetEstablishmentSearchFilterState();
            Assert.True(state.IsSavedFilterAvailable);
        }

        [Then("the saved filter set should retain the filter criteria I previously selected")]
        public async Task ThenTheSavedFilterSetShouldRetainTheFilterCriteriaIPreviouslySelected()
        {
            var state = await giasFrontEnd.GetEstablishmentSearchFilterState();
            Assert.Equal(filter.EducationPhaseIds.OrderBy(id => id), state.EducationPhaseIds.OrderBy(id => id));
        }

        [Then("applying the saved filter set should return the same filtering results.")]
        public async Task ThenApplyingTheSavedFilterSetShouldReturnTheSameFilteringResults_()
        {
            var state = await giasFrontEnd.GetEstablishmentSearchFilterState();
            Assert.Equal(resultCount, state.ResultCount);
        }
    }
}
